// TC2-301 room simulation router & cross-group external sync loop
const express = require('express');

const EXTERNAL_FETCH_TIMEOUT_MS = 2500;

function formatSensorRow(row) {
  return {
    people_count: Number(row.people_count),
    temp_c: Number(row.temp_c),
    humidity_rh: Number(row.humidity_rh),
    co2_ppm: Number(row.co2_ppm),
    vent_on: Boolean(row.vent_on),
    sim_running: Boolean(row.sim_running),
    sim_minutes: Number(row.sim_minutes),
    control_source: String(row.control_source || 'manual'),
    external_sync_status: String(row.external_sync_status || 'idle'),
    updated_at: row.updated_at,
  };
}

function buildExternalPayload(row) {
  return {
    room: row.room_code || 'TC2-301',
    mode: row.sim_running ? 'simulation' : 'live',
    sim_running: Boolean(row.sim_running),
    sim_minutes: Number(row.sim_minutes),
    people_count: Number(row.people_count),
    temp_c: Number(row.temp_c),
    humidity_rh: Number(row.humidity_rh),
    co2_ppm: Number(row.co2_ppm),
    vent_on: Boolean(row.vent_on),
    updated_at: row.updated_at,
  };
}

function hasDeviceControlFields(data) {
  return (
    data &&
    (typeof data.ac_all === 'boolean' ||
      Array.isArray(data.ac_units) ||
      typeof data.lights_all === 'boolean' ||
      Array.isArray(data.light_units) ||
      typeof data.vent_on === 'boolean')
  );
}

