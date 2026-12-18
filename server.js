require('dotenv').config();
const express = require('express');
const http = require('http');
const { Server } = require('socket.io');
const cors = require('cors');
const path = require('path');
const db = require('./db');

const app = express();
app.use(cors());
app.use(express.json());

const server = http.createServer(app);
const io = new Server(server, {
  cors: {
    origin: '*',
    methods: ['GET', 'POST', 'PUT', 'PATCH', 'DELETE']
  }
});

// =========================================================================
// Constants & Helpers
// =========================================================================
const VALID_DIRECTIONS = new Set(['TX', 'RX', 'SYS']);
const VALID_EVENT_TYPES = new Set(['CMD', 'SCAN', 'LOG', 'ERR']);
const VALID_SEVERITIES = new Set(['INFO', 'WARNING', 'CRITICAL']);
const VALID_MACHINE_STATES = new Set(['RUNNING', 'IDLE', 'E-STOP', 'DISCONNECTED']);

const GATE_INFO = {
  1: { name: 'Gate 1', region: 'North', region_th: 'ภาคเหนือ' },
  2: { name: 'Gate 2', region: 'Central', region_th: 'ภาคกลาง' },
  3: { name: 'Gate 3', region: 'Northeast', region_th: 'ภาคอีสาน' },
  4: { name: 'Gate 4', region: 'South', region_th: 'ภาคใต้' },
  5: { name: 'Reject Gate', region: 'Reject', region_th: 'คัดแยกไม่สำเร็จ (Reject)' }
};

function getGateName(gate) {
  return GATE_INFO[gate]?.name || `Gate ${gate}`;
}

