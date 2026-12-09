import { useState } from 'react';
import { Unity, useUnityContext } from 'react-unity-webgl';

function UnityRoomView({ currentUser, dbMode, onLogout }) {
  const isAdmin = currentUser.role === 'admin';
  const [sidebarOpen, setSidebarOpen] = useState(false);
  const [acOn, setAcOn] = useState(true);
  const [lightingOn, setLightingOn] = useState(true);
  const [ventOn, setVentOn] = useState(false);

  const { unityProvider, isLoaded, loadingProgression, sendMessage } = useUnityContext({
    loaderUrl: '/unity/Build/Cube.loader.js',
    dataUrl: '/unity/Build/Cube.data',
    frameworkUrl: '/unity/Build/Cube.framework.js',
    codeUrl: '/unity/Build/Cube.wasm',
  });

  function toggleAC(next) {
    setAcOn(next);
    if (isLoaded) sendMessage('TC2_301_Room', 'SetAC', next ? 'on' : 'off');
  }

  function toggleLighting(next) {
    setLightingOn(next);
    if (isLoaded) sendMessage('TC2_301_Room', 'SetLighting', next ? 'on' : 'off');
  }

  function toggleVentilation(next) {
    setVentOn(next);
    if (isLoaded) sendMessage('TC2_301_Room', 'SetVentilation', next ? 'on' : 'off');
  }

  function resetCamera() {
    if (isLoaded) sendMessage('TC2_301_Room', 'ResetCamera', '');
  }

  return (
    <div className="fullscreen-container">
      {/* Unity Canvas — เต็มจอ อยู่ชั้นล่างสุด */}
      {!isLoaded && (
        <div className="unity-loading-overlay">
          <div className="loading-spinner" />
          <p>กำลังโหลด Unity WebGL... ({Math.round(loadingProgression * 100)}%)</p>
        </div>
      )}
      <Unity
        unityProvider={unityProvider}
        className="unity-fullscreen"
        tabIndex={-1}
        style={{ display: isLoaded ? 'block' : 'none' }}
      />

      {/* Vignette — ขอบสีดำเฟดเข้ามา */}
      <div className="vignette" />

      {/* ===== UI Overlay ทับ Unity ===== */}

      {/* Top Bar */}
      <header className="overlay-topbar">
        <div className="topbar-left">
          <span className="topbar-logo">🏢</span>
          <span className="topbar-title">Smart Building TC2-301</span>
          <span className={`badge ${currentUser.role}`}>{currentUser.role}</span>
        </div>
        <div className="topbar-right">
          <span className="topbar-user">
            👤 {currentUser.username}
          </span>
          {dbMode && <span className="topbar-db">({dbMode})</span>}
          <button className="logout-btn" onClick={onLogout}>
            ออกจากระบบ
          </button>
        </div>
      </header>

      {/* Role Banner — กลางจอ ตัวใหญ่ */}
      <div className={`overlay-role-text ${isAdmin ? 'admin' : 'user'}`}>
        {isAdmin ? 'admin id' : 'user id'}
      </div>

      {/* Sidebar Toggle */}
      <button
        className="sidebar-toggle"
        onClick={() => setSidebarOpen(!sidebarOpen)}
        title="แผงควบคุม"
      >
        {sidebarOpen ? '✕' : '☰'}
      </button>

      {/* Sidebar — แสดงค่าเซนเซอร์ + ปุ่มควบคุมอุปกรณ์ */}
      <aside className={`overlay-sidebar ${sidebarOpen ? 'open' : ''}`}>
        <h3>📊 ข้อมูลเซนเซอร์</h3>
        <div className="sensor-grid">
          <div className="sensor-item">
            <span className="sensor-icon">🌡️</span>
            <span className="sensor-label">อุณหภูมิ</span>
            <span className="sensor-value">25.5 °C</span>
          </div>
          <div className="sensor-item">
            <span className="sensor-icon">💧</span>
            <span className="sensor-label">ความชื้น</span>
            <span className="sensor-value">52 %RH</span>
          </div>
          <div className="sensor-item">
            <span className="sensor-icon">🫁</span>
            <span className="sensor-label">CO₂</span>
            <span className="sensor-value">620 ppm</span>
          </div>
          <div className="sensor-item">
            <span className="sensor-icon">🌫️</span>
            <span className="sensor-label">PM2.5</span>
            <span className="sensor-value">12 µg/m³</span>
          </div>
          <div className="sensor-item">
            <span className="sensor-icon">👥</span>
            <span className="sensor-label">จำนวนคน</span>
            <span className="sensor-value">8 คน</span>
          </div>
        </div>

        <h3>🎛️ ควบคุมอุปกรณ์</h3>
        <div className="control-grid">
          <div className="control-item">
            <span>❄️ แอร์ (4 ตัว)</span>
            <label className="toggle-switch">
              <input
                type="checkbox"
                checked={acOn}
                onChange={(e) => toggleAC(e.target.checked)}
              />
              <span className="toggle-slider"></span>
            </label>
          </div>
          <div className="control-item">
            <span>💡 แสงสว่าง</span>
            <label className="toggle-switch">
              <input
                type="checkbox"
                checked={lightingOn}
                onChange={(e) => toggleLighting(e.target.checked)}
              />
              <span className="toggle-slider"></span>
            </label>
          </div>
          <div className="control-item">
            <span>🌀 พัดลมเติมอากาศ</span>
            <label className="toggle-switch">
              <input
                type="checkbox"
                checked={ventOn}
                onChange={(e) => toggleVentilation(e.target.checked)}
              />
              <span className="toggle-slider"></span>
            </label>
          </div>
          <button
            type="button"
            className="submit-btn"
            style={{ marginTop: '6px', padding: '9px 12px', fontSize: '0.85rem' }}
            onClick={resetCamera}
            disabled={!isLoaded}
          >
            🎥 รีเซ็ตมุมกล้องห้อง
          </button>
        </div>
      </aside>

      {/* Bottom Info Bar */}
      <footer className="overlay-bottombar">
        <span>กลุ่มที่ 3 — Digital Twin, UI & Secure Integration</span>
        <span>RMUTL • Smart Building TC2-301</span>
      </footer>
    </div>
  );
}

