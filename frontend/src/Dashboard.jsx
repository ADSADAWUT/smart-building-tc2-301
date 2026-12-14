// [ส่วนรับผิดชอบ: ภัทร] หน้าเว็บหลัก แสดงผลห้อง 3D แผงควบคุมอุปกรณ์ และข้อมูลเซนเซอร์
import { useEffect, useRef, useState } from 'react';
import { Unity, useUnityContext } from 'react-unity-webgl';
import './Dashboard.css';

const DEFAULT_AC_UNITS = [
  { id: 1, name: 'แอร์ตัวที่ 1 (ช่องเสา 2)', is_on: true, temp_c: 25.0 },
  { id: 2, name: 'แอร์ตัวที่ 2 (ช่องเสา 3)', is_on: true, temp_c: 25.0 },
  { id: 3, name: 'แอร์ตัวที่ 3 (ช่องเสา 4)', is_on: true, temp_c: 25.0 },
  { id: 4, name: 'แอร์ตัวที่ 4 (ช่องเสา 5)', is_on: true, temp_c: 25.0 },
];

const DEFAULT_LIGHT_UNITS = [
  { id: 1, name: 'หลอดไฟ โซน 1 (หน้ากระดาน)', is_on: true },
  { id: 2, name: 'หลอดไฟ โซน 2 (ช่วงหน้า)', is_on: true },
  { id: 3, name: 'หลอดไฟ โซน 3 (กลางหน้า)', is_on: true },
  { id: 4, name: 'หลอดไฟ โซน 4 (กลางหลัง)', is_on: true },
  { id: 5, name: 'หลอดไฟ โซน 5 (ช่วงหลัง)', is_on: true },
  { id: 6, name: 'หลอดไฟ โซน 6 (ท้ายห้อง)', is_on: true },
];

const DEFAULT_SENSORS = {
  temp_c: 25.0,
  humidity_rh: 52,
  co2_ppm: 620,
  people_count: 8,
};

function calculateFallbackSensors(people) {
  const safePeople = Math.max(0, Math.min(999, Number(people) || 0));
  const temp_c = Number((24.2 + safePeople * 0.012).toFixed(1));
  const humidity_rh = Math.min(95, Math.round(48 + safePeople * 0.06));
  const co2_ppm = Math.round(420 + safePeople * 14);
  return {
    temp_c,
    humidity_rh,
    co2_ppm,
    people_count: safePeople,
  };
}

