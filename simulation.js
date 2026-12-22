// simulation.js
const express = require('express');

module.exports = function createSimulationRouter(pool, adminMiddleware) {
  const router = express.Router();
  let isTicking = false;

  const guardAdmin =
    typeof adminMiddleware === 'function'
      ? adminMiddleware
      : (req, res, next) => next();

  async function applyDeviceControl(payload = {}, source = 'group2') {
    const client = await pool.connect();
    try {
      await client.query('BEGIN');

      if (typeof payload.ac_all === 'boolean') {
        await client.query('UPDATE ac_units SET is_on = $1', [payload.ac_all]);
      }

      if (Array.isArray(payload.ac_units)) {
        for (const unit of payload.ac_units) {
          if (unit.id == null) continue;
          if (typeof unit.is_on === 'boolean' && typeof unit.temp_c === 'number') {
            await client.query(
              'UPDATE ac_units SET is_on = $1, temp_c = $2 WHERE id = $3',
              [unit.is_on, unit.temp_c, unit.id]
            );
          } else if (typeof unit.is_on === 'boolean') {
            await client.query('UPDATE ac_units SET is_on = $1 WHERE id = $2', [unit.is_on, unit.id]);
          } else if (typeof unit.temp_c === 'number') {
            await client.query('UPDATE ac_units SET temp_c = $1 WHERE id = $2', [unit.temp_c, unit.id]);
          }
        }
      }

      if (typeof payload.lights_all === 'boolean') {
        await client.query('UPDATE light_units SET is_on = $1', [payload.lights_all]);
      }

      if (Array.isArray(payload.light_units)) {
        for (const unit of payload.light_units) {
          if (unit.id == null || typeof unit.is_on !== 'boolean') continue;
          await client.query('UPDATE light_units SET is_on = $1 WHERE id = $2', [unit.is_on, unit.id]);
        }
      }

      if (typeof payload.vent_on === 'boolean') {
        await client.query(
          `UPDATE room_sensors
           SET vent_on = $1, control_source = $2, updated_at = NOW()
           WHERE id = 1`,
          [payload.vent_on, source]
        );
      } else {
        await client.query(
          `UPDATE room_sensors
           SET control_source = $1, updated_at = NOW()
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
  }

  function buildExternalPayload(row) {
    return {
      room: 'TC2-301',
      mode: row.sim_running ? 'simulation' : 'live',
      sim_running: row.sim_running,
      sim_minutes: row.sim_minutes,
      people_count: row.people_count,
      temp_c: Number(row.temp_c),
      humidity_rh: Number(row.humidity_rh),
      co2_ppm: Number(row.co2_ppm),
      vent_on: row.vent_on,
      updated_at: row.updated_at,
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
        });
        statuses.push(`g2:${res.status}`);

        if (res.ok) {
          const data = await res.json().catch(() => null);
          if (
            data &&
            (typeof data.ac_all === 'boolean' ||
              Array.isArray(data.ac_units) ||
              typeof data.lights_all === 'boolean' ||
              Array.isArray(data.light_units) ||
              typeof data.vent_on === 'boolean')
          ) {
            await applyDeviceControl(data, 'group2');
            statuses.push('g2:cmd_applied');
          }
        }
      } catch {
        statuses.push('g2:err');
      }
    }

    if (statuses.length > 0) {
      await pool.query('UPDATE room_sensors SET external_sync_status = $1 WHERE id = 1', [
        statuses.join(', '),
      ]);
    }
  }

  router.get('/api/sensors', async (req, res) => {
    try {
      const { rows } = await pool.query(
        `SELECT people_count, temp_c, humidity_rh, co2_ppm, vent_on,
                sim_running, sim_minutes, control_source, external_sync_status, updated_at
         FROM room_sensors WHERE id = 1`
      );
      if (!rows.length) return res.status(404).json({ error: 'room_sensors not found' });
      res.json({ ...rows[0], temp_c: Number(rows[0].temp_c) });
    } catch (err) {
      res.status(500).json({ error: err.message });
    }
  });

  router.post('/api/simulate', guardAdmin, async (req, res) => {
    try {
      const { people, sim_running, reset } = req.body || {};

      if (reset === true) {
        const { rows } = await pool.query(
          `UPDATE room_sensors
           SET people_count = 0, temp_c = 24.5, humidity_rh = 50, co2_ppm = 420,
               sim_running = FALSE, sim_minutes = 0, control_source = 'manual',
               external_sync_status = 'reset', updated_at = NOW()
           WHERE id = 1
           RETURNING *`
        );
        return res.json({ ...rows[0], temp_c: Number(rows[0].temp_c) });
      }

      const updates = [];
      const values = [];
      let idx = 1;

      if (people !== undefined) {
        const clamped = Math.max(0, Math.min(999, Math.round(Number(people) || 0)));
        updates.push(`people_count = $${idx++}`);
        values.push(clamped);
      }

      if (typeof sim_running === 'boolean') {
        updates.push(`sim_running = $${idx++}`);
        values.push(sim_running);
      }

      if (!updates.length) {
        return res.status(400).json({ error: 'No valid fields to update' });
      }

      updates.push('updated_at = NOW()');
      const { rows } = await pool.query(
        `UPDATE room_sensors SET ${updates.join(', ')} WHERE id = 1 RETURNING *`,
        values
      );
      res.json({ ...rows[0], temp_c: Number(rows[0].temp_c) });
    } catch (err) {
      res.status(500).json({ error: err.message });
    }
  });

  router.post('/api/ventilation', async (req, res) => {
    try {
      const { is_on } = req.body || {};
      if (typeof is_on !== 'boolean') {
        return res.status(400).json({ error: 'is_on must be boolean' });
      }
      const { rows } = await pool.query(
        `UPDATE room_sensors
         SET vent_on = $1, control_source = 'manual', updated_at = NOW()
         WHERE id = 1
         RETURNING *`,
        [is_on]
      );
      res.json({ ...rows[0], temp_c: Number(rows[0].temp_c) });
    } catch (err) {
      res.status(500).json({ error: err.message });
    }
  });

  router.get('/api/external/simulation', async (req, res) => {
    try {
      const { rows } = await pool.query('SELECT * FROM room_sensors WHERE id = 1');
      if (!rows.length) return res.status(404).json({ error: 'room_sensors not found' });
      res.json(buildExternalPayload(rows[0]));
    } catch (err) {
      res.status(500).json({ error: err.message });
    }
  });

  router.post('/api/external/device-control', async (req, res) => {
    try {
      const source = req.body?.source === 'group2' ? 'group2' : 'manual';
      await applyDeviceControl(req.body || {}, source);
      await pool.query('UPDATE room_sensors SET external_sync_status = $1 WHERE id = 1', [
        `inbound:${source}:ok`,
      ]);
      res.json({ ok: true, control_source: source });
    } catch (err) {
      res.status(500).json({ error: err.message });
    }
  });

  setInterval(async () => {
    if (isTicking) return;
    isTicking = true;
    try {
      const { rows } = await pool.query('SELECT * FROM room_sensors WHERE id = 1');
      if (!rows.length) return;
      const room = rows[0];

      if (!room.sim_running) {
        if (process.env.GROUP1_DATA_URL) {
          const r1 = await fetch(process.env.GROUP1_DATA_URL).catch(() => null);
          if (r1 && r1.ok) {
            const d1 = await r1.json().catch(() => null);
            if (d1 && typeof d1.people_count === 'number') {
              await pool.query(
                'UPDATE room_sensors SET people_count = $1, updated_at = NOW() WHERE id = 1',
                [Math.max(0, Math.min(999, Math.round(d1.people_count)))]
              );
            }
          }
        }
        if (process.env.GROUP2_DATA_URL) {
          const r2 = await fetch(process.env.GROUP2_DATA_URL).catch(() => null);
          if (r2 && r2.ok) {
            const d2 = await r2.json().catch(() => null);
            if (d2) {
              if (
                typeof d2.temp_c === 'number' ||
                typeof d2.humidity_rh === 'number' ||
                typeof d2.co2_ppm === 'number'
              ) {
                await pool.query(
                  `UPDATE room_sensors
                   SET temp_c = COALESCE($1, temp_c),
                       humidity_rh = COALESCE($2, humidity_rh),
                       co2_ppm = COALESCE($3, co2_ppm),
                       updated_at = NOW()
                   WHERE id = 1`,
                  [
                    typeof d2.temp_c === 'number' ? Number(d2.temp_c.toFixed(1)) : null,
                    typeof d2.humidity_rh === 'number' ? Math.round(d2.humidity_rh) : null,
                    typeof d2.co2_ppm === 'number' ? Math.round(d2.co2_ppm) : null,
                  ]
                );
              }
              await applyDeviceControl(d2, 'group2');
            }
          }
        }
        return;
      }

      if (process.env.GROUP2_DATA_URL) {
        const r2 = await fetch(process.env.GROUP2_DATA_URL).catch(() => null);
        if (r2 && r2.ok) {
          const d2 = await r2.json().catch(() => null);
          if (d2) {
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

      const acRes = await pool.query('SELECT COUNT(*)::int AS active_ac FROM ac_units WHERE is_on = TRUE');
      const activeAc = Math.min(4, Math.max(0, acRes.rows[0]?.active_ac || 0));

      const freshRes = await pool.query('SELECT * FROM room_sensors WHERE id = 1');
      const cur = freshRes.rows[0];
      const people_count = Number(cur.people_count);
      const vent_on = Boolean(cur.vent_on);
      let temp_c = Number(cur.temp_c);
      let humidity_rh = Number(cur.humidity_rh);
      let co2_ppm = Number(cur.co2_ppm);

      const kVent = vent_on ? 0.075 : 0.0133;
      co2_ppm = Math.min(30000, Math.max(420, co2_ppm + 0.398 * people_count - kVent * (co2_ppm - 420)));

      const acRatio = Math.max(0, Math.min(1, (temp_c - 24.0) / 3.0));
      const qNet = 75 * people_count + 180 * (33 - temp_c) - activeAc * 9000 * acRatio;
      temp_c = Math.min(45, Math.max(18, temp_c + qNet / 40000));

      humidity_rh = Math.min(
        98,
        Math.max(30, humidity_rh + 0.0051 * people_count - activeAc * 0.03 - kVent * (humidity_rh - 65))
      );

      const nextMinutes = Number(cur.sim_minutes) + 1;

      const updated = await pool.query(
        `UPDATE room_sensors
         SET temp_c = $1, humidity_rh = $2, co2_ppm = $3,
             sim_minutes = $4, updated_at = NOW()
         WHERE id = 1
         RETURNING *`,
        [Number(temp_c.toFixed(1)), Math.round(humidity_rh), Math.round(co2_ppm), nextMinutes]
      );

      await pushToExternalGroups(updated.rows[0]);
    } catch (err) {
      console.error('[Simulation Tick Error]:', err.message);
    } finally {
      isTicking = false;
    }
  }, 1000);

  return router;
};
