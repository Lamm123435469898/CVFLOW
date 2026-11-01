'use strict';

const { Pool } = require('pg');
const { createReceiverServer } = require('./server.cjs');
const { validateDatabaseTarget } = require('./config.cjs');

const databaseUrl = process.env.AUTOMATION_DATABASE_URL;
const expectedDatabaseName = process.env.AUTOMATION_DATABASE_NAME;
const webhookSecret = process.env.CVFLOW_N8N_WEBHOOK_SECRET;
const publicBaseUrl = process.env.CVFLOW_PUBLIC_BASE_URL;
const verifyDatabaseTls = process.env.AUTOMATION_DATABASE_SSL_VERIFY !== 'false';
const port = Number(process.env.PORT || 10000);

if (!databaseUrl || !webhookSecret || !publicBaseUrl || !Number.isInteger(port) || port < 1 || port > 65535) {
  throw new Error('RECEIVER_CONFIGURATION_INCOMPLETE');
}
validateDatabaseTarget(databaseUrl, expectedDatabaseName);

const pool = new Pool({
  connectionString: databaseUrl,
  ssl: { rejectUnauthorized: verifyDatabaseTls },
  max: 5,
  connectionTimeoutMillis: 5000,
  idleTimeoutMillis: 30000,
  application_name: 'cvflow-n8n-inbox-receiver',
});
pool.on('error', () => console.error('Automation inbox database connection failed.'));

const server = createReceiverServer({ pool, webhookSecret, publicBaseUrl });

async function start() {
  const result = await pool.query('SELECT current_database() AS database_name');
  if (result.rows?.[0]?.database_name !== expectedDatabaseName) {
    throw new Error('AUTOMATION_DATABASE_NAME_MISMATCH');
  }
  await new Promise((resolve, reject) => {
    server.once('error', reject);
    server.listen(port, '0.0.0.0', resolve);
  });
  console.log(`CVFlow automation inbox receiver ready on port ${port}`);
}

let closing = false;
async function shutdown() {
  if (closing) return;
  closing = true;
  server.close(async () => {
    await pool.end();
    process.exitCode = 0;
  });
}

process.once('SIGINT', shutdown);
process.once('SIGTERM', shutdown);

start().catch(async (error) => {
  console.error('CVFlow automation inbox receiver failed to start.', {
    code: error?.code || 'UNKNOWN',
    name: error?.name || 'Error',
    message: error?.message || 'Unknown startup error',
  });
  await pool.end();
  process.exitCode = 1;
});