export default function Dashboard({ currentUser, dbMode: initialDbMode, onLogout }) {
  const isAdmin = currentUser?.role?.toLowerCase() === 'admin';
  const [sidebarOpen, setSidebarOpen] = useState(() =>
    typeof window !== 'undefined' ? window.innerWidth >= 900 : true
  );
  const [acUnits, setAcUnits] = useState(DEFAULT_AC_UNITS);
  const [lightUnits, setLightUnits] = useState(DEFAULT_LIGHT_UNITS);
  const [sensorData, setSensorData] = useState(DEFAULT_SENSORS);
  const [activeDbMode, setActiveDbMode] = useState(initialDbMode || '');
  const [acBusy, setAcBusy] = useState(false);
  const [lightBusy, setLightBusy] = useState(false);
  const [simBusy, setSimBusy] = useState(false);
  const [ventOn, setVentOn] = useState(false);
  const [simPeople, setSimPeople] = useState(8);
  const [simActive, setSimActive] = useState(false);

  const { unityProvider, isLoaded, loadingProgression, sendMessage } = useUnityContext({
    loaderUrl: '/unity/Build/Cube.loader.js',
    dataUrl: '/unity/Build/Cube.data',
    frameworkUrl: '/unity/Build/Cube.framework.js',
    codeUrl: '/unity/Build/Cube.wasm',
  });

  const lastSyncedAcMaskRef = useRef('');
  const lastSyncedLightMaskRef = useRef('');
  const lastSyncedSimRef = useRef('');

  function pushAcToUnity(units, force = false) {
    if (!isLoaded || !Array.isArray(units) || units.length === 0) return;
    const mask = [1, 2, 3, 4]
      .map((id) => (units.find((u) => u.id === id)?.is_on ? '1' : '0'))
      .join(',');

    if (force || mask !== lastSyncedAcMaskRef.current) {
      sendMessage('TC2_301_Room', 'SyncACMask', mask);
      lastSyncedAcMaskRef.current = mask;
    }
  }

  function pushLightsToUnity(units, force = false) {
    if (!isLoaded || !Array.isArray(units) || units.length === 0) return;
    const mask = [1, 2, 3, 4, 5, 6]
      .map((id) => (units.find((u) => u.id === id)?.is_on ? '1' : '0'))
      .join(',');

    if (force || mask !== lastSyncedLightMaskRef.current) {
      sendMessage('TC2_301_Room', 'SyncLightMask', mask);
      lastSyncedLightMaskRef.current = mask;
    }
  }

  function pushSimulationToUnity(sensors, force = false) {
    if (!isLoaded || !sensors) return;
    const payload = JSON.stringify({
      people: sensors.people_count,
      temp: sensors.temp_c,
      co2: sensors.co2_ppm,
      humidity: sensors.humidity_rh,
    });

    if (force || payload !== lastSyncedSimRef.current) {
      sendMessage('TC2_301_Room', 'SetSimulationData', payload);
      lastSyncedSimRef.current = payload;
    }
  }

  function normalizeSensorPayload(raw) {
    if (!raw || typeof raw !== 'object') return null;
    const src = raw.sensors || raw.data || raw;
    return {
      temp_c: Number(src.temp_c ?? src.temperature ?? src.temp ?? 25.0),
      humidity_rh: Number(src.humidity_rh ?? src.humidity ?? 52),
      co2_ppm: Number(src.co2_ppm ?? src.co2 ?? 620),
      people_count: Number(src.people_count ?? src.people ?? src.occupancy ?? 0),
    };
  }

  // ซิงค์สถานะแอร์ หลอดไฟ และข้อมูลเซนเซอร์ จาก Backend อัตโนมัติทุก 1.5 วินาที
  useEffect(() => {
    let active = true;

    async function pollDatabaseDevices() {
      try {
        const [acRes, lightRes, sensorRes] = await Promise.all([
          fetch('/api/ac'),
          fetch('/api/lights'),
          fetch('/api/sensors'),
        ]);

        if (acRes.ok) {
          const acData = await acRes.json();
          if (active && Array.isArray(acData.units)) {
            setAcUnits(acData.units);
            if (acData.dbMode) setActiveDbMode(acData.dbMode);
          }
        }

        if (lightRes.ok) {
          const lightData = await lightRes.json();
          if (active && Array.isArray(lightData.units)) {
            setLightUnits(lightData.units);
            if (lightData.dbMode) setActiveDbMode(lightData.dbMode);
          }
        }

        if (sensorRes.ok) {
          const sData = await sensorRes.json();
          const normalized = normalizeSensorPayload(sData);
          if (active && normalized && !Number.isNaN(normalized.co2_ppm)) {
            setSensorData(normalized);
          }
        }
      } catch {
        // ignore transient network errors
      }
    }

    pollDatabaseDevices();
    const timer = setInterval(pollDatabaseDevices, 1500);
    return () => {
      active = false;
      clearInterval(timer);
    };
  }, []);

  useEffect(() => {
    if (isLoaded) {
      pushAcToUnity(acUnits, true);
      pushLightsToUnity(lightUnits, true);
      pushSimulationToUnity(sensorData, true);
    }
  }, [isLoaded]);

  useEffect(() => {
    if (isLoaded) pushAcToUnity(acUnits, false);
  }, [acUnits, isLoaded]);

  useEffect(() => {
    if (isLoaded) pushLightsToUnity(lightUnits, false);
  }, [lightUnits, isLoaded]);

  useEffect(() => {
    if (isLoaded) pushSimulationToUnity(sensorData, false);
  }, [sensorData, isLoaded]);

  // ==================== คำสั่งจำลองจำนวนคนในห้อง (POST /api/simulate + GET /api/sensors) ====================
  async function handleRunSimulation(targetPeople, activeFlag = true) {
    const safePeople = Math.max(0, Math.min(999, Number(targetPeople) || 0));
    setSimPeople(safePeople);
    setSimActive(activeFlag);

    // อัปเดตตัวเลขล่วงหน้าทันที (Optimistic Update) เพื่อให้ตอบสนองไว
    const optimisticSensors = calculateFallbackSensors(safePeople);
    setSensorData(optimisticSensors);

    setSimBusy(true);
    try {
      const res = await fetch('/api/simulate', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ people: safePeople }),
      });

      if (res.ok) {
        const simResult = await res.json();
        const parsedFromSim = normalizeSensorPayload(simResult);
        if (parsedFromSim && !Number.isNaN(parsedFromSim.co2_ppm)) {
          setSensorData(parsedFromSim);
        } else {
          const refreshRes = await fetch('/api/sensors');
          if (refreshRes.ok) {
            const freshData = await refreshRes.json();
            const parsedFresh = normalizeSensorPayload(freshData);
            if (parsedFresh && !Number.isNaN(parsedFresh.co2_ppm)) {
              setSensorData(parsedFresh);
            }
          }
        }
      }
    } catch {
      // ใช้ค่า optimisticSensors ต่อไปหาก Backend ยังไม่ได้สร้าง route /api/simulate
    } finally {
      setSimBusy(false);
    }
  }

  // ==================== คำสั่งเปิด-ปิดแอร์ (PostgreSQL + Unity Aura) ====================
  async function handleToggleSingleAC(unitId, nextState) {
    const optimistic = acUnits.map((u) => (u.id === unitId ? { ...u, is_on: nextState } : u));
    setAcUnits(optimistic);
    if (isLoaded) {
      sendMessage('TC2_301_Room', 'SetSingleAC', `${unitId}:${nextState ? 'on' : 'off'}`);
      lastSyncedAcMaskRef.current = [1, 2, 3, 4]
        .map((id) => (optimistic.find((u) => u.id === id)?.is_on ? '1' : '0'))
        .join(',');
    }

    setAcBusy(true);
    try {
      const res = await fetch('/api/ac/toggle', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ id: unitId, is_on: nextState }),
      });
      if (res.ok) {
        const data = await res.json();
        if (Array.isArray(data.units)) {
          setAcUnits(data.units);
          pushAcToUnity(data.units, true);
        }
      }
    } finally {
      setAcBusy(false);
    }
  }

  async function handleToggleAllAC(nextState) {
    const optimistic = acUnits.map((u) => ({ ...u, is_on: nextState }));
    setAcUnits(optimistic);
    if (isLoaded) {
      sendMessage('TC2_301_Room', 'SetAC', nextState ? 'on' : 'off');
      lastSyncedAcMaskRef.current = nextState ? '1,1,1,1' : '0,0,0,0';
    }

    setAcBusy(true);
    try {
      const res = await fetch('/api/ac/all', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ is_on: nextState }),
      });
      if (res.ok) {
        const data = await res.json();
        if (Array.isArray(data.units)) {
          setAcUnits(data.units);
          pushAcToUnity(data.units, true);
        }
      }
    } finally {
      setAcBusy(false);
    }
  }

  // ==================== คำสั่งเปิด-ปิดหลอดไฟเพดาน (PostgreSQL + Unity Glow & Aura) ====================
  async function handleToggleSingleLight(zoneId, nextState) {
    const optimistic = lightUnits.map((u) => (u.id === zoneId ? { ...u, is_on: nextState } : u));
    setLightUnits(optimistic);
    if (isLoaded) {
      sendMessage('TC2_301_Room', 'SetSingleLightZone', `${zoneId}:${nextState ? 'on' : 'off'}`);
      lastSyncedLightMaskRef.current = [1, 2, 3, 4, 5, 6]
        .map((id) => (optimistic.find((u) => u.id === id)?.is_on ? '1' : '0'))
        .join(',');
    }

    setLightBusy(true);
    try {
      const res = await fetch('/api/lights/toggle', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ id: zoneId, is_on: nextState }),
      });
      if (res.ok) {
        const data = await res.json();
        if (Array.isArray(data.units)) {
          setLightUnits(data.units);
          pushLightsToUnity(data.units, true);
        }
      }
    } finally {
      setLightBusy(false);
    }
  }

  async function handleToggleAllLights(nextState) {
    const optimistic = lightUnits.map((u) => ({ ...u, is_on: nextState }));
    setLightUnits(optimistic);
    if (isLoaded) {
      sendMessage('TC2_301_Room', 'SetLighting', nextState ? 'on' : 'off');
      lastSyncedLightMaskRef.current = nextState ? '1,1,1,1,1,1' : '0,0,0,0,0,0';
    }

    setLightBusy(true);
    try {
      const res = await fetch('/api/lights/all', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ is_on: nextState }),
      });
      if (res.ok) {
        const data = await res.json();
        if (Array.isArray(data.units)) {
          setLightUnits(data.units);
          pushLightsToUnity(data.units, true);
        }
      }
    } finally {
      setLightBusy(false);
    }
  }

  function toggleVentilation(next) {
    setVentOn(next);
    if (isLoaded) sendMessage('TC2_301_Room', 'SetVentilation', next ? 'on' : 'off');
  }

  function resetCamera() {
    if (isLoaded) sendMessage('TC2_301_Room', 'ResetCamera', '');
  }

  const allAcOn = acUnits.every((u) => u.is_on);
  const activeAcCount = acUnits.filter((u) => u.is_on).length;

  const allLightsOn = lightUnits.every((u) => u.is_on);
  const activeLightCount = lightUnits.filter((u) => u.is_on).length;

  const isTempHigh = sensorData.temp_c > 27.0;
  const isCo2High = sensorData.co2_ppm > 1000;

  return (
    <div className="fullscreen-container">
      {!isLoaded && (
        <div className="unity-loading-overlay">
          <div className="loading-spinner" />
          <p>กำลังโหลดห้อง 3D TC2-301... ({Math.round(loadingProgression * 100)}%)</p>
        </div>
      )}
      <Unity
        unityProvider={unityProvider}
        className="unity-fullscreen"
        tabIndex={-1}
        style={{ display: isLoaded ? 'block' : 'none' }}
      />

      <div className="vignette" />

      {/* Top Bar */}
      <header className="overlay-topbar">
        <div className="topbar-left">
          <span className="topbar-logo">🏢</span>
          <span className="topbar-title-full">Smart Building TC2-301</span>
          <span className="topbar-title-short">TC2-301</span>
          <span className={`badge ${currentUser.role}`}>{currentUser.role}</span>
        </div>
        <div className="topbar-right">
          <span className="topbar-user">
            <span className="user-icon">👤 </span>ID: {currentUser.username}
          </span>
          {activeDbMode && (
            <span
              className={`db-pill ${activeDbMode === 'postgresql' ? 'pg' : 'mem'}`}
              title={activeDbMode === 'postgresql' ? 'PostgreSQL Connected' : 'Memory Fallback'}
            >
              <span>{activeDbMode === 'postgresql' ? '🟢' : '🟡'}</span>
              <span className="db-text-full">{activeDbMode === 'postgresql' ? ' PostgreSQL' : ' Memory'}</span>
              <span className="db-text-short">{activeDbMode === 'postgresql' ? ' PG' : ' MEM'}</span>
            </span>
          )}
          <button
            type="button"
            className="topbar-panel-btn"
            onClick={() => setSidebarOpen(!sidebarOpen)}
            title="แผงควบคุม"
          >
            {sidebarOpen ? '✕ ปิดแผง' : '🎛️ ควบคุม'}
          </button>
          <button className="logout-btn" onClick={onLogout}>
            <span className="logout-full">ออกจากระบบ</span>
            <span className="logout-short">ออก</span>
          </button>
        </div>
      </header>

      {!sidebarOpen && (
        <button
          type="button"
          className="mobile-fab-toggle"
          onClick={() => setSidebarOpen(true)}
        >
          🎛️ แผงควบคุม ({activeAcCount}/4 แอร์ • {activeLightCount}/6 ไฟ)
        </button>
      )}

      {/* Sidebar */}
      <aside className={`overlay-sidebar ${sidebarOpen ? 'open' : ''}`}>
        <div className="sidebar-header">
          <div className="sheet-handle" />
          <div className="sidebar-header-row">
            <span className="sidebar-header-title">🎛️ แผงควบคุมห้อง</span>
            <button
              type="button"
              className="sidebar-close-btn"
              onClick={() => setSidebarOpen(false)}
              aria-label="ปิดแผงควบคุม"
            >
              ✕
            </button>
          </div>
        </div>
        <h3>❄️ ควบคุมแอร์ (Database Sync)</h3>
        <div className="control-grid">
          <div className="control-item master-ac">
            <div>
              <div style={{ fontWeight: 700, color: '#f8fafc' }}>แอร์ทั้งหมด ({activeAcCount}/4)</div>
              <div style={{ fontSize: '0.73rem', color: '#38bdf8' }}>
                เปิด = ออร่าสีฟ้ารอบตัวแอร์
              </div>
            </div>
            <label className="toggle-switch">
              <input
                type="checkbox"
                checked={allAcOn}
                disabled={acBusy}
                onChange={(e) => handleToggleAllAC(e.target.checked)}
              />
              <span className="toggle-slider"></span>
            </label>
          </div>

          {acUnits.map((unit) => (
            <div key={unit.id} className={`control-item ac-unit-row ${unit.is_on ? 'ac-active' : ''}`}>
              <div className="ac-unit-info">
                <span className="ac-unit-title">❄️ {unit.name}</span>
              </div>
              <label className="toggle-switch">
                <input
                  type="checkbox"
                  checked={Boolean(unit.is_on)}
                  disabled={acBusy}
                  onChange={(e) => handleToggleSingleAC(unit.id, e.target.checked)}
                />
                <span className="toggle-slider"></span>
              </label>
            </div>
          ))}
        </div>

        <h3>💡 ควบคุมหลอดไฟเพดาน (Database Sync)</h3>
        <div className="control-grid">
          <div className="control-item master-light">
            <div>
              <div style={{ fontWeight: 700, color: '#f8fafc' }}>
                หลอดไฟทั้งหมด ({activeLightCount}/6 โซน)
              </div>
              <div style={{ fontSize: '0.73rem', color: '#fde047' }}>
                เปิด = ไฟออก
              </div>
            </div>
            <label className="toggle-switch">
              <input
                type="checkbox"
                checked={allLightsOn}
                disabled={lightBusy}
                onChange={(e) => handleToggleAllLights(e.target.checked)}
              />
              <span className="toggle-slider"></span>
            </label>
          </div>

          {lightUnits.map((zone) => (
            <div key={zone.id} className={`control-item light-unit-row ${zone.is_on ? 'light-active' : ''}`}>
              <div className="ac-unit-info">
                <span className="ac-unit-title">💡 {zone.name}</span>
              </div>
              <label className="toggle-switch">
                <input
                  type="checkbox"
                  checked={Boolean(zone.is_on)}
                  disabled={lightBusy}
                  onChange={(e) => handleToggleSingleLight(zone.id, e.target.checked)}
                />
                <span className="toggle-slider"></span>
              </label>
            </div>
          ))}
        </div>

        <h3>🎛️ อุปกรณ์อื่น & มุมกล้อง</h3>
        <div className="control-grid">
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

        {isAdmin && (
          <div className="simulate-section">
            <h3>🧪 Simulate จำลองคนในห้อง (Admin)</h3>
            <div className="control-grid">
              <div className="control-item simulate-box">
                <div className="simulate-header">
                  <span>👥 จำนวนคนในห้อง</span>
                  <input
                    type="number"
                    min="0"
                    max="999"
                    value={simPeople}
                    disabled={simBusy}
                    onChange={(e) => {
                      const val = Math.max(0, Math.min(999, Number(e.target.value) || 0));
                      setSimPeople(val);
                    }}
                    className="simulate-number-input"
                  />
                </div>

                <input
                  type="range"
                  min="0"
                  max="999"
                  value={simPeople}
                  disabled={simBusy}
                  onChange={(e) => {
                    const val = Number(e.target.value);
                    setSimPeople(val);
                    if (simActive) handleRunSimulation(val, true);
                  }}
                  className="simulate-slider"
                />

                <div className="simulate-actions">
                  <button
                    type="button"
                    className={`sim-btn run ${simActive ? 'active' : ''}`}
                    disabled={simBusy}
                    onClick={() => handleRunSimulation(simPeople, true)}
                  >
                    {simBusy ? 'กำลังส่ง...' : `▶ รันจำลอง (${simPeople} คน)`}
                  </button>
                  <button
                    type="button"
                    className="sim-btn reset"
                    disabled={simBusy}
                    onClick={() => handleRunSimulation(0, false)}
                  >
                    ↺ รีเซ็ต (0)
                  </button>
                </div>
              </div>
            </div>
          </div>
        )}

        <h3>📊 ข้อมูลเซนเซอร์</h3>
        <div className="sensor-grid">
          <div className={`sensor-item ${isTempHigh ? 'sensor-alert-item' : ''}`}>
            <span className="sensor-icon">🌡️</span>
            <span className="sensor-label">อุณหภูมิ</span>
            <span className={`sensor-value ${isTempHigh ? 'sensor-alert-danger' : ''}`}>
              {sensorData.temp_c.toFixed(1)} °C
            </span>
          </div>
          <div className="sensor-item">
            <span className="sensor-icon">💧</span>
            <span className="sensor-label">ความชื้น</span>
            <span className="sensor-value">{sensorData.humidity_rh} %RH</span>
          </div>
          <div className={`sensor-item ${isCo2High ? 'sensor-alert-item' : ''}`}>
            <span className="sensor-icon">🫁</span>
            <span className="sensor-label">CO₂</span>
            <span className={`sensor-value ${isCo2High ? 'sensor-alert-danger' : ''}`}>
              {sensorData.co2_ppm} ppm
            </span>
          </div>
          <div className="sensor-item">
            <span className="sensor-icon">👥</span>
            <span className="sensor-label">จำนวนคน</span>
            <span className="sensor-value">{sensorData.people_count} คน</span>
          </div>
        </div>
      </aside>

      <footer className="overlay-bottombar">
        <span>กลุ่มที่ 3 — Digital Twin, UI & Secure Integration</span>
        <span>RMUTL • Smart Building TC2-301</span>
      </footer>
    </div>
  );
}