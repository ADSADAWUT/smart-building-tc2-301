require('dotenv').config();
const path = require('path');
const fs = require('fs');
const os = require('os');
const express = require('express');
const compression = require('compression');
const cors = require('cors');
const { Pool } = require('pg');
const createSimulationRouter = require('./simulation');

const app = express();
const PORT = process.env.PORT || 3001;
const USE_MEMORY_FALLBACK = process.env.USE_MEMORY_FALLBACK !== 'false';

// บีบอัดไฟล์ขนาดใหญ่ (รวมถึง Unity .wasm / .data) ให้โหลดผ่านอินเทอร์เน็ตเร็วขึ้น 3-4 เท่า
app.use(
  compression({
    filter: (req, res) => {
      if (req.url.endsWith('.wasm') || req.url.endsWith('.data')) return true;
      return compression.filter(req, res);
    },
  })
);
app.use(cors());
app.use(express.json());

let pool = null;
let dbMode = 'postgresql';
let dbInitialized = false;

// Fallback memory store (ใช้เฉพาะกรณีไม่ได้เปิด PostgreSQL)
const memoryAdmins = [{ id: 1, pass: '1234' }];
const memoryUsers = [{ id: 1, pass: 'abcd' }];
let memoryAcUnits = [
  { id: 1, name: 'แอร์ตัวที่ 1 (ช่องเสา 2)', is_on: true, temp_c: 25.0, updated_at: new Date().toISOString() },
  { id: 2, name: 'แอร์ตัวที่ 2 (ช่องเสา 3)', is_on: true, temp_c: 25.0, updated_at: new Date().toISOString() },
  { id: 3, name: 'แอร์ตัวที่ 3 (ช่องเสา 4)', is_on: true, temp_c: 25.0, updated_at: new Date().toISOString() },
  { id: 4, name: 'แอร์ตัวที่ 4 (ช่องเสา 5)', is_on: true, temp_c: 25.0, updated_at: new Date().toISOString() },
];
let memoryLightUnits = [
  { id: 1, name: 'หลอดไฟ โซน 1 (หน้ากระดาน)', is_on: true, updated_at: new Date().toISOString() },
  { id: 2, name: 'หลอดไฟ โซน 2 (ช่วงหน้า)', is_on: true, updated_at: new Date().toISOString() },
  { id: 3, name: 'หลอดไฟ โซน 3 (กลางหน้า)', is_on: true, updated_at: new Date().toISOString() },
  { id: 4, name: 'หลอดไฟ โซน 4 (กลางหลัง)', is_on: true, updated_at: new Date().toISOString() },
  { id: 5, name: 'หลอดไฟ โซน 5 (ช่วงหลัง)', is_on: true, updated_at: new Date().toISOString() },
  { id: 6, name: 'หลอดไฟ โซน 6 (ท้ายห้อง)', is_on: true, updated_at: new Date().toISOString() },
];

async function initDatabase() {
  try {
    const candidatePool = new Pool({
      connectionString: process.env.DATABASE_URL,
      connectionTimeoutMillis: 4000,
    });

    await candidatePool.query('SELECT 1');

    await candidatePool.query(`
      CREATE TABLE IF NOT EXISTS admins (
        id INTEGER PRIMARY KEY,
        pass TEXT NOT NULL
      );
      CREATE TABLE IF NOT EXISTS users (
        id INTEGER PRIMARY KEY,
        pass TEXT NOT NULL
      );
      CREATE TABLE IF NOT EXISTS ac_units (
        id INTEGER PRIMARY KEY,
        name VARCHAR(100) NOT NULL,
        is_on BOOLEAN NOT NULL DEFAULT true,
        temp_c NUMERIC(4,1) NOT NULL DEFAULT 25.0,
        updated_at TIMESTAMP WITH TIME ZONE DEFAULT CURRENT_TIMESTAMP
      );
      CREATE TABLE IF NOT EXISTS light_units (
        id INTEGER PRIMARY KEY,
        name VARCHAR(100) NOT NULL,
        is_on BOOLEAN NOT NULL DEFAULT true,
        updated_at TIMESTAMP WITH TIME ZONE DEFAULT CURRENT_TIMESTAMP
      );
      CREATE TABLE IF NOT EXISTS room_sensors (
        id INTEGER PRIMARY KEY,
        room_code VARCHAR(50) NOT NULL DEFAULT 'TC2-301',
        people_count INTEGER NOT NULL DEFAULT 0 CHECK (people_count >= 0 AND people_count <= 999),
        temp_c NUMERIC(5,1) NOT NULL DEFAULT 24.5,
        humidity_rh INTEGER NOT NULL DEFAULT 50,
        co2_ppm INTEGER NOT NULL DEFAULT 420 CHECK (co2_ppm >= 0),
        vent_on BOOLEAN NOT NULL DEFAULT false,
        sim_running BOOLEAN NOT NULL DEFAULT false,
        sim_minutes INTEGER NOT NULL DEFAULT 0,
        control_source VARCHAR(30) NOT NULL DEFAULT 'manual',
        external_sync_status TEXT NOT NULL DEFAULT 'idle',
        updated_at TIMESTAMP WITH TIME ZONE DEFAULT CURRENT_TIMESTAMP
      );
    `);

    await candidatePool.query(`
      INSERT INTO ac_units (id, name, is_on, temp_c) VALUES
        (1, 'แอร์ตัวที่ 1 (ช่องเสา 2)', true, 25.0),
        (2, 'แอร์ตัวที่ 2 (ช่องเสา 3)', true, 25.0),
        (3, 'แอร์ตัวที่ 3 (ช่องเสา 4)', true, 25.0),
        (4, 'แอร์ตัวที่ 4 (ช่องเสา 5)', true, 25.0)
      ON CONFLICT (id) DO NOTHING;

      INSERT INTO light_units (id, name, is_on) VALUES
        (1, 'หลอดไฟ โซน 1 (หน้ากระดาน)', true),
        (2, 'หลอดไฟ โซน 2 (ช่วงหน้า)', true),
        (3, 'หลอดไฟ โซน 3 (กลางหน้า)', true),
        (4, 'หลอดไฟ โซน 4 (กลางหลัง)', true),
        (5, 'หลอดไฟ โซน 5 (ช่วงหลัง)', true),
        (6, 'หลอดไฟ โซน 6 (ท้ายห้อง)', true)
      ON CONFLICT (id) DO NOTHING;

      INSERT INTO room_sensors (
        id, room_code, people_count, temp_c, humidity_rh, co2_ppm,
        vent_on, sim_running, sim_minutes, control_source, external_sync_status
      ) VALUES (
        1, 'TC2-301', 0, 24.5, 50, 420,
        false, false, 0, 'manual', 'idle'
      )
      ON CONFLICT (id) DO NOTHING;
    `);

    pool = candidatePool;
    dbMode = 'postgresql';
    dbInitialized = true;
    console.log('Connected to PostgreSQL database (ac_units, light_units & room_sensors ready).');
  } catch (err) {
    console.warn('PostgreSQL connection failed:', err.message);
    if (!USE_MEMORY_FALLBACK) {
      process.exit(1);
    }
    dbMode = 'memory';
    dbInitialized = true;
    console.warn('Falling back to in-memory store.');
  }
}

async function getAllAcUnits() {
  if (dbMode === 'postgresql') {
    const result = await pool.query(
      'SELECT id, name, is_on, temp_c::float AS temp_c, updated_at FROM ac_units ORDER BY id ASC'
    );
    return result.rows;
  }
  return memoryAcUnits;
}

async function getAllLightUnits() {
  if (dbMode === 'postgresql') {
    const result = await pool.query(
      'SELECT id, name, is_on, updated_at FROM light_units ORDER BY id ASC'
    );
    return result.rows;
  }
  return memoryLightUnits;
}

app.get('/api/health', async (req, res) => {
  try {
    if (dbMode === 'postgresql') {
      await pool.query('SELECT 1');
    }
    res.json({ status: 'ok', db: dbMode === 'postgresql' ? 'connected' : 'memory', dbMode });
  } catch (err) {
    res.status(500).json({ status: 'error', message: err.message });
  }
});

// เข้าสู่ระบบ (ตาราง admins และ users)
app.post('/api/login', async (req, res) => {
  const rawId = req.body.id ?? req.body.username;
  const rawPass = req.body.pass ?? req.body.password;
  const requestedRole = req.body.role;

  if (rawId === undefined || rawId === '' || !rawPass) {
    return res.status(400).json({ error: 'กรุณากรอก ID และรหัสผ่าน' });
  }

  const idStr = String(rawId).trim();
  const rolesToCheck =
    requestedRole === 'admin' || requestedRole === 'user'
      ? [requestedRole]
      : ['admin', 'user'];

  try {
    for (const r of rolesToCheck) {
      const table = r === 'admin' ? 'admins' : 'users';
      if (dbMode === 'postgresql') {
        const result = await pool.query(
          `SELECT id FROM ${table} WHERE id::text = $1 AND pass = $2`,
          [idStr, rawPass]
        );
        if (result.rows.length > 0) {
          const found = result.rows[0];
          return res.json({
            message: 'เข้าสู่ระบบสำเร็จ',
            role: r,
            dbMode,
            user: { id: found.id, username: String(found.id), role: r },
          });
        }
      } else {
        const list = r === 'admin' ? memoryAdmins : memoryUsers;
        const found = list.find((u) => String(u.id) === idStr && u.pass === rawPass);
        if (found) {
          return res.json({
            message: 'เข้าสู่ระบบสำเร็จ',
            role: r,
            dbMode,
            user: { id: found.id, username: String(found.id), role: r },
          });
        }
      }
    }

    return res.status(401).json({ error: 'ID หรือรหัสผ่านไม่ถูกต้อง' });
  } catch (err) {
    console.error('Login error:', err);
    return res.status(500).json({ error: err.message });
  }
});

app.post('/api/register', async (req, res) => {
  const rawId = req.body.id ?? req.body.username;
  const rawPass = req.body.pass ?? req.body.password;
  const role = req.body.role === 'admin' ? 'admin' : 'user';

  const parsedId = parseInt(String(rawId).trim(), 10);
  if (Number.isNaN(parsedId) || !rawPass) {
    return res.status(400).json({ error: 'กรุณากรอก ID เป็นตัวเลข (เช่น 2) และรหัสผ่าน' });
  }

  const table = role === 'admin' ? 'admins' : 'users';

  try {
    if (dbMode === 'postgresql') {
      const exists = await pool.query(`SELECT id FROM ${table} WHERE id = $1`, [parsedId]);
      if (exists.rows.length > 0) {
        return res.status(409).json({ error: `ID ${parsedId} มีอยู่ในตาราง ${table} แล้ว` });
      }
      await pool.query(`INSERT INTO ${table} (id, pass) VALUES ($1, $2)`, [parsedId, rawPass]);
    } else {
      const list = role === 'admin' ? memoryAdmins : memoryUsers;
      if (list.some((u) => u.id === parsedId)) {
        return res.status(409).json({ error: `ID ${parsedId} มีอยู่แล้ว` });
      }
      list.push({ id: parsedId, pass: rawPass });
    }

    return res.status(201).json({
      message: 'สมัครสมาชิกสำเร็จ',
      role,
      dbMode,
      user: { id: parsedId, username: String(parsedId), role },
    });
  } catch (err) {
    console.error('Register error:', err);
    return res.status(500).json({ error: err.message });
  }
});

// ==================== Air Conditioner Database API ====================

app.get('/api/ac', async (req, res) => {
  try {
    const units = await getAllAcUnits();
    res.json({ dbMode, units });
  } catch (err) {
    console.error('GET /api/ac error:', err);
    res.status(500).json({ error: err.message });
  }
});

app.post('/api/ac/toggle', async (req, res) => {
  const unitId = parseInt(req.body.id, 10);
  const explicitState = typeof req.body.is_on === 'boolean' ? req.body.is_on : null;

  if (Number.isNaN(unitId) || unitId < 1 || unitId > 4) {
    return res.status(400).json({ error: 'กรุณาระบุแอร์ id 1 ถึง 4' });
  }

  try {
    if (dbMode === 'postgresql') {
      if (explicitState === null) {
        await pool.query(
          'UPDATE ac_units SET is_on = NOT is_on, updated_at = CURRENT_TIMESTAMP WHERE id = $1',
          [unitId]
        );
      } else {
        await pool.query(
          'UPDATE ac_units SET is_on = $1, updated_at = CURRENT_TIMESTAMP WHERE id = $2',
          [explicitState, unitId]
        );
      }
    } else {
      memoryAcUnits = memoryAcUnits.map((u) =>
        u.id === unitId
          ? { ...u, is_on: explicitState === null ? !u.is_on : explicitState, updated_at: new Date().toISOString() }
          : u
      );
    }

    const units = await getAllAcUnits();
    res.json({ dbMode, units });
  } catch (err) {
    console.error('POST /api/ac/toggle error:', err);
    res.status(500).json({ error: err.message });
  }
});

app.post('/api/ac/all', async (req, res) => {
  const isOn = Boolean(req.body.is_on);

  try {
    if (dbMode === 'postgresql') {
      await pool.query('UPDATE ac_units SET is_on = $1, updated_at = CURRENT_TIMESTAMP', [isOn]);
    } else {
      const now = new Date().toISOString();
      memoryAcUnits = memoryAcUnits.map((u) => ({ ...u, is_on: isOn, updated_at: now }));
    }

    const units = await getAllAcUnits();
    res.json({ dbMode, units });
  } catch (err) {
    console.error('POST /api/ac/all error:', err);
    res.status(500).json({ error: err.message });
  }
});

// ==================== Ceiling Lights Database API ====================