module.exports = function createSimulationRouter({
  getPool,
  getDbMode,
  isReady,
  getMemoryAcUnits,
  setMemoryAcUnits,
  getMemoryLightUnits,
  setMemoryLightUnits,
  adminMiddleware,
}) {
  const router = express.Router();
  let isTicking = false;

  let memoryRoomSensors = {
    id: 1,
    room_code: 'TC2-301',
    people_count: 0,
    temp_c: 24.5,
    humidity_rh: 50,
    co2_ppm: 420,
    vent_on: false,
    sim_running: false,
    sim_minutes: 0,
    control_source: 'manual',
    external_sync_status: 'idle',
    updated_at: new Date().toISOString(),
  };

  const guardAdmin =
    typeof adminMiddleware === 'function'
      ? adminMiddleware
      : (req, res, next) => next();

  async function getSensorRow() {
    if (getDbMode() === 'postgresql') {
      const pool = getPool();
      const { rows } = await pool.query(
        `SELECT id, room_code, people_count, temp_c, humidity_rh, co2_ppm, vent_on,
                sim_running, sim_minutes, control_source, external_sync_status, updated_at
         FROM room_sensors WHERE id = 1`
      );
      return rows[0] || null;
    }
    return { ...memoryRoomSensors };
  }

  async function setSyncStatus(status) {
    if (getDbMode() === 'postgresql') {
      await getPool().query(
        'UPDATE room_sensors SET external_sync_status = $1, updated_at = CURRENT_TIMESTAMP WHERE id = 1',
        [status]
      );
    } else {
      memoryRoomSensors = {
        ...memoryRoomSensors,
        external_sync_status: status,
        updated_at: new Date().toISOString(),
      };
    }
  }

  async function applyDeviceControl(payload = {}, source = 'group2') {
    if (getDbMode() === 'postgresql') {
      const client = await getPool().connect();
      try {
        await client.query('BEGIN');

        if (typeof payload.ac_all === 'boolean') {
          await client.query(
            'UPDATE ac_units SET is_on = $1, updated_at = CURRENT_TIMESTAMP',
            [payload.ac_all]
          );
        }

        if (Array.isArray(payload.ac_units)) {
          for (const unit of payload.ac_units) {
            if (unit.id == null) continue;
            if (typeof unit.is_on === 'boolean' && typeof unit.temp_c === 'number') {
              await client.query(
                'UPDATE ac_units SET is_on = $1, temp_c = $2, updated_at = CURRENT_TIMESTAMP WHERE id = $3',
                [unit.is_on, unit.temp_c, unit.id]
              );
            } else if (typeof unit.is_on === 'boolean') {
              await client.query(
                'UPDATE ac_units SET is_on = $1, updated_at = CURRENT_TIMESTAMP WHERE id = $2',
                [unit.is_on, unit.id]
              );
            } else if (typeof unit.temp_c === 'number') {
              await client.query(
                'UPDATE ac_units SET temp_c = $1, updated_at = CURRENT_TIMESTAMP WHERE id = $2',
                [unit.temp_c, unit.id]
              );
            }
          }
        }

        if (typeof payload.lights_all === 'boolean') {
          await client.query(
            'UPDATE light_units SET is_on = $1, updated_at = CURRENT_TIMESTAMP',
            [payload.lights_all]
          );
        }

        if (Array.isArray(payload.light_units)) {
          for (const unit of payload.light_units) {
            if (unit.id == null || typeof unit.is_on !== 'boolean') continue;
            await client.query(
              'UPDATE light_units SET is_on = $1, updated_at = CURRENT_TIMESTAMP WHERE id = $2',
              [unit.is_on, unit.id]
            );
          }
        }

        if (typeof payload.vent_on === 'boolean') {
          await client.query(
            `UPDATE room_sensors
             SET vent_on = $1, control_source = $2, updated_at = CURRENT_TIMESTAMP
             WHERE id = 1`,
            [payload.vent_on, source]
          );
        } else {
          await client.query(
            `UPDATE room_sensors
             SET control_source = $1, updated_at = CURRENT_TIMESTAMP
             WHERE id = 1`,
            [source]
          );
        }

        await client.query('COMMIT');
      } catch (err) {
        await client.query('ROLLBACK');
        throw err;
      } finally {
        client.release();
      }
      return;
    }

    // In-memory fallback
    const now = new Date().toISOString();
    let acUnits = getMemoryAcUnits();
    if (typeof payload.ac_all === 'boolean') {
      acUnits = acUnits.map((u) => ({ ...u, is_on: payload.ac_all, updated_at: now }));
    }
    if (Array.isArray(payload.ac_units)) {
      acUnits = acUnits.map((u) => {
        const patch = payload.ac_units.find((p) => p && Number(p.id) === u.id);
        if (!patch) return u;
        return {
          ...u,
          is_on: typeof patch.is_on === 'boolean' ? patch.is_on : u.is_on,
          temp_c: typeof patch.temp_c === 'number' ? patch.temp_c : u.temp_c,
          updated_at: now,
        };
      });
    }
    setMemoryAcUnits(acUnits);

    let lightUnits = getMemoryLightUnits();
    if (typeof payload.lights_all === 'boolean') {
      lightUnits = lightUnits.map((u) => ({ ...u, is_on: payload.lights_all, updated_at: now }));
    }
    if (Array.isArray(payload.light_units)) {
      lightUnits = lightUnits.map((u) => {
        const patch = payload.light_units.find((p) => p && Number(p.id) === u.id);
        if (!patch || typeof patch.is_on !== 'boolean') return u;
        return { ...u, is_on: patch.is_on, updated_at: now };
      });
    }
    setMemoryLightUnits(lightUnits);

    memoryRoomSensors = {
      ...memoryRoomSensors,
      vent_on: typeof payload.vent_on === 'boolean' ? payload.vent_on : memoryRoomSensors.vent_on,
      control_source: source,
      updated_at: now,
    };
  }

  async function pushToExternalGroups(row) {
    const payload = buildExternalPayload(row);
    const statuses = [];

    if (process.env.GROUP1_WEBHOOK_URL) {
      try {
        const res = await fetch(process.env.GROUP1_WEBHOOK_URL, {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify(payload),
          signal: AbortSignal.timeout(EXTERNAL_FETCH_TIMEOUT_MS),
        });
        statuses.push(`g1:${res.status}`);
      } catch {
        statuses.push('g1:err');
      }
    }

    if (process.env.GROUP2_CONTROL_URL) {
      try {
        const res = await fetch(process.env.GROUP2_CONTROL_URL, {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify(payload),
          signal: AbortSignal.timeout(EXTERNAL_FETCH_TIMEOUT_MS),
        });
        statuses.push(`g2:${res.status}`);

        if (res.ok) {
          const data = await res.json().catch(() => null);
          if (hasDeviceControlFields(data)) {
            await applyDeviceControl(data, 'group2');
            statuses.push('g2:cmd_applied');
          }
        }
      } catch {
        statuses.push('g2:err');
      }
    }

    if (statuses.length > 0) {
      await setSyncStatus(statuses.join(', '));
    }
  }

  router.get('/api/sensors', async (req, res) => {
    if (!isReady()) return res.status(503).json({ error: 'Database not ready' });
    try {
      const row = await getSensorRow();
      if (!row) return res.status(404).json({ error: 'room_sensors not found' });
      res.json(formatSensorRow(row));
    } catch (err) {
      console.error('GET /api/sensors error:', err);
      res.status(500).json({ error: err.message });
    }
  });

  router.post('/api/simulate', guardAdmin, async (req, res) => {
    if (!isReady()) return res.status(503).json({ error: 'Database not ready' });
    try {
      const { people, sim_running, reset } = req.body || {};

      if (reset === true) {
        if (getDbMode() === 'postgresql') {
          const { rows } = await getPool().query(
            `UPDATE room_sensors
             SET people_count = 0, temp_c = 24.5, humidity_rh = 50, co2_ppm = 420,
                 sim_running = FALSE, sim_minutes = 0, control_source = 'manual',
                 external_sync_status = 'reset', updated_at = CURRENT_TIMESTAMP
             WHERE id = 1
             RETURNING *`
          );
          return res.json(formatSensorRow(rows[0]));
        }
        memoryRoomSensors = {
          ...memoryRoomSensors,
          people_count: 0,
          temp_c: 24.5,
          humidity_rh: 50,
          co2_ppm: 420,
          sim_running: false,
          sim_minutes: 0,
          control_source: 'manual',
          external_sync_status: 'reset',
          updated_at: new Date().toISOString(),
        };
        return res.json(formatSensorRow(memoryRoomSensors));
      }

      if (people === undefined && typeof sim_running !== 'boolean') {
        return res.status(400).json({ error: 'No valid fields to update' });
      }

      const clampedPeople =
        people !== undefined
          ? Math.max(0, Math.min(999, Math.round(Number(people) || 0)))
          : undefined;

      if (getDbMode() === 'postgresql') {
        const updates = [];
        const values = [];
        let idx = 1;

        if (clampedPeople !== undefined) {
          updates.push(`people_count = $${idx++}`);
          values.push(clampedPeople);
        }
        if (typeof sim_running === 'boolean') {
          updates.push(`sim_running = $${idx++}`);
          values.push(sim_running);
        }
        updates.push('updated_at = CURRENT_TIMESTAMP');

        const { rows } = await getPool().query(
          `UPDATE room_sensors SET ${updates.join(', ')} WHERE id = 1 RETURNING *`,
          values
        );
        return res.json(formatSensorRow(rows[0]));
      }

      memoryRoomSensors = {
        ...memoryRoomSensors,
        people_count: clampedPeople !== undefined ? clampedPeople : memoryRoomSensors.people_count,
        sim_running: typeof sim_running === 'boolean' ? sim_running : memoryRoomSensors.sim_running,
        updated_at: new Date().toISOString(),
      };
      return res.json(formatSensorRow(memoryRoomSensors));
    } catch (err) {
      console.error('POST /api/simulate error:', err);
      res.status(500).json({ error: err.message });
    }
  });

  router.post('/api/ventilation', async (req, res) => {
    if (!isReady()) return res.status(503).json({ error: 'Database not ready' });
    try {
      const { is_on } = req.body || {};
      if (typeof is_on !== 'boolean') {
        return res.status(400).json({ error: 'is_on must be boolean' });
      }

      if (getDbMode() === 'postgresql') {
        const { rows } = await getPool().query(
          `UPDATE room_sensors
           SET vent_on = $1, control_source = 'manual', updated_at = CURRENT_TIMESTAMP
           WHERE id = 1
           RETURNING *`,
          [is_on]
        );
        return res.json(formatSensorRow(rows[0]));
      }

      memoryRoomSensors = {
        ...memoryRoomSensors,
        vent_on: is_on,
        control_source: 'manual',
        updated_at: new Date().toISOString(),
      };
      return res.json(formatSensorRow(memoryRoomSensors));
    } catch (err) {
      console.error('POST /api/ventilation error:', err);
      res.status(500).json({ error: err.message });
    }
  });

  router.get('/api/external/simulation', async (req, res) => {
    if (!isReady()) return res.status(503).json({ error: 'Database not ready' });
    try {
      const row = await getSensorRow();
      if (!row) return res.status(404).json({ error: 'room_sensors not found' });
      res.json(buildExternalPayload(row));
    } catch (err) {
      console.error('GET /api/external/simulation error:', err);
      res.status(500).json({ error: err.message });
    }
  });

  router.post('/api/external/device-control', async (req, res) => {
    if (!isReady()) return res.status(503).json({ error: 'Database not ready' });
    try {
      const source = req.body?.source === 'group2' ? 'group2' : 'manual';
      await applyDeviceControl(req.body || {}, source);
      await setSyncStatus(`inbound:${source}:ok`);
      res.json({ ok: true, control_source: source });
    } catch (err) {
      console.error('POST /api/external/device-control error:', err);
      res.status(500).json({ error: err.message });
    }
  });

  // 1 real second = 1 simulated minute
  setInterval(async () => {
    if (isTicking || !isReady()) return;
    isTicking = true;
    try {
      const room = await getSensorRow();
      if (!room) return;

      if (!room.sim_running) {
        if (process.env.GROUP1_DATA_URL) {
          const r1 = await fetch(process.env.GROUP1_DATA_URL, {
            signal: AbortSignal.timeout(EXTERNAL_FETCH_TIMEOUT_MS),
          }).catch(() => null);
          if (r1 && r1.ok) {
            const d1 = await r1.json().catch(() => null);
            if (d1 && typeof d1.people_count === 'number') {
              const clamped = Math.max(0, Math.min(999, Math.round(d1.people_count)));
              if (getDbMode() === 'postgresql') {
                await getPool().query(
                  'UPDATE room_sensors SET people_count = $1, updated_at = CURRENT_TIMESTAMP WHERE id = 1',
                  [clamped]
                );
              } else {
                memoryRoomSensors = {
                  ...memoryRoomSensors,
                  people_count: clamped,
                  updated_at: new Date().toISOString(),
                };
              }
            }
          }
        }

        if (process.env.GROUP2_DATA_URL) {
          const r2 = await fetch(process.env.GROUP2_DATA_URL, {
            signal: AbortSignal.timeout(EXTERNAL_FETCH_TIMEOUT_MS),
          }).catch(() => null);
          if (r2 && r2.ok) {
            const d2 = await r2.json().catch(() => null);
            if (d2) {
              if (
                typeof d2.temp_c === 'number' ||
                typeof d2.humidity_rh === 'number' ||
                typeof d2.co2_ppm === 'number'
              ) {
                const nextTemp = typeof d2.temp_c === 'number' ? Number(d2.temp_c.toFixed(1)) : null;
                const nextHum = typeof d2.humidity_rh === 'number' ? Math.round(d2.humidity_rh) : null;
                const nextCo2 = typeof d2.co2_ppm === 'number' ? Math.round(d2.co2_ppm) : null;

                if (getDbMode() === 'postgresql') {
                  await getPool().query(
                    `UPDATE room_sensors
                     SET temp_c = COALESCE($1, temp_c),
                         humidity_rh = COALESCE($2, humidity_rh),
                         co2_ppm = COALESCE($3, co2_ppm),
                         updated_at = CURRENT_TIMESTAMP
                     WHERE id = 1`,
                    [nextTemp, nextHum, nextCo2]
                  );
                } else {
                  memoryRoomSensors = {
                    ...memoryRoomSensors,
                    temp_c: nextTemp !== null ? nextTemp : memoryRoomSensors.temp_c,
                    humidity_rh: nextHum !== null ? nextHum : memoryRoomSensors.humidity_rh,
                    co2_ppm: nextCo2 !== null ? nextCo2 : memoryRoomSensors.co2_ppm,
                    updated_at: new Date().toISOString(),
                  };
                }
              }
              await applyDeviceControl(d2, 'group2');
            }
          }
        }
        return;
      }

      // When sim_running === true: accept ONLY device-control states from Group 2
      if (process.env.GROUP2_DATA_URL) {
        const r2 = await fetch(process.env.GROUP2_DATA_URL, {
          signal: AbortSignal.timeout(EXTERNAL_FETCH_TIMEOUT_MS),
        }).catch(() => null);
        if (r2 && r2.ok) {
          const d2 = await r2.json().catch(() => null);
          if (d2 && hasDeviceControlFields(d2)) {
            await applyDeviceControl(
              {
                ac_all: d2.ac_all,
                ac_units: d2.ac_units,
                lights_all: d2.lights_all,
                light_units: d2.light_units,
                vent_on: d2.vent_on,
              },
              'group2'
            );
          }
        }
      }

      let activeAc = 0;
      if (getDbMode() === 'postgresql') {
        const acRes = await getPool().query(
          'SELECT COUNT(*)::int AS active_ac FROM ac_units WHERE is_on = TRUE'
        );
        activeAc = Math.min(4, Math.max(0, acRes.rows[0]?.active_ac || 0));
      } else {
        activeAc = Math.min(
          4,
          Math.max(0, getMemoryAcUnits().filter((u) => Boolean(u.is_on)).length)
        );
      }

      const cur = await getSensorRow();
      if (!cur) return;

      const people_count = Number(cur.people_count);
      const vent_on = Boolean(cur.vent_on);
      let temp_c = Number(cur.temp_c);
      let humidity_rh = Number(cur.humidity_rh);
      let co2_ppm = Number(cur.co2_ppm);

      const kVent = vent_on ? 0.075 : 0.0133;
      co2_ppm = Math.min(
        30000,
        Math.max(420, co2_ppm + 0.398 * people_count - kVent * (co2_ppm - 420))
      );

      const acRatio = Math.max(0, Math.min(1, (temp_c - 24.0) / 3.0));
      const qNet = 75 * people_count + 180 * (33 - temp_c) - activeAc * 9000 * acRatio;
      temp_c = Math.min(45, Math.max(18, temp_c + qNet / 40000));

      humidity_rh = Math.min(
        98,
        Math.max(
          30,
          humidity_rh +
            0.0051 * people_count -
            activeAc * 0.03 * (humidity_rh - 48) -
            kVent * (humidity_rh - 65)
        )
      );

      const nextTemp = Number(temp_c.toFixed(1));
      const nextHum = Math.round(humidity_rh);
      const nextCo2 = Math.round(co2_ppm);
      const nextMinutes = Number(cur.sim_minutes) + 1;

      let updatedRow;
      if (getDbMode() === 'postgresql') {
        const updated = await getPool().query(
          `UPDATE room_sensors
           SET temp_c = $1, humidity_rh = $2, co2_ppm = $3,
               sim_minutes = $4, updated_at = CURRENT_TIMESTAMP
           WHERE id = 1
           RETURNING *`,
          [nextTemp, nextHum, nextCo2, nextMinutes]
        );
        updatedRow = updated.rows[0];
      } else {
        memoryRoomSensors = {
          ...memoryRoomSensors,
          temp_c: nextTemp,
          humidity_rh: nextHum,
          co2_ppm: nextCo2,
          sim_minutes: nextMinutes,
          updated_at: new Date().toISOString(),
        };
        updatedRow = { ...memoryRoomSensors };
      }

      await pushToExternalGroups(updatedRow);
    } catch (err) {
      console.error('[Simulation Tick Error]:', err.message);
    } finally {
      isTicking = false;
    }
  }, 1000);

  return router;
};
