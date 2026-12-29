const jwt = require('jsonwebtoken');
const User = require('../models/User');

function verifyToken(req, res, next) {
  const authHeader = req.headers['authorization'];
  const token =
    authHeader && authHeader.startsWith('Bearer ')
      ? authHeader.slice(7).trim()
      : null;

  if (!token) {
    return res.status(401).json({ message: 'กรุณาล็อกอินก่อนใช้งาน' });
  }

  if (!process.env.JWT_SECRET) {
    return res.status(500).json({ message: 'ยังไม่ได้ตั้งค่า JWT_SECRET' });
  }

  jwt.verify(token, process.env.JWT_SECRET, (err, decoded) => {
    if (err) {
      return res.status(403).json({ message: 'Token ไม่ถูกต้องหรือหมดอายุ' });
    }
    req.user = decoded;
    return next();
  });
}

async function requireAdmin(req, res, next) {
  try {
    if (!req.user || !req.user.id) {
      return res.status(403).json({ message: 'อนุญาตเฉพาะผู้ดูแลระบบ (admin)' });
    }

    const currentUser = await User.findById(req.user.id).select('username role').lean();
    if (!currentUser || currentUser.role !== 'admin') {
      return res.status(403).json({ message: 'อนุญาตเฉพาะผู้ดูแลระบบ (admin)' });
    }

    req.user.role = currentUser.role;
    req.user.username = currentUser.username;
    return next();
  } catch (err) {
    return res.status(500).json({ message: 'ตรวจสอบสิทธิ์ไม่สำเร็จ' });
  }
}

module.exports = { verifyToken, requireAdmin };
