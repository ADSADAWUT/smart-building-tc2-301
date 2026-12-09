require('dotenv').config();
const express = require('express');
const cors = require('cors');
const { Pool } = require('pg');

const app = express();
const PORT = process.env.PORT || 3001;

app.use(cors());
app.use(express.json());

const pool = new Pool({
  connectionString: process.env.DATABASE_URL,
});

// ทดสอบว่าต่อ Database ติดไหม
app.get('/api/health', async (req, res) => {
  try {
    await pool.query('SELECT 1');
    res.json({ status: 'ok', db: 'connected' });
  } catch (err) {
    res.status(500).json({ status: 'error', message: err.message });
  }
});

// ตัวอย่าง login แยกเช็กตาราง admins และ users
app.post('/api/login', async (req, res) => {
  const { id, pass, role } = req.body; // role: 'admin' หรือ 'user'
  const table = role === 'admin' ? 'admins' : 'users';

  try {
    const result = await pool.query(
      `SELECT id FROM ${table} WHERE id = $1 AND pass = $2`,
      [id, pass]
    );

    if (result.rows.length === 0) {
      return res.status(401).json({ message: 'id หรือ pass ไม่ถูกต้อง' });
    }

    res.json({ message: 'เข้าสู่ระบบสำเร็จ', role, user: result.rows[0] });
  } catch (err) {
    res.status(500).json({ error: err.message });
  }
});

app.listen(PORT, () => {
  console.log(`Server running on http://localhost:${PORT}`);
});