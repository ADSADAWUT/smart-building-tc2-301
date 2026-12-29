CREATE TABLE IF NOT EXISTS users (
  id BIGSERIAL PRIMARY KEY,
  email TEXT NOT NULL UNIQUE,
  password_hash TEXT NOT NULL,
  role TEXT NOT NULL DEFAULT 'user' CHECK (role IN ('user', 'admin')),
  created_at TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE TABLE IF NOT EXISTS audit_logs (
  id BIGSERIAL PRIMARY KEY,
  created_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
  actor_id TEXT,
  actor_role TEXT,
  source_type TEXT NOT NULL,
  client_group TEXT,
  action TEXT NOT NULL,
  endpoint TEXT NOT NULL,
  method TEXT NOT NULL,
  status_code INTEGER NOT NULL,
  ip_address TEXT,
  user_agent TEXT,
  meta JSONB NOT NULL DEFAULT '{}'::jsonb
);

CREATE INDEX IF NOT EXISTS idx_audit_logs_created_at ON audit_logs (created_at DESC);
CREATE INDEX IF NOT EXISTS idx_audit_logs_action ON audit_logs (action);

CREATE TABLE IF NOT EXISTS room_telemetry (
  id BIGSERIAL PRIMARY KEY,
  room_code TEXT NOT NULL DEFAULT 'TC2-301',
  temperature_c DOUBLE PRECISION NOT NULL,
  humidity_pct DOUBLE PRECISION NOT NULL,
  co2_ppm INTEGER NOT NULL,
  people_count INTEGER NOT NULL DEFAULT 0,
  recorded_at TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE INDEX IF NOT EXISTS idx_room_telemetry_recorded ON room_telemetry (room_code, recorded_at DESC);

CREATE TABLE IF NOT EXISTS device_states (
  device_key TEXT PRIMARY KEY,
  device_type TEXT NOT NULL,
  scope_group TEXT NOT NULL,
  is_on BOOLEAN NOT NULL DEFAULT FALSE,
  target_temp_c DOUBLE PRECISION,
  updated_by TEXT,
  updated_at TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

INSERT INTO device_states (device_key, device_type, scope_group, is_on, target_temp_c)
VALUES
  ('ac-1', 'ac', 'unit', FALSE, 25.0),
  ('ac-2', 'ac', 'unit', FALSE, 25.0),
  ('light-zone-a', 'light', 'zone', FALSE, NULL),
  ('light-zone-b', 'light', 'zone', FALSE, NULL),
  ('vent-main', 'vent', 'room', FALSE, NULL)
ON CONFLICT (device_key) DO NOTHING;
