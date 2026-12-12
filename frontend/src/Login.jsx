// [ส่วนรับผิดชอบ: เจ้าคุณ] หน้าต่างเข้าสู่ระบบและสมัครสมาชิก (เชื่อมกับ Backend / PostgreSQL)
import { useState } from 'react';
import './Login.css';

export default function Login({ onLoginSuccess }) {
  const [mode, setMode] = useState('login');
  const [username, setUsername] = useState('');
  const [password, setPassword] = useState('');
  const [role, setRole] = useState('admin');
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState('');
  const [success, setSuccess] = useState('');

  async function handleSubmit(e) {
    e.preventDefault();
    setError('');
    setSuccess('');
    setLoading(true);

    try {
      const endpoint = mode === 'login' ? '/api/login' : '/api/register';
      const payload =
        mode === 'login'
          ? { id: username, pass: password }
          : { id: username, pass: password, role };

      const res = await fetch(endpoint, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(payload),
      });

      const data = await res.json();
      if (!res.ok) {
        setError(data.error || data.message || 'เกิดข้อผิดพลาด');
        return;
      }

      if (mode === 'register') {
        setSuccess(`สมัครสมาชิก ID "${data.user.username}" (${data.user.role}) สำเร็จ!`);
      }

      onLoginSuccess({
        user: data.user,
        dbMode: data.dbMode || '',
      });
    } catch {
      setError('ไม่สามารถเชื่อมต่อกับเซิร์ฟเวอร์ Backend (พอร์ต 3001) ได้');
    } finally {
      setLoading(false);
    }
  }

  function fillDemo(demoId, demoPass, demoRole) {
    setMode('login');
    setUsername(demoId);
    setPassword(demoPass);
    setRole(demoRole);
    setError('');
    setSuccess('');
  }

  return (
    <div className="auth-container">
      <div className="auth-card">
        <div className="auth-header">
          <h1>Smart Building TC2-301</h1>
          <p>กลุ่มที่ 3 — ระบบยืนยันตัวตน (PostgreSQL)</p>
        </div>

        <div className="tabs">
          <button
            type="button"
            className={`tab-btn ${mode === 'login' ? 'active' : ''}`}
            onClick={() => { setMode('login'); setError(''); setSuccess(''); }}
          >
            เข้าสู่ระบบ (Login)
          </button>
          <button
            type="button"
            className={`tab-btn ${mode === 'register' ? 'active' : ''}`}
            onClick={() => { setMode('register'); setError(''); setSuccess(''); }}
          >
            สมัครสมาชิก (Register)
          </button>
        </div>

        {error && <div className="error-msg">{error}</div>}
        {success && <div className="success-msg">{success}</div>}

        <form onSubmit={handleSubmit}>
          {mode === 'register' && (
            <div className="form-group">
              <label htmlFor="role">ประเภทสิทธิ์ (Role)</label>
              <select
                id="role"
                value={role}
                onChange={(e) => setRole(e.target.value)}
              >
                <option value="admin">admin (ตาราง admins)</option>
                <option value="user">user (ตาราง users)</option>
              </select>
            </div>
          )}

          <div className="form-group">
            <label htmlFor="username">ID</label>
            <input
              id="username"
              type="text"
              placeholder="เช่น 1"
              value={username}
              onChange={(e) => setUsername(e.target.value)}
              required
            />
          </div>

          <div className="form-group">
            <label htmlFor="password">Password</label>
            <input
              id="password"
              type="password"
              placeholder="กรอกรหัสผ่าน"
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              required
            />
          </div>

          <button type="submit" className="submit-btn" disabled={loading}>
            {loading
              ? 'กำลังตรวจสอบ...'
              : mode === 'login'
              ? 'เข้าสู่ระบบ'
              : 'สมัครสมาชิกและเข้าสู่ระบบ'}
          </button>
        </form>

        <div className="demo-box">
          <div>บัญชีใน PostgreSQL (backend_G3)</div>
          <div className="demo-actions">
            <button type="button" className="demo-btn" onClick={() => fillDemo('1', '1234', 'admin')}>
              Admin (ID: 1 / 1234)
            </button>
            <button type="button" className="demo-btn" onClick={() => fillDemo('1', 'abcd', 'user')}>
              User (ID: 1 / abcd)
            </button>
          </div>
        </div>
      </div>
    </div>
  );
}
