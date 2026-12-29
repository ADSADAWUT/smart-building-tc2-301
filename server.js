require('dotenv').config();
const express = require('express');
const cors = require('cors');
const bcrypt = require('bcryptjs');
const jwt = require('jsonwebtoken');
const rateLimit = require('express-rate-limit');
const { Pool } = require('pg');

const app = express();
app.disable('x-powered-by');
app.set('trust proxy', 1);

app.use(cors());
app.use(express.json());

const PORT = process.env.PORT || 3000;
const SECRET_KEY = process.env.JWT_SECRET;

// MongoDB (Auth, Users, AuditLog, Tasks)
require('./db');
const User = require('./models/User');
const AuditLog = require('./models/AuditLog');
const Task = require('./Task');
const { verifyToken, requireAdmin } = require('./middleware/auth');

// PostgreSQL (room_simulation, ac_units)
const pgPool = new Pool({
  connectionString: process.env.PG_DATABASE_URL || process.env.DATABASE_URL,
});

// ค่าคงที่ ASHRAE ห้อง TC2-301
const ROOM_VOLUME_M3 = 784;
const SENSIBLE_HEAT_PER_PERSON_W = 75;
const LATENT_HEAT_PER_PERSON_W = 45;
const AC_COOLING_CAPACITY_W = 9000;
const CO2_GEN_M3_PER_HR_PER_PERSON = 0.0187;
const OUTDOOR_CO2_PPM = 420;
const VENT_OFF_Q_M3_PER_HR = 627;
const VENT_ON_Q_M3_PER_HR = 3136;
const CO2_VENT_THRESHOLD_PPM = 1000;

function calculateSimulation({ peopleCount, activeAcCount, baseTempC = 25.0, baseHumidityRh = 55.0 }) {
  let ventOn = false;
  let co2Ppm = Math.round(
    OUTDOOR_CO2_PPM + ((peopleCount * CO2_GEN_M3_PER_HR_PER_PERSON) / VENT_OFF_Q_M3_PER_HR) * 1000000
  );

  if (co2Ppm >= CO2_VENT_THRESHOLD_PPM) {
    ventOn = true;
    co2Ppm = Math.round(
      OUTDOOR_CO2_PPM + ((peopleCount * CO2_GEN_M3_PER_HR_PER_PERSON) / VENT_ON_Q_M3_PER_HR) * 1000000
    );
  }

  const totalSensibleW = peopleCount * SENSIBLE_HEAT_PER_PERSON_W;
  const totalLatentW = peopleCount * LATENT_HEAT_PER_PERSON_W;
  const totalAcCapacityW = Math.max(0, activeAcCount) * AC_COOLING_CAPACITY_W;

  const effectiveCapacityW = totalAcCapacityW > 0 ? totalAcCapacityW : AC_COOLING_CAPACITY_W;
  const noAcPenaltyC = activeAcCount === 0 && peopleCount > 0 ? 1.5 : 0;

  const sensibleRatio = totalSensibleW / effectiveCapacityW;
  const airChangeFactor = ventOn ? 0.85 : 1.0;
  const rawTempC =
    baseTempC +
    (sensibleRatio * 4.0 * (784 / ROOM_VOLUME_M3)) * airChangeFactor +
    noAcPenaltyC -
    (activeAcCount > 0 && peopleCount === 0 ? 0.5 : 0);

  const tempC = Number(Math.min(42, Math.max(16, rawTempC)).toFixed(2));

  const latentRatio = totalLatentW / effectiveCapacityW;
  const acDehumidifyFactor = activeAcCount > 0 ? Math.min(8, activeAcCount * 1.5) : -2;
  const rawHumidityRh = baseHumidityRh + latentRatio * 12.0 - acDehumidifyFactor;
  const humidityRh = Number(Math.min(95, Math.max(25, rawHumidityRh)).toFixed(2));

  return {
    people_count: peopleCount,
    temp_c: tempC,
    humidity_rh: humidityRh,
    co2_ppm: co2Ppm,
    vent_on: ventOn,
  };
}

async function writeAuditLog({ req, user = null, action, status, meta = {} }) {
  try {
    await AuditLog.create({
      userId: user?.id || null,
      username: user?.username || null,
      role: user?.role || null,
      action,
      status,
      ip: req.ip || req.socket?.remoteAddress || '',
      meta,
    });
  } catch (err) {
    console.error('AuditLog error:', err.message);
  }
}

const authLimiter = rateLimit({
  windowMs: 15 * 60 * 1000,
  max: 10,
  standardHeaders: true,
  legacyHeaders: false,
  message: { message: 'พยายามเข้าสู่ระบบบ่อยเกินไป กรุณารอ 15 นาที' },
});

// Auth
app.post('/register', authLimiter, async (req, res) => {
  try {
    const username =
      typeof req.body.username === 'string' ? req.body.username.trim().toLowerCase() : '';
    const password = typeof req.body.password === 'string' ? req.body.password : '';

    if (username.length < 3 || password.length < 6) {
      return res.status(400).json({
        message: 'username อย่างน้อย 3 ตัวอักษร และ password อย่างน้อย 6 ตัวอักษร',
      });
    }

    const existing = await User.findOne({ username }).lean();
    if (existing) {
      await writeAuditLog({
        req,
        user: { username, role: 'user' },
        action: 'REGISTER',
        status: 'DENIED',
        meta: { reason: 'duplicate_username' },
      });
      return res.status(409).json({ message: 'Username นี้ถูกใช้งานแล้ว' });
    }

    const hashedPassword = await bcrypt.hash(password, 10);
    const newUser = await User.create({ username, password: hashedPassword, role: 'user' });

    await writeAuditLog({
      req,
      user: { id: newUser._id, username: newUser.username, role: newUser.role },
      action: 'REGISTER',
      status: 'SUCCESS',
    });

    return res.status(201).json({
      message: 'สมัครสมาชิกสำเร็จ',
      user: { id: newUser._id, username: newUser.username, role: newUser.role },
    });
  } catch (err) {
    if (err.code === 11000) {
      return res.status(409).json({ message: 'Username นี้ถูกใช้งานแล้ว' });
    }
    return res.status(500).json({ message: 'ระบบขัดข้อง' });
  }
});

app.post('/login', authLimiter, async (req, res) => {
  try {
    const username =
      typeof req.body.username === 'string' ? req.body.username.trim().toLowerCase() : '';
    const password = typeof req.body.password === 'string' ? req.body.password : '';

    if (!username || !password) {
      return res.status(400).json({ message: 'กรุณากรอก username และ password' });
    }

    if (!SECRET_KEY) {
      return res.status(500).json({ message: 'ยังไม่ได้ตั้งค่า JWT_SECRET' });
    }

    const user = await User.findOne({ username });
    if (!user) {
      await writeAuditLog({
        req,
        user: { username },
        action: 'LOGIN',
        status: 'DENIED',
        meta: { reason: 'user_not_found' },
      });
      return res.status(401).json({ message: 'ชื่อผู้ใช้หรือรหัสผ่านไม่ถูกต้อง' });
    }

    const isPasswordValid = await bcrypt.compare(password, user.password);
    if (!isPasswordValid) {
      await writeAuditLog({
        req,
        user: { id: user._id, username: user.username, role: user.role },
        action: 'LOGIN',
        status: 'DENIED',
        meta: { reason: 'invalid_password' },
      });
      return res.status(401).json({ message: 'ชื่อผู้ใช้หรือรหัสผ่านไม่ถูกต้อง' });
    }

    const token = jwt.sign(
      { id: user._id.toString(), username: user.username, role: user.role },
      SECRET_KEY,
      { expiresIn: '1h' }
    );

    await writeAuditLog({
      req,
      user: { id: user._id, username: user.username, role: user.role },
      action: 'LOGIN',
      status: 'SUCCESS',
    });

    return res.json({
      message: 'ล็อกอินสำเร็จ',
      token,
      user: { id: user._id, username: user.username, role: user.role },
    });
  } catch (err) {
    await writeAuditLog({ req, action: 'LOGIN', status: 'ERROR', meta: { error: err.message } });
    return res.status(500).json({ message: 'ระบบขัดข้อง' });
  }
});

app.get('/me', verifyToken, async (req, res) => {
  try {
    const user = await User.findById(req.user.id).select('_id username role').lean();
    if (!user) return res.status(404).json({ message: 'ไม่พบผู้ใช้' });
    return res.json({ user });
  } catch (err) {
    return res.status(500).json({ message: 'ระบบขัดข้อง' });
  }
});

app.get('/admin/audit-logs', verifyToken, requireAdmin, async (req, res) => {
  try {
    const logs = await AuditLog.find().sort({ createdAt: -1 }).limit(100).lean();
    return res.json({ logs });
  } catch (err) {
    return res.status(500).json({ message: 'ดึง Audit Log ไม่สำเร็จ' });
  }
});

// Sensors & Simulation (PostgreSQL)
app.get('/api/sensors', async (req, res) => {
  try {
    const result = await pgPool.query(
      `SELECT people_count, temp_c, humidity_rh, co2_ppm, vent_on
       FROM room_simulation
       ORDER BY id DESC
       LIMIT 1`
    );

    if (result.rows.length === 0) {
      return res.json({
        people_count: 0,
        temp_c: 25.0,
        humidity_rh: 55.0,
        co2_ppm: OUTDOOR_CO2_PPM,
        vent_on: false,
      });
    }

    const row = result.rows[0];
    return res.json({
      people_count: Number(row.people_count),
      temp_c: Number(row.temp_c),
      humidity_rh: Number(row.humidity_rh),
      co2_ppm: Number(row.co2_ppm),
      vent_on: Boolean(row.vent_on),
    });
  } catch (err) {
    console.error('GET /api/sensors error:', err);
    return res.status(500).json({ message: 'ดึงข้อมูลเซ็นเซอร์ไม่สำเร็จ' });
  }
});

app.post('/api/simulate', verifyToken, requireAdmin, async (req, res) => {
  const { people_count } = req.body || {};

  if (
    typeof people_count !== 'number' ||
    !Number.isInteger(people_count) ||
    people_count < 0 ||
    people_count > 999
  ) {
    await writeAuditLog({
      req,
      user: req.user,
      action: 'SIMULATE_ROOM',
      status: 'DENIED',
      meta: { reason: 'invalid_people_count', people_count },
    });
    return res.status(400).json({ message: 'จำนวนคนต้องเป็นจำนวนเต็มระหว่าง 0 ถึง 999' });
  }

  try {
    const acResult = await pgPool.query(
      `SELECT COUNT(*)::int AS active_count FROM ac_units WHERE is_on = TRUE`
    );
    const activeAcCount = acResult.rows[0]?.active_count ?? 0;

    const simulated = calculateSimulation({ peopleCount: people_count, activeAcCount });

    await pgPool.query(
      `INSERT INTO room_simulation (room_code, people_count, temp_c, humidity_rh, co2_ppm, vent_on, updated_at)
       VALUES ('TC2-301', $1, $2, $3, $4, $5, NOW())`,
      [
        simulated.people_count,
        simulated.temp_c,
        simulated.humidity_rh,
        simulated.co2_ppm,
        simulated.vent_on,
      ]
    );

    await writeAuditLog({
      req,
      user: req.user,
      action: 'SIMULATE_ROOM',
      status: 'SUCCESS',
      meta: { room_code: 'TC2-301', activeAcCount, ...simulated },
    });

    return res.json(simulated);
  } catch (err) {
    console.error('POST /api/simulate error:', err);
    await writeAuditLog({
      req,
      user: req.user,
      action: 'SIMULATE_ROOM',
      status: 'ERROR',
      meta: { error: err.message },
    });
    return res.status(500).json({ message: 'จำลองค่าไม่สำเร็จ' });
  }
});

// Tasks (MongoDB)
app.get('/tasks', async (req, res) => {
  try {
    const tasks = await Task.find();
    res.json(tasks);
  } catch (err) {
    res.status(500).json({ message: 'ระบบขัดข้อง', error: err.message });
  }
});

app.post('/tasks', async (req, res) => {
  try {
    const newTask = new Task({ title: req.body.title, priority: req.body.priority });
    await newTask.save();
    res.status(201).json({ message: 'บันทึกสำเร็จ!', task: newTask });
  } catch (err) {
    res.status(400).json({ message: 'ข้อมูลไม่ถูกต้อง', error: err.message });
  }
});

app.put('/tasks/:id', async (req, res) => {
  try {
    const task = await Task.findById(req.params.id);
    if (!task) return res.status(404).json({ message: 'ไม่พบงานหมายเลขนี้' });
    task.completed = !task.completed;
    await task.save();
    res.json({ message: 'อัปเดตสถานะสำเร็จ', task });
  } catch (err) {
    res.status(500).json({ message: 'ID ผิดรูปแบบ หรือระบบขัดข้อง' });
  }
});

app.delete('/tasks/:id', verifyToken, async (req, res) => {
  try {
    const deletedTask = await Task.findByIdAndDelete(req.params.id);
    if (!deletedTask) return res.status(404).json({ message: 'ไม่พบงานหมายเลขนี้' });
    await writeAuditLog({
      req,
      user: req.user,
      action: 'DELETE_TASK',
      status: 'SUCCESS',
      meta: { taskId: req.params.id },
    });
    res.json({ message: 'ลบงานออกจากระบบเรียบร้อยแล้ว' });
  } catch (err) {
    res.status(500).json({ message: 'ID ผิดรูปแบบ หรือระบบขัดข้อง' });
  }
});

app.listen(PORT, () => {
  console.log(`Server กำลังรันอยู่ที่พอร์ต ${PORT}`);
});
