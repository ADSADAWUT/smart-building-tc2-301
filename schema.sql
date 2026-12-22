CREATE TABLE IF NOT EXISTS ac_units (
  id SERIAL PRIMARY KEY,
  unit_code VARCHAR(50) NOT NULL,
  is_on BOOLEAN NOT NULL DEFAULT FALSE,
  capacity_w INTEGER NOT NULL DEFAULT 9000
);

CREATE TABLE IF NOT EXISTS room_simulation (
  id SERIAL PRIMARY KEY,
  room_code VARCHAR(50) NOT NULL DEFAULT 'TC2-301',
  people_count INTEGER NOT NULL DEFAULT 0 CHECK (people_count >= 0 AND people_count <= 999),
  temp_c NUMERIC(5, 2) NOT NULL DEFAULT 25.00,
  humidity_rh NUMERIC(5, 2) NOT NULL DEFAULT 55.00,
  co2_ppm INTEGER NOT NULL DEFAULT 420 CHECK (co2_ppm >= 0),
  vent_on BOOLEAN NOT NULL DEFAULT FALSE,
  updated_at TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

INSERT INTO room_simulation (room_code, people_count, temp_c, humidity_rh, co2_ppm, vent_on)
SELECT 'TC2-301', 0, 25.00, 55.00, 420, FALSE
WHERE NOT EXISTS (SELECT 1 FROM room_simulation);