function escapeCsvCell(value) {
  if (value === null || value === undefined) return '';
  const str = String(value);
  if (/[",\r\n]/.test(str)) {
    return `"${str.replace(/"/g, '""')}"`;
  }
  return str;
}

function formatDateTime(dt) {
  if (!dt) return '';
  const d = dt instanceof Date ? dt : new Date(dt);
  if (Number.isNaN(d.getTime())) return String(dt);
  const pad = (n) => String(n).padStart(2, '0');
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())} ${pad(d.getHours())}:${pad(d.getMinutes())}:${pad(d.getSeconds())}`;
}

async function ensureMachineStatusRow() {
  await db.query(
    `INSERT IGNORE INTO machine_status (id, state, com_port, baud_rate, remote_control_enabled)
     VALUES (1, 'DISCONNECTED', 'COM3', 115200, 0)`
  );
}

async function getMachineStatus() {
  await ensureMachineStatusRow();
  const [rows] = await db.query(
    `SELECT id, state, com_port, baud_rate, remote_control_enabled, last_command, last_sync_at
     FROM machine_status
     WHERE id = 1`
  );
  const row = rows[0];
  return {
    ...row,
    remote_control_enabled: Boolean(row.remote_control_enabled)
  };
}

async function insertMachineLog({
  direction = 'SYS',
  event_type = 'LOG',
  severity = 'INFO',
  payload = '',
  message = null
}) {
  const safeDirection = VALID_DIRECTIONS.has(direction) ? direction : 'SYS';
  const safeEventType = VALID_EVENT_TYPES.has(event_type) ? event_type : 'LOG';
  const safeSeverity = VALID_SEVERITIES.has(severity) ? severity : 'INFO';
  const safePayload = String(payload ?? '');

  const [result] = await db.query(
    `INSERT INTO machine_logs (direction, event_type, severity, payload, message)
     VALUES (?, ?, ?, ?, ?)`,
    [safeDirection, safeEventType, safeSeverity, safePayload, message]
  );

  const [rows] = await db.query(
    `SELECT id, direction, event_type, severity, payload, message, is_acked, acked_at, created_at
     FROM machine_logs
     WHERE id = ?`,
    [result.insertId]
  );

  const log = {
    ...rows[0],
    is_acked: Boolean(rows[0].is_acked)
  };

  io.emit('serial:log', log);

  if (log.severity === 'WARNING' || log.severity === 'CRITICAL' || log.event_type === 'ERR') {
    io.emit('alarm:new', log);
  }

  return log;
}

async function getKpiStats() {
  const [totals] = await db.query(
    `SELECT
       COUNT(*) AS total,
       COALESCE(SUM(CASE WHEN status = 'Sorted' THEN 1 ELSE 0 END), 0) AS sorted,
       COALESCE(SUM(CASE WHEN status = 'Rejected' THEN 1 ELSE 0 END), 0) AS rejected
     FROM sorting_logs`
  );

  const [throughputRows] = await db.query(
    `SELECT COUNT(*) AS count
     FROM sorting_logs
     WHERE created_at >= NOW() - INTERVAL 1 MINUTE`
  );

  const total = Number(totals[0].total || 0);
  const sorted = Number(totals[0].sorted || 0);
  const rejected = Number(totals[0].rejected || 0);
  const accuracy_rate = total > 0 ? Number(((sorted / total) * 100).toFixed(2)) : 0;
  const throughput_per_min = Number(throughputRows[0].count || 0);

  return {
    total,
    sorted,
    rejected,
    accuracy_rate,
    throughput_per_min
  };
}

async function getGateStats() {
  const [rows] = await db.query(
    `SELECT gate_assigned, COUNT(*) AS count
     FROM sorting_logs
     GROUP BY gate_assigned
     ORDER BY gate_assigned ASC`
  );

  const counts = { 1: 0, 2: 0, 3: 0, 4: 0, 5: 0 };
  for (const row of rows) {
    const gate = Number(row.gate_assigned);
    if (gate >= 1 && gate <= 5) {
      counts[gate] = Number(row.count || 0);
    }
  }

  const gate_stats = [1, 2, 3, 4, 5].map((gate) => ({
    gate_assigned: gate,
    label: GATE_INFO[gate].name,
    region: GATE_INFO[gate].region,
    region_th: GATE_INFO[gate].region_th,
    count: counts[gate]
  }));

  return { gate_counts: counts, gate_stats };
}

async function getLatestParcel() {
  const [rows] = await db.query(
    `SELECT
       l.id,
       l.parcel_id,
       l.barcode_data,
       l.gate_assigned,
       l.status,
       l.created_at,
       COALESCE(p.region, CASE WHEN l.gate_assigned = 5 THEN 'Reject' ELSE 'Unknown' END) AS region
     FROM sorting_logs l
     LEFT JOIN parcels p
       ON (l.parcel_id IS NOT NULL AND l.parcel_id = p.id)
       OR (l.parcel_id IS NULL AND l.barcode_data = p.barcode_data)
     ORDER BY l.created_at DESC, l.id DESC
     LIMIT 1`
  );

  if (rows.length === 0) return null;
  const row = rows[0];
  return {
    ...row,
    gate_assigned: Number(row.gate_assigned),
    gate_name: getGateName(Number(row.gate_assigned))
  };
}

async function getSerialLogs(limit = 60, filters = {}) {
  const where = [];
  const params = [];

  if (filters.direction && VALID_DIRECTIONS.has(filters.direction)) {
    where.push('direction = ?');
    params.push(filters.direction);
  }
  if (filters.event_type && VALID_EVENT_TYPES.has(filters.event_type)) {
    where.push('event_type = ?');
    params.push(filters.event_type);
  }
  if (filters.severity && VALID_SEVERITIES.has(filters.severity)) {
    where.push('severity = ?');
    params.push(filters.severity);
  }

  const whereSql = where.length > 0 ? `WHERE ${where.join(' AND ')}` : '';
  const safeLimit = Math.min(Math.max(parseInt(limit, 10) || 60, 1), 500);
  params.push(safeLimit);

  const [rows] = await db.query(
    `SELECT id, direction, event_type, severity, payload, message, is_acked, acked_at, created_at
     FROM machine_logs
     ${whereSql}
     ORDER BY id DESC
     LIMIT ?`,
    params
  );

  return rows.map((r) => ({ ...r, is_acked: Boolean(r.is_acked) }));
}

async function getAlarms({ onlyUnacked = false, severity = null, limit = 100 } = {}) {
  const where = [`(severity IN ('WARNING', 'CRITICAL') OR event_type = 'ERR')`];
  const params = [];

  if (onlyUnacked) {
    where.push('is_acked = 0');
  }
  if (severity && VALID_SEVERITIES.has(severity)) {
    where.push('severity = ?');
    params.push(severity);
  }

  const safeLimit = Math.min(Math.max(parseInt(limit, 10) || 100, 1), 500);
  const whereSql = `WHERE ${where.join(' AND ')}`;

  const [rows] = await db.query(
    `SELECT id, direction, event_type, severity, payload, message, is_acked, acked_at, created_at
     FROM machine_logs
     ${whereSql}
     ORDER BY is_acked ASC, id DESC
     LIMIT ?`,
    [...params, safeLimit]
  );

  const [unackedRows] = await db.query(
    `SELECT COUNT(*) AS count
     FROM machine_logs
     WHERE is_acked = 0 AND (severity IN ('WARNING', 'CRITICAL') OR event_type = 'ERR')`
  );

  return {
    unacked_count: Number(unackedRows[0].count || 0),
    alarms: rows.map((r) => ({ ...r, is_acked: Boolean(r.is_acked) }))
  };
}

function buildTraceabilityFilter(query = {}) {
  const where = [];
  const params = [];

  if (query.search && String(query.search).trim() !== '') {
    const like = `%${String(query.search).trim()}%`;
    where.push('(l.barcode_data LIKE ? OR COALESCE(p.region, \'\') LIKE ?)');
    params.push(like, like);
  }

  if (query.status && (query.status === 'Sorted' || query.status === 'Rejected')) {
    where.push('l.status = ?');
    params.push(query.status);
  }

  if (query.gate !== undefined && query.gate !== '' && query.gate !== 'All') {
    const gateNum = parseInt(query.gate, 10);
    if (gateNum >= 1 && gateNum <= 5) {
      where.push('l.gate_assigned = ?');
      params.push(gateNum);
    }
  }

  if (query.from && String(query.from).trim() !== '') {
    where.push('l.created_at >= ?');
    params.push(String(query.from).trim());
  }

  if (query.to && String(query.to).trim() !== '') {
    const toVal = String(query.to).trim();
    // If only YYYY-MM-DD is provided, include the whole day
    const normalizedTo = /^\d{4}-\d{2}-\d{2}$/.test(toVal) ? `${toVal} 23:59:59` : toVal;
    where.push('l.created_at <= ?');
    params.push(normalizedTo);
  }

  const whereSql = where.length > 0 ? `WHERE ${where.join(' AND ')}` : '';
  return { whereSql, params };
}

async function getTraceabilityLogs(query = {}) {
  const { whereSql, params } = buildTraceabilityFilter(query);
  const safeLimit = Math.min(Math.max(parseInt(query.limit, 10) || 100, 1), 1000);
  const safeOffset = Math.max(parseInt(query.offset, 10) || 0, 0);

  const [countRows] = await db.query(
    `SELECT COUNT(*) AS total
     FROM sorting_logs l
     LEFT JOIN parcels p
       ON (l.parcel_id IS NOT NULL AND l.parcel_id = p.id)
       OR (l.parcel_id IS NULL AND l.barcode_data = p.barcode_data)
     ${whereSql}`,
    params
  );

  const [rows] = await db.query(
    `SELECT
       l.id,
       l.parcel_id,
       l.barcode_data,
       l.gate_assigned,
       l.status,
       l.created_at,
       COALESCE(p.region, CASE WHEN l.gate_assigned = 5 THEN 'Reject' ELSE 'Unknown' END) AS region
     FROM sorting_logs l
     LEFT JOIN parcels p
       ON (l.parcel_id IS NOT NULL AND l.parcel_id = p.id)
       OR (l.parcel_id IS NULL AND l.barcode_data = p.barcode_data)
     ${whereSql}
     ORDER BY l.created_at DESC, l.id DESC
     LIMIT ? OFFSET ?`,
    [...params, safeLimit, safeOffset]
  );

  return {
    total: Number(countRows[0].total || 0),
    logs: rows.map((row) => ({
      ...row,
      gate_assigned: Number(row.gate_assigned),
      gate_name: getGateName(Number(row.gate_assigned))
    }))
  };
}

async function getDashboardSummary() {
  const [kpi, gates, latestParcel, machineStatus, serialLogs, alarmData, traceability] =
    await Promise.all([
      getKpiStats(),
      getGateStats(),
      getLatestParcel(),
      getMachineStatus(),
      getSerialLogs(60),
      getAlarms({ limit: 50 }),
      getTraceabilityLogs({ limit: 50 })
    ]);

  return {
    kpi,
    // Flat aliases for convenience & backward compatibility
    total: kpi.total,
    sorted: kpi.sorted,
    rejected: kpi.rejected,
    accuracy_rate: kpi.accuracy_rate,
    throughput_per_min: kpi.throughput_per_min,
    total_today: kpi.total,
    sorted_today: kpi.sorted,
    rejected_today: kpi.rejected,
    gate_counts: gates.gate_counts,
    gate_stats: gates.gate_stats,
    latest_parcel: latestParcel,
    machine_status: machineStatus,
    serial_logs: serialLogs,
    alarms: alarmData.alarms,
    unacked_alarm_count: alarmData.unacked_count,
    traceability_logs: traceability.logs,
    traceability_total: traceability.total
  };
}

async function executeMachineCommand({ command, payload, com_port, baud_rate, force = false }) {
  const rawCmd = String(command || '').trim();
  if (!rawCmd) {
    const err = new Error('Missing command');
    err.statusCode = 400;
    throw err;
  }

  const normalized = rawCmd.toUpperCase();
  const current = await getMachineStatus();

  // Safety gate: E-STOP, CONNECT, DISCONNECT are always permitted.
  // Operational commands require remote_control_enabled = 1 (unless force=true).
  const alwaysAllowed = new Set(['E-STOP', 'ESTOP', 'CONNECT', 'DISCONNECT']);
  if (!alwaysAllowed.has(normalized) && !current.remote_control_enabled && !force) {
    const err = new Error('Remote Control ถูกปิดอยู่ กรุณาเปิดสวิตช์ Remote Control ก่อนส่งคำสั่งควบคุม');
    err.statusCode = 403;
    throw err;
  }

  let nextState = current.state;
  let nextComPort = com_port !== undefined ? String(com_port).trim() || current.com_port : current.com_port;
  let nextBaudRate = baud_rate !== undefined ? parseInt(baud_rate, 10) || current.baud_rate : current.baud_rate;
  let lastCommand = normalized.slice(0, 64);
  let logSpec = {
    direction: 'TX',
    event_type: 'CMD',
    severity: 'INFO',
    payload: payload ? String(payload) : `CMD:${normalized}`,
    message: `Command dispatched: ${normalized}`
  };

  if (normalized === 'START') {
    if (current.state === 'E-STOP') {
      const err = new Error('เครื่องอยู่ในสถานะ E-STOP กรุณากด RESET ก่อนสั่ง START');
      err.statusCode = 409;
      throw err;
    }
    if (current.state === 'DISCONNECTED') {
      const err = new Error('ยังไม่ได้เชื่อมต่อเครื่องจักร (DISCONNECTED) กรุณาเชื่อมต่อก่อนสั่ง START');
      err.statusCode = 409;
      throw err;
    }
    nextState = 'RUNNING';
    logSpec = {
      direction: 'TX',
      event_type: 'CMD',
      severity: 'INFO',
      payload: payload || 'CMD:START',
      message: 'Conveyor sorting system started (RUNNING)'
    };
  } else if (normalized === 'STOP' || normalized === 'IDLE') {
    nextState = current.state === 'DISCONNECTED' ? 'DISCONNECTED' : 'IDLE';
    lastCommand = 'STOP';
    logSpec = {
      direction: 'TX',
      event_type: 'CMD',
      severity: 'INFO',
      payload: payload || 'CMD:STOP',
      message: 'Conveyor sorting system stopped (IDLE)'
    };
  } else if (normalized === 'E-STOP' || normalized === 'ESTOP') {
    nextState = 'E-STOP';
    lastCommand = 'E-STOP';
    logSpec = {
      direction: 'TX',
      event_type: 'ERR',
      severity: 'CRITICAL',
      payload: payload || 'CMD:ESTOP',
      message: 'EMERGENCY STOP triggered from control panel!'
    };
  } else if (normalized === 'RESET') {
    nextState = current.state === 'DISCONNECTED' ? 'DISCONNECTED' : 'IDLE';
    logSpec = {
      direction: 'TX',
      event_type: 'CMD',
      severity: 'INFO',
      payload: payload || 'CMD:RESET',
      message: 'Machine alarm/state reset to IDLE'
    };
  } else if (normalized === 'CONNECT') {
    nextState = current.state === 'DISCONNECTED' ? 'IDLE' : current.state;
    logSpec = {
      direction: 'SYS',
      event_type: 'LOG',
      severity: 'INFO',
      payload: `SERIAL:OPEN ${nextComPort || 'COM3'}@${nextBaudRate}`,
      message: `Connected to controller on ${nextComPort || 'COM3'} (${nextBaudRate} bps)`
    };
  } else if (normalized === 'DISCONNECT') {
    nextState = 'DISCONNECTED';
    logSpec = {
      direction: 'SYS',
      event_type: 'LOG',
      severity: 'WARNING',
      payload: `SERIAL:CLOSE ${nextComPort || 'COM3'}`,
      message: `Disconnected from controller on ${nextComPort || 'COM3'}`
    };
  } else if (/^TEST_GATE_[1-5]$/.test(normalized)) {
    const gateNum = Number(normalized.split('_').pop());
    logSpec = {
      direction: 'TX',
      event_type: 'CMD',
      severity: 'INFO',
      payload: payload || `GATE:TEST:${gateNum}`,
      message: `Manual actuator test triggered for ${getGateName(gateNum)}`
    };
  } else if (normalized === 'RAW') {
    const rawPayload = String(payload || '').trim();
    if (!rawPayload) {
      const err = new Error('Missing serial payload');
      err.statusCode = 400;
      throw err;
    }
    lastCommand = rawPayload.slice(0, 64);
    logSpec = {
      direction: 'TX',
      event_type: 'CMD',
      severity: 'INFO',
      payload: rawPayload,
      message: `Manual serial TX: ${rawPayload}`
    };
  }

  await db.query(
    `UPDATE machine_status
     SET state = ?, com_port = ?, baud_rate = ?, last_command = ?, last_sync_at = NOW()
     WHERE id = 1`,
    [nextState, nextComPort, nextBaudRate, lastCommand]
  );

  const updatedStatus = await getMachineStatus();
  const log = await insertMachineLog(logSpec);

  io.emit('machine:status', updatedStatus);
  io.emit('machine:command', {
    command: lastCommand,
    payload: log.payload,
    machine_status: updatedStatus,
    timestamp: new Date().toISOString()
  });

  const summary = await getDashboardSummary();
  io.emit('dashboard:update', summary);

  return { machine_status: updatedStatus, log };
}

// =========================================================================
// Routes
// =========================================================================

// Serve Dashboard HTML
app.get('/', (req, res) => {
  res.sendFile(path.join(__dirname, 'index.html'));
});

// 1. Full Dashboard Summary (REST)
app.get(['/api/dashboard', '/api/get-summary'], async (req, res) => {
  try {
    const summary = await getDashboardSummary();
    return res.status(200).json({ success: true, ...summary });
  } catch (error) {
    console.error('Error fetching dashboard summary:', error);
    return res.status(500).json({ success: false, message: 'Failed to fetch dashboard summary' });
  }
});

// 2. Check Parcel (ESP32 Barcode Scanner / Manual Scan Simulation)
app.post('/api/check-parcel', async (req, res) => {
  const rawBarcode = req.body?.barcode ?? req.body?.barcode_data;
  const barcode = typeof rawBarcode === 'string' ? rawBarcode.trim() : '';

  if (!barcode) {
    return res.status(400).json({ success: false, message: 'Missing barcode data' });
  }

  try {
    const [rows] = await db.query(
      'SELECT id, target_gate, region FROM parcels WHERE barcode_data = ? LIMIT 1',
      [barcode]
    );

    let parcelId = null;
    let assignedGate = 5; // Reject Gate = 5 (matches CHECK gate_assigned BETWEEN 1 AND 5)
    let region = 'Reject';
    let statusText = 'Rejected';

    if (rows.length > 0) {
      const targetGate = Number(rows[0].target_gate);
      if (targetGate >= 1 && targetGate <= 4) {
        parcelId = rows[0].id;
        assignedGate = targetGate;
        region = rows[0].region;
        statusText = 'Sorted';
      }
    }

    const [insertResult] = await db.query(
      `INSERT INTO sorting_logs (parcel_id, barcode_data, gate_assigned, status)
       VALUES (?, ?, ?, ?)`,
      [parcelId, barcode, assignedGate, statusText]
    );

    // Log RX scan & TX gate command to machine_logs
    await insertMachineLog({
      direction: 'RX',
      event_type: 'SCAN',
      severity: statusText === 'Rejected' ? 'WARNING' : 'INFO',
      payload: `SCAN:${barcode}`,
      message:
        statusText === 'Sorted'
          ? `Barcode ${barcode} matched (${region}) -> Gate ${assignedGate}`
          : `Unrecognized barcode ${barcode} -> Routed to Reject Gate (Gate 5)`
    });

    await insertMachineLog({
      direction: 'TX',
      event_type: 'CMD',
      severity: 'INFO',
      payload: `SORT:${assignedGate}`,
      message: `Dispatched gate command -> ${getGateName(assignedGate)}`
    });

    // Update machine_status last_sync_at & last_command
    await ensureMachineStatusRow();
    await db.query(
      `UPDATE machine_status SET last_command = ?, last_sync_at = NOW() WHERE id = 1`,
      [`SORT:${assignedGate}`]
    );

    const summary = await getDashboardSummary();
    io.emit('dashboard:update', summary);
    io.emit('new-parcel', summary);
    io.emit('machine:status', summary.machine_status);

    return res.status(200).json({
      success: true,
      message: 'Gate checked, logged and broadcasted successfully!',
      id: insertResult.insertId,
      parcel_id: parcelId,
      barcode,
      gate: assignedGate,
      gate_name: getGateName(assignedGate),
      region,
      status: statusText
    });
  } catch (error) {
    console.error('Database Error (/api/check-parcel):', error);
    return res.status(500).json({ success: false, message: 'Internal server database error' });
  }
});

// 3. Parcels Master List (Optional lookup / quick register)
app.get('/api/parcels', async (req, res) => {
  try {
    const [rows] = await db.query(
      'SELECT id, barcode_data, target_gate, region, created_at FROM parcels ORDER BY id ASC'
    );
    return res.status(200).json({ success: true, parcels: rows });
  } catch (error) {
    console.error('Error fetching parcels:', error);
    return res.status(500).json({ success: false, message: 'Failed to fetch parcels' });
  }
});

app.post('/api/parcels', async (req, res) => {
  const barcode = String(req.body?.barcode_data || req.body?.barcode || '').trim();
  const targetGate = parseInt(req.body?.target_gate, 10);
  const region = String(req.body?.region || GATE_INFO[targetGate]?.region || '').trim();

  if (!barcode || !(targetGate >= 1 && targetGate <= 4) || !region) {
    return res.status(400).json({
      success: false,
      message: 'barcode_data, target_gate (1-4), and region are required'
    });
  }

  try {
    const [result] = await db.query(
      'INSERT INTO parcels (barcode_data, target_gate, region) VALUES (?, ?, ?)',
      [barcode, targetGate, region]
    );
    return res.status(201).json({
      success: true,
      parcel: { id: result.insertId, barcode_data: barcode, target_gate: targetGate, region }
    });
  } catch (error) {
    if (error.code === 'ER_DUP_ENTRY') {
      return res.status(409).json({ success: false, message: 'Barcode already exists in parcels' });
    }
    console.error('Error creating parcel:', error);
    return res.status(500).json({ success: false, message: 'Failed to create parcel' });
  }
});

// 4. Live Serial Monitor (machine_logs)
app.get('/api/serial-logs', async (req, res) => {
  try {
    const logs = await getSerialLogs(req.query.limit || 100, {
      direction: req.query.direction,
      event_type: req.query.event_type,
      severity: req.query.severity
    });
    return res.status(200).json({ success: true, logs });
  } catch (error) {
    console.error('Error fetching serial logs:', error);
    return res.status(500).json({ success: false, message: 'Failed to fetch serial logs' });
  }
});

app.post('/api/serial-logs', async (req, res) => {
  const { direction, event_type, severity, payload, message } = req.body || {};
  if (!payload) {
    return res.status(400).json({ success: false, message: 'Missing payload' });
  }

  try {
    const log = await insertMachineLog({
      direction: direction || 'RX',
      event_type: event_type || 'LOG',
      severity: severity || 'INFO',
      payload,
      message: message || null
    });

    if (log.severity === 'WARNING' || log.severity === 'CRITICAL' || log.event_type === 'ERR') {
      const summary = await getDashboardSummary();
      io.emit('dashboard:update', summary);
    }

    return res.status(201).json({ success: true, log });
  } catch (error) {
    console.error('Error creating serial log:', error);
    return res.status(500).json({ success: false, message: 'Failed to save serial log' });
  }
});

// 5. Alarm Log & Ack
app.get('/api/alarms', async (req, res) => {
  try {
    const onlyUnacked = req.query.only_unacked === 'true' || req.query.only_unacked === '1';
    const data = await getAlarms({
      onlyUnacked,
      severity: req.query.severity || null,
      limit: req.query.limit || 100
    });
    return res.status(200).json({ success: true, ...data });
  } catch (error) {
    console.error('Error fetching alarms:', error);
    return res.status(500).json({ success: false, message: 'Failed to fetch alarms' });
  }
});

async function handleAckAlarm(req, res) {
  const id = parseInt(req.params.id, 10);
  if (!Number.isInteger(id) || id <= 0) {
    return res.status(400).json({ success: false, message: 'Invalid alarm id' });
  }

  try {
    const [result] = await db.query(
      `UPDATE machine_logs
       SET is_acked = 1, acked_at = COALESCE(acked_at, NOW())
       WHERE id = ?`,
      [id]
    );

    if (result.affectedRows === 0) {
      return res.status(404).json({ success: false, message: 'Alarm log not found' });
    }

    const [rows] = await db.query(
      `SELECT id, direction, event_type, severity, payload, message, is_acked, acked_at, created_at
       FROM machine_logs
       WHERE id = ?`,
      [id]
    );
    const alarm = { ...rows[0], is_acked: Boolean(rows[0].is_acked) };

    const alarmData = await getAlarms({ limit: 50 });
    io.emit('alarm:acked', {
      alarm,
      unacked_alarm_count: alarmData.unacked_count
    });

    const summary = await getDashboardSummary();
    io.emit('dashboard:update', summary);

    return res.status(200).json({
      success: true,
      alarm,
      unacked_alarm_count: alarmData.unacked_count
    });
  } catch (error) {
    console.error('Error acknowledging alarm:', error);
    return res.status(500).json({ success: false, message: 'Failed to acknowledge alarm' });
  }
}

app.post('/api/alarms/:id/ack', handleAckAlarm);
app.patch('/api/alarms/:id/ack', handleAckAlarm);

app.post('/api/alarms/ack-all', async (req, res) => {
  try {
    const [result] = await db.query(
      `UPDATE machine_logs
       SET is_acked = 1, acked_at = NOW()
       WHERE is_acked = 0 AND (severity IN ('WARNING', 'CRITICAL') OR event_type = 'ERR')`
    );

    io.emit('alarm:acked-all', { acked_count: result.affectedRows });
    const summary = await getDashboardSummary();
    io.emit('dashboard:update', summary);

    return res.status(200).json({
      success: true,
      acked_count: result.affectedRows,
      unacked_alarm_count: 0
    });
  } catch (error) {
    console.error('Error acknowledging all alarms:', error);
    return res.status(500).json({ success: false, message: 'Failed to acknowledge all alarms' });
  }
});

// 6. Machine Status & Control Commands
app.get('/api/machine/status', async (req, res) => {
  try {
    const machine_status = await getMachineStatus();
    return res.status(200).json({ success: true, machine_status });
  } catch (error) {
    console.error('Error fetching machine status:', error);
    return res.status(500).json({ success: false, message: 'Failed to fetch machine status' });
  }
});

async function handleUpdateMachineStatus(req, res) {
  try {
    const current = await getMachineStatus();
    const {
      state = current.state,
      com_port = current.com_port,
      baud_rate = current.baud_rate,
      remote_control_enabled = current.remote_control_enabled,
      last_command = current.last_command
    } = req.body || {};

    if (!VALID_MACHINE_STATES.has(state)) {
      return res.status(400).json({
        success: false,
        message: 'Invalid state. Allowed: RUNNING, IDLE, E-STOP, DISCONNECTED'
      });
    }

    const parsedBaud = parseInt(baud_rate, 10) || 115200;
    const remoteBit = remote_control_enabled ? 1 : 0;

    await db.query(
      `UPDATE machine_status
       SET state = ?, com_port = ?, baud_rate = ?, remote_control_enabled = ?, last_command = ?, last_sync_at = NOW()
       WHERE id = 1`,
      [state, com_port || null, parsedBaud, remoteBit, last_command || null]
    );

    const updated = await getMachineStatus();

    await insertMachineLog({
      direction: 'SYS',
      event_type: state === 'E-STOP' ? 'ERR' : 'LOG',
      severity: state === 'E-STOP' ? 'CRITICAL' : state === 'DISCONNECTED' ? 'WARNING' : 'INFO',
      payload: `STATUS:${state} ${updated.com_port || '-'}@${updated.baud_rate}`,
      message: `Machine status updated to ${state} (Remote: ${updated.remote_control_enabled ? 'ON' : 'OFF'})`
    });

    io.emit('machine:status', updated);
    const summary = await getDashboardSummary();
    io.emit('dashboard:update', summary);

    return res.status(200).json({ success: true, machine_status: updated });
  } catch (error) {
    console.error('Error updating machine status:', error);
    return res.status(500).json({ success: false, message: 'Failed to update machine status' });
  }
}

app.put('/api/machine/status', handleUpdateMachineStatus);
app.patch('/api/machine/status', handleUpdateMachineStatus);
app.post('/api/machine/status', handleUpdateMachineStatus);

app.post('/api/machine/remote-control', async (req, res) => {
  try {
    await ensureMachineStatusRow();
    const enabled = Boolean(req.body?.enabled);
    await db.query(
      `UPDATE machine_status SET remote_control_enabled = ?, last_sync_at = NOW() WHERE id = 1`,
      [enabled ? 1 : 0]
    );
    const updated = await getMachineStatus();

    await insertMachineLog({
      direction: 'SYS',
      event_type: 'LOG',
      severity: 'INFO',
      payload: `REMOTE_CONTROL:${enabled ? 'ON' : 'OFF'}`,
      message: `Remote control ${enabled ? 'enabled' : 'disabled'} by operator`
    });

    io.emit('machine:status', updated);
    const summary = await getDashboardSummary();
    io.emit('dashboard:update', summary);

    return res.status(200).json({ success: true, machine_status: updated });
  } catch (error) {
    console.error('Error toggling remote control:', error);
    return res.status(500).json({ success: false, message: 'Failed to toggle remote control' });
  }
});

app.post('/api/machine/command', async (req, res) => {
  try {
    const result = await executeMachineCommand(req.body || {});
    return res.status(200).json({ success: true, ...result });
  } catch (error) {
    const status = error.statusCode || 500;
    if (status === 500) {
      console.error('Error executing machine command:', error);
    }
    return res.status(status).json({ success: false, message: error.message || 'Command failed' });
  }
});

// 7. Traceability Log & Export CSV
app.get('/api/traceability', async (req, res) => {
  try {
    const data = await getTraceabilityLogs(req.query);
    return res.status(200).json({ success: true, ...data });
  } catch (error) {
    console.error('Error fetching traceability logs:', error);
    return res.status(500).json({ success: false, message: 'Failed to fetch traceability logs' });
  }
});

app.get(['/api/traceability/export', '/api/export-csv'], async (req, res) => {
  try {
    const { whereSql, params } = buildTraceabilityFilter(req.query);
    const [rows] = await db.query(
      `SELECT
         l.id,
         l.created_at,
         l.barcode_data,
         l.parcel_id,
         COALESCE(p.region, CASE WHEN l.gate_assigned = 5 THEN 'Reject' ELSE 'Unknown' END) AS region,
         l.gate_assigned,
         l.status
       FROM sorting_logs l
       LEFT JOIN parcels p
         ON (l.parcel_id IS NOT NULL AND l.parcel_id = p.id)
         OR (l.parcel_id IS NULL AND l.barcode_data = p.barcode_data)
       ${whereSql}
       ORDER BY l.created_at DESC, l.id DESC`,
      params
    );

    const headers = ['ID', 'Timestamp', 'Barcode', 'Parcel_ID', 'Region', 'Gate', 'Gate_Name', 'Status'];
    const lines = [headers.join(',')];

    for (const r of rows) {
      const gateNum = Number(r.gate_assigned);
      lines.push(
        [
          escapeCsvCell(r.id),
          escapeCsvCell(formatDateTime(r.created_at)),
          escapeCsvCell(r.barcode_data),
          escapeCsvCell(r.parcel_id ?? ''),
          escapeCsvCell(r.region),
          escapeCsvCell(gateNum),
          escapeCsvCell(getGateName(gateNum)),
          escapeCsvCell(r.status)
        ].join(',')
      );
    }

    const now = new Date();
    const pad = (n) => String(n).padStart(2, '0');
    const stamp = `${now.getFullYear()}${pad(now.getMonth() + 1)}${pad(now.getDate())}_${pad(now.getHours())}${pad(now.getMinutes())}${pad(now.getSeconds())}`;

    // UTF-8 BOM for clean Excel compatibility
    const csvContent = `\uFEFF${lines.join('\r\n')}`;
    res.setHeader('Content-Type', 'text/csv; charset=utf-8');
    res.setHeader('Content-Disposition', `attachment; filename="bc_rps_traceability_${stamp}.csv"`);
    return res.status(200).send(csvContent);
  } catch (error) {
    console.error('Error exporting CSV:', error);
    return res.status(500).json({ success: false, message: 'Failed to export CSV' });
  }
});

// =========================================================================
// WebSockets (Socket.io)
// =========================================================================
io.on('connection', async (socket) => {
  console.log(`Dashboard connected: ${socket.id}`);

  try {
    const summary = await getDashboardSummary();
    socket.emit('init-dashboard', summary);
  } catch (err) {
    console.error('Failed to send initial data to dashboard:', err);
  }

  socket.on('dashboard:refresh', async () => {
    try {
      const summary = await getDashboardSummary();
      socket.emit('dashboard:update', summary);
    } catch (err) {
      console.error('Failed to refresh dashboard:', err);
    }
  });

  socket.on('machine:command', async (payload, callback) => {
    try {
      const result = await executeMachineCommand(payload || {});
      if (typeof callback === 'function') callback({ success: true, ...result });
    } catch (err) {
      if (typeof callback === 'function') {
        callback({ success: false, message: err.message || 'Command failed' });
      }
    }
  });

  socket.on('disconnect', () => {
    console.log(`Dashboard disconnected: ${socket.id}`);
  });
});

// Keep rolling throughput_per_min accurate while clients are viewing the dashboard
const kpiTimer = setInterval(async () => {
  if (io.engine.clientsCount === 0) return;
  try {
    const kpi = await getKpiStats();
    io.emit('kpi:update', kpi);
  } catch (err) {
    console.error('Failed periodic KPI update:', err);
  }
}, 10000);
kpiTimer.unref();

// =========================================================================
// Start Server
// =========================================================================
const PORT = process.env.PORT || 3000;

async function start() {
  try {
    await ensureMachineStatusRow();
    console.log(`Connected to MySQL database: ${process.env.DB_NAME || 'bc_rps_db'}`);
  } catch (err) {
    console.error('Initial MySQL connection check failed:', err.message);
  }

  server.listen(PORT, '0.0.0.0', () => {
    console.log(`BC-RPS Server running on http://127.0.0.1:${PORT}`);
  });
}

start();