app.get('/api/lights', async (req, res) => {
  try {
    const units = await getAllLightUnits();
    res.json({ dbMode, units });
  } catch (err) {
    console.error('GET /api/lights error:', err);
    res.status(500).json({ error: err.message });
  }
});

app.post('/api/lights/toggle', async (req, res) => {
  const zoneId = parseInt(req.body.id, 10);
  const explicitState = typeof req.body.is_on === 'boolean' ? req.body.is_on : null;

  if (Number.isNaN(zoneId) || zoneId < 1 || zoneId > 6) {
    return res.status(400).json({ error: 'กรุณาระบุโซนหลอดไฟ id 1 ถึง 6' });
  }

  try {
    if (dbMode === 'postgresql') {
      if (explicitState === null) {
        await pool.query(
          'UPDATE light_units SET is_on = NOT is_on, updated_at = CURRENT_TIMESTAMP WHERE id = $1',
          [zoneId]
        );
      } else {
        await pool.query(
          'UPDATE light_units SET is_on = $1, updated_at = CURRENT_TIMESTAMP WHERE id = $2',
          [explicitState, zoneId]
        );
      }
    } else {
      memoryLightUnits = memoryLightUnits.map((u) =>
        u.id === zoneId
          ? { ...u, is_on: explicitState === null ? !u.is_on : explicitState, updated_at: new Date().toISOString() }
          : u
      );
    }

    const units = await getAllLightUnits();
    res.json({ dbMode, units });
  } catch (err) {
    console.error('POST /api/lights/toggle error:', err);
    res.status(500).json({ error: err.message });
  }
});

app.post('/api/lights/all', async (req, res) => {
  const isOn = Boolean(req.body.is_on);

  try {
    if (dbMode === 'postgresql') {
      await pool.query('UPDATE light_units SET is_on = $1, updated_at = CURRENT_TIMESTAMP', [isOn]);
    } else {
      const now = new Date().toISOString();
      memoryLightUnits = memoryLightUnits.map((u) => ({ ...u, is_on: isOn, updated_at: now }));
    }

    const units = await getAllLightUnits();
    res.json({ dbMode, units });
  } catch (err) {
    console.error('POST /api/lights/all error:', err);
    res.status(500).json({ error: err.message });
  }
});

// ==================== Room Simulation & External Sync API ====================

app.use(
  createSimulationRouter({
    getPool: () => pool,
    getDbMode: () => dbMode,
    isReady: () => dbInitialized,
    getMemoryAcUnits: () => memoryAcUnits,
    setMemoryAcUnits: (next) => {
      memoryAcUnits = next;
    },
    getMemoryLightUnits: () => memoryLightUnits,
    setMemoryLightUnits: (next) => {
      memoryLightUnits = next;
    },
  })
);

// ==================== Serve Static Web + Unity WebGL (All-in-One HTTP Server) ====================

const frontendDistPath = path.join(__dirname, '../frontend/dist');
const frontendPublicPath = path.join(__dirname, '../frontend/public');

const setUnityHeaders = (res, filePath) => {
  if (filePath.endsWith('.wasm')) {
    res.setHeader('Content-Type', 'application/wasm');
  } else if (filePath.endsWith('.data')) {
    res.setHeader('Content-Type', 'application/octet-stream');
  }
};

if (fs.existsSync(frontendPublicPath)) {
  app.use(express.static(frontendPublicPath, { setHeaders: setUnityHeaders }));
}

if (fs.existsSync(frontendDistPath)) {
  app.use(express.static(frontendDistPath, { setHeaders: setUnityHeaders }));
  app.get('*', (req, res, next) => {
    if (req.path.startsWith('/api')) return next();
    res.sendFile(path.join(frontendDistPath, 'index.html'));
  });
}

function getLocalIPv4Addresses() {
  const nets = os.networkInterfaces();
  const ips = [];
  for (const name of Object.keys(nets)) {
    for (const net of nets[name] || []) {
      if (net.family === 'IPv4' && !net.internal) {
        ips.push({ name, address: net.address });
      }
    }
  }
  return ips;
}

initDatabase().then(() => {
  app.listen(PORT, '0.0.0.0', () => {
    console.log('\n======================================================');
    console.log(`  Smart Building TC2-301 HTTP Server (DB: ${dbMode})`);
    console.log('======================================================');
    console.log(`  Local (เครื่องนี้):   http://localhost:${PORT}`);
    const ips = getLocalIPv4Addresses();
    if (ips.length > 0) {
      console.log('  Network (ส่งให้เครื่องอื่นเข้าใช้งาน):');
      for (const ip of ips) {
        console.log(`    -> http://${ip.address}:${PORT}   (${ip.name})`);
      }
    }
    console.log('======================================================\n');
  });
});