export default function App() {
  const [mode, setMode] = useState('login');
  const [username, setUsername] = useState('');
  const [password, setPassword] = useState('');
  const [role, setRole] = useState('user');
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState('');
  const [success, setSuccess] = useState('');
  const [currentUser, setCurrentUser] = useState(null);
  const [dbMode, setDbMode] = useState('');

  async function handleSubmit(e) {
    e.preventDefault();
    setError('');
    setSuccess('');
    setLoading(true);

    try {
      const endpoint = mode === 'login' ? '/api/login' : '/api/register';
      const payload =
        mode === 'login'
          ? { username, password }
          : { username, password, role };

      const res = await fetch(endpoint, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(payload),
      });

      const data = await res.json();
      if (!res.ok) {
        setError(data.error || 'เกิดข้อผิดพลาด');
        return;
      }

      if (mode === 'register') {
        setSuccess(`สมัครสมาชิก "${data.user.username}" (${data.user.role}) สำเร็จ!`);
      }

      setDbMode(data.dbMode || '');
      setCurrentUser(data.user);
    } catch {
      setError('ไม่สามารถเชื่อมต่อกับเซิร์ฟเวอร์ได้');
    } finally {
      setLoading(false);
    }
  }

  function handleLogout() {
    setCurrentUser(null);
    setUsername('');
    setPassword('');
    setError('');
    setSuccess('');
  }

  function fillDemo(demoUsername, demoPassword) {
    setMode('login');
    setUsername(demoUsername);
    setPassword(demoPassword);
    setError('');
    setSuccess('');
  }

  if (currentUser) {
    return (
      <UnityRoomView
        currentUser={currentUser}
        dbMode={dbMode}
        onLogout={handleLogout}
      />
    );
  }

  return (
    <div className="auth-container">
      <div className="auth-card">
        <div className="auth-header">
          <h1>Smart Building TC2-301</h1>
          <p>กลุ่มที่ 3 — ระบบยืนยันตัวตน (Login / Register)</p>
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
          <div className="form-group">
            <label htmlFor="username">ID / Username</label>
            <input
              id="username"
              type="text"
              placeholder="กรอก ID ของคุณ"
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

          {mode === 'register' && (
            <div className="form-group">
              <label htmlFor="role">ประเภทสิทธิ์ (Role)</label>
              <select
                id="role"
                value={role}
                onChange={(e) => setRole(e.target.value)}
              >
                <option value="user">user</option>
                <option value="admin">admin</option>
              </select>
            </div>
          )}

          <button type="submit" className="submit-btn" disabled={loading}>
            {loading
              ? 'กำลังตรวจสอบ...'
              : mode === 'login'
              ? 'เข้าสู่ระบบ'
              : 'สมัครสมาชิกและเข้าสู่ระบบ'}
          </button>
        </form>

        <div className="demo-box">
          <div>บัญชีทดสอบเริ่มต้น (Password: 123)</div>
          <div className="demo-actions">
            <button type="button" className="demo-btn" onClick={() => fillDemo('admin', '123')}>
              กรอก admin
            </button>
            <button type="button" className="demo-btn" onClick={() => fillDemo('user', '123')}>
              กรอก user
            </button>
          </div>
        </div>
      </div>
    </div>
  );
}
