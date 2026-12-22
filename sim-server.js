// sim-server.js
require('dotenv').config();
const express = require('express');
const { Pool } = require('pg');
const createSimulationRouter = require('./simulation');

const app = express();
app.use(express.json());

const pgPool = new Pool({
  connectionString: process.env.PG_DATABASE_URL || process.env.DATABASE_URL,
  ssl: { rejectUnauthorized: false },
});

const bypassAdmin = (req, res, next) => next();
const simAuthMiddleware =
  process.env.SIM_AUTH_MODE === 'on' && typeof global.requireAdmin === 'function'
    ? global.requireAdmin
    : bypassAdmin;

app.use(createSimulationRouter(pgPool, simAuthMiddleware));

const PORT = process.env.SIM_PORT || 3001;
app.listen(PORT, () => {
  console.log(`Simulation server running on http://localhost:${PORT}`);
});
