'use strict';

const test = require('node:test');
const assert = require('node:assert/strict');
const crypto = require('node:crypto');
const http = require('node:http');
const { createReceiverServer } = require('./server.cjs');
const { validateDatabaseTarget } = require('./config.cjs');

const secret = crypto.randomBytes(32).toString('hex');
const baseUrl = 'https://cvflow.example.invalid';
const approved = () => ({
  eventId: '11111111-1111-4111-8111-111111111111',
  eventType: 'InterviewApproved',
  payload: {
    InterviewId: '22222222-2222-4222-8222-222222222222',
    Action: 'Approve',
    CandidateId: '33333333-3333-4333-8333-333333333333',
    JobId: '44444444-4444-4444-8444-444444444444',
    RecipientEmail: 'candidate@example.invalid',
    InvitationUrl: `${baseUrl}/#interview=synthetic-token`,
  },
});
const confirmed = () => ({
  eventId: '55555555-5555-4555-8555-555555555555',
  eventType: 'InterviewConfirmed',
  payload: {
    InterviewId: '22222222-2222-4222-8222-222222222222',
    Action: 'Confirm',
    SlotId: '66666666-6666-4666-8666-666666666666',
    RecipientEmail: 'candidate@example.invalid',
    StartTimeUtc: '2030-04-05T03:00:00.0000000Z',
    EndTimeUtc: '2030-04-05T04:00:00.0000000Z',
  },
});

async function withServer(t, query) {
  const pool = { query };
  const server = createReceiverServer({ pool, webhookSecret: secret, publicBaseUrl: baseUrl, now: () => 1800000000 });
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve));
  t.after(() => new Promise(resolve => server.close(resolve)));
  return { origin: `http://127.0.0.1:${server.address().port}`, pool };
}

function sign(rawBody, timestamp = '1800000000') {
  return crypto.createHmac('sha256', secret).update(`${timestamp}.`, 'ascii').update(rawBody).digest('hex');
}

function post(origin, body, { timestamp = '1800000000', signature, contentType = 'application/json' } = {}) {
  const bytes = Buffer.isBuffer(body) ? body : Buffer.from(typeof body === 'string' ? body : JSON.stringify(body));
  return new Promise((resolve, reject) => {
    const req = http.request(`${origin}/webhook/cvflow/interview-events`, {
      method: 'POST',
      headers: {
        'content-type': contentType,
        'content-length': bytes.length,
        'x-cvflow-timestamp': timestamp,
        'x-cvflow-signature': signature ?? sign(bytes, timestamp),
      },
    }, res => {
      const chunks = [];
      res.on('data', chunk => chunks.push(chunk));
      res.on('end', () => resolve({ status: res.statusCode, body: JSON.parse(Buffer.concat(chunks).toString('utf8')) }));
    });
    req.on('error', reject);
    req.end(bytes);
  });
}

test('signed raw approval is durably accepted and calls only the parameterized inbox function', async t => {
  let call;
  const { origin } = await withServer(t, async (...args) => {
    call = args;
    return { rows: [{ accepted: true, duplicate: false, conflict: false }] };
  });
  const event = approved();
  const result = await post(origin, event);
  assert.equal(result.status, 200);
  assert.deepEqual(result.body, { accepted: true, duplicate: false, eventId: event.eventId });
  assert.match(call[0], /cvflow_automation\.accept_event\(\$1::uuid, \$2::text, \$3::bytea, \$4::jsonb\)/);
  assert.equal(call[1][0], event.eventId);
  assert.equal(call[1][1], event.eventType);
  assert.equal(Buffer.isBuffer(call[1][2]), true);
  assert.equal(JSON.parse(call[1][3]).InvitationUrl, event.payload.InvitationUrl);
});

test('same event replay returns 200 duplicate; reused identity conflict returns 409', async t => {
  const { origin } = await withServer(t, async () => ({ rows: [{ accepted: true, duplicate: true, conflict: false }] }));
  const result = await post(origin, approved());
  assert.equal(result.status, 200);
  assert.equal(result.body.duplicate, true);

  const conflict = await withServer(t, async () => ({ rows: [{ accepted: false, duplicate: false, conflict: true }] }));
  const changed = await post(conflict.origin, approved());
  assert.equal(changed.status, 409);
  assert.equal(changed.body.error, 'EVENT_ID_CONFLICT');
});

test('HMAC validates exact bytes and rejects missing, stale, and tampered signatures before database access', async t => {
  let calls = 0;
  const { origin } = await withServer(t, async () => { calls++; return { rows: [] }; });
  const raw = Buffer.from(JSON.stringify(approved()));
  const signedRaw = sign(raw);
  const wrong = await post(origin, Buffer.concat([raw, Buffer.from(' ')]), { signature: signedRaw });
  assert.equal(wrong.status, 401);
  const stale = await post(origin, raw, { timestamp: '1799999699', signature: sign(raw, '1799999699') });
  assert.equal(stale.status, 401);
  const missing = await post(origin, raw, { signature: '' });
  assert.equal(missing.status, 401);
  assert.equal(calls, 0);
});

test('malformed, unsupported, remote invitation URL, and invalid confirmation are rejected', async t => {
  const { origin } = await withServer(t, async () => { throw new Error('must not reach db'); });
  assert.equal((await post(origin, '{')).status, 400);
  const remote = approved();
  remote.payload.InvitationUrl = 'https://outside.example/#interview=x';
  assert.equal((await post(origin, remote)).status, 400);
  const invalidConfirmation = confirmed();
  invalidConfirmation.payload.EndTimeUtc = invalidConfirmation.payload.StartTimeUtc;
  assert.equal((await post(origin, invalidConfirmation)).status, 400);
  assert.equal((await post(origin, { ...approved(), eventType: 'Other' })).status, 400);
});

test('database failure is a non-success response and does not expose database details', async t => {
  const { origin } = await withServer(t, async () => { throw new Error('private database details'); });
  const result = await post(origin, approved());
  assert.equal(result.status, 503);
  assert.equal(JSON.stringify(result.body).includes('private database details'), false);
});

test('payload limit and readiness endpoint fail closed', async t => {
  const { origin } = await withServer(t, async () => { throw new Error('offline'); });
  const large = Buffer.alloc(65537, 32);
  const response = await post(origin, large);
  assert.equal(response.status, 413);
  const ready = await fetch(`${origin}/healthz/readiness`);
  assert.equal(ready.status, 503);
});

test('receiver configuration rejects weak secrets and unsafe public origins', () => {
  const pool = { query: async () => ({ rows: [] }) };
  assert.throws(() => createReceiverServer({ pool, webhookSecret: 'short', publicBaseUrl: baseUrl }), /WEBHOOK_SECRET_TOO_WEAK/);
  assert.throws(() => createReceiverServer({ pool, webhookSecret: secret, publicBaseUrl: 'http://remote.example.invalid' }), /INVALID_PUBLIC_BASE_URL/);
});

test('database target must be an explicitly named separate PostgreSQL database with TLS controlled by service', () => {
  assert.equal(
    validateDatabaseTarget('postgresql://user:pass@db.example.invalid/cvflow_automation_staging', 'cvflow_automation_staging').pathname,
    '/cvflow_automation_staging',
  );
  assert.throws(() => validateDatabaseTarget('postgresql://user:pass@db.example.invalid/cvflow', 'cvflow'), /INVALID_AUTOMATION_DATABASE_TARGET/);
  assert.throws(() => validateDatabaseTarget('postgresql://user:pass@db.example.invalid/cvflow_automation_staging?sslmode=no-verify', 'cvflow_automation_staging'), /INVALID_AUTOMATION_DATABASE_TARGET/);
});
