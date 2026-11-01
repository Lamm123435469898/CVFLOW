'use strict';

const http = require('node:http');
const crypto = require('node:crypto');
const { identitySha256 } = require('../automation-event-identity.cjs');

const MAX_BODY_BYTES = 65536;
const UUID_PATTERN = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;
const UTC_ROUNDTRIP_PATTERN = /^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}\.\d{7}Z$/;

function createReceiverServer({ pool, webhookSecret, publicBaseUrl, replayWindowSeconds = 300, now = () => Math.floor(Date.now() / 1000) }) {
  if (!pool || typeof pool.query !== 'function') throw new Error('DATABASE_POOL_REQUIRED');
  if (typeof webhookSecret !== 'string' || Buffer.byteLength(webhookSecret, 'utf8') < 32) throw new Error('WEBHOOK_SECRET_TOO_WEAK');
  if (!Number.isInteger(replayWindowSeconds) || replayWindowSeconds < 1 || replayWindowSeconds > 3600) throw new Error('INVALID_REPLAY_WINDOW');

  const expectedBase = new URL(publicBaseUrl);
  if (expectedBase.protocol !== 'https:' || expectedBase.pathname !== '/' || expectedBase.search || expectedBase.hash ||
      expectedBase.username || expectedBase.password) throw new Error('INVALID_PUBLIC_BASE_URL');

  const server = http.createServer(async (req, res) => {
    if (req.method === 'GET' && req.url === '/healthz') return send(res, 200, { status: 'ok' });
    if (req.method === 'GET' && req.url === '/healthz/readiness') {
      try {
        await pool.query('SELECT 1');
        return send(res, 200, { status: 'ok' });
      } catch {
        return send(res, 503, { status: 'error' });
      }
    }
    if (req.method !== 'POST' || req.url !== '/webhook/cvflow/interview-events') {
      return send(res, 404, { error: 'NOT_FOUND' });
    }
    if (req.headers['content-type']?.split(';', 1)[0].trim().toLowerCase() !== 'application/json') {
      return send(res, 415, { error: 'JSON_REQUIRED' });
    }

    let rawBody;
    try {
      rawBody = await readBody(req);
    } catch (error) {
      return send(res, error.statusCode || 400, { error: error.publicCode || 'INVALID_REQUEST_BODY' });
    }

    const timestamp = req.headers['x-cvflow-timestamp'];
    const signature = req.headers['x-cvflow-signature'];
    if (!verifySignature(timestamp, signature, rawBody, webhookSecret, replayWindowSeconds, now())) {
      return send(res, 401, { error: 'INVALID_SIGNATURE_OR_TIMESTAMP' });
    }

    let envelope;
    try {
      envelope = JSON.parse(new TextDecoder('utf-8', { fatal: true }).decode(rawBody));
    } catch {
      return send(res, 400, { error: 'MALFORMED_JSON' });
    }

    if (!validateEnvelope(envelope, expectedBase)) return send(res, 400, { error: 'INVALID_EVENT_CONTRACT' });

    try {
      const digest = Buffer.from(identitySha256(envelope).slice(2), 'hex');
      const result = await pool.query(
        'SELECT accepted, duplicate, conflict FROM cvflow_automation.accept_event($1::uuid, $2::text, $3::bytea, $4::jsonb)',
        [envelope.eventId, envelope.eventType, digest, JSON.stringify(envelope.payload)],
      );
      const row = result.rows?.[0];
      if (!row || row.conflict === true || row.accepted !== true) {
        return send(res, row?.conflict === true ? 409 : 503, {
          accepted: false,
          eventId: envelope.eventId,
          error: row?.conflict === true ? 'EVENT_ID_CONFLICT' : 'INBOX_UNAVAILABLE',
        });
      }
      return send(res, 200, { accepted: true, duplicate: row.duplicate === true, eventId: envelope.eventId });
    } catch {
      return send(res, 503, { accepted: false, error: 'INBOX_UNAVAILABLE' });
    }
  });

  server.requestTimeout = 10000;
  server.headersTimeout = 5000;
  server.keepAliveTimeout = 5000;
  server.maxHeadersCount = 32;
  return server;
}

function verifySignature(timestamp, signature, rawBody, secret, replayWindowSeconds, currentTime) {
  if (typeof timestamp !== 'string' || !/^(0|[1-9]\d*)$/.test(timestamp) ||
      !Number.isSafeInteger(Number(timestamp)) || Math.abs(currentTime - Number(timestamp)) > replayWindowSeconds ||
      typeof signature !== 'string' || !/^[0-9a-f]{64}$/i.test(signature)) return false;
  const expected = crypto.createHmac('sha256', secret).update(`${timestamp}.`, 'ascii').update(rawBody).digest();
  return crypto.timingSafeEqual(expected, Buffer.from(signature, 'hex'));
}

function validateEnvelope(envelope, publicBase) {
  if (!envelope || typeof envelope !== 'object' || Array.isArray(envelope) ||
      !UUID_PATTERN.test(envelope.eventId || '') || !envelope.payload ||
      typeof envelope.payload !== 'object' || Array.isArray(envelope.payload) ||
      !UUID_PATTERN.test(envelope.payload.InterviewId || '') ||
      !isEmail(envelope.payload.RecipientEmail)) return false;

  const payload = envelope.payload;
  if (envelope.eventType === 'InterviewApproved') {
    if (payload.Action !== 'Approve' || !UUID_PATTERN.test(payload.CandidateId || '') ||
        !UUID_PATTERN.test(payload.JobId || '') || typeof payload.InvitationUrl !== 'string') return false;
    let invitation;
    try {
      invitation = new URL(payload.InvitationUrl);
    } catch {
      return false;
    }
    if (invitation.origin !== publicBase.origin || invitation.pathname !== '/' ||
        invitation.search || invitation.username || invitation.password) return false;
    const fragment = new URLSearchParams(invitation.hash.slice(1));
    return [...fragment.keys()].length === 1 && fragment.getAll('interview').length === 1 &&
      typeof fragment.get('interview') === 'string' && fragment.get('interview').length > 0;
  }

  if (envelope.eventType === 'InterviewConfirmed') {
    if (payload.Action !== 'Confirm' || !UUID_PATTERN.test(payload.SlotId || '') ||
        !UTC_ROUNDTRIP_PATTERN.test(payload.StartTimeUtc || '') ||
        !UTC_ROUNDTRIP_PATTERN.test(payload.EndTimeUtc || '')) return false;
    const start = Date.parse(payload.StartTimeUtc);
    const end = Date.parse(payload.EndTimeUtc);
    return Number.isFinite(start) && Number.isFinite(end) &&
      new Date(start).toISOString().slice(0, 19) === payload.StartTimeUtc.slice(0, 19) &&
      new Date(end).toISOString().slice(0, 19) === payload.EndTimeUtc.slice(0, 19) && end > start;
  }

  return false;
}

function isEmail(value) {
  return typeof value === 'string' && value.length <= 254 &&
    /^[^\s@<>(),;:"[\]]+@[^\s@<>(),;:"[\]]+\.[^\s@<>(),;:"[\]]+$/.test(value);
}

function readBody(req) {
  return new Promise((resolve, reject) => {
    const chunks = [];
    let size = 0;
    let tooLarge = false;
    req.on('data', chunk => {
      size += chunk.length;
      if (size > MAX_BODY_BYTES) tooLarge = true;
      else if (!tooLarge) chunks.push(chunk);
    });
    req.on('end', () => {
      if (tooLarge) {
        const error = new Error('BODY_TOO_LARGE');
        error.statusCode = 413;
        error.publicCode = 'BODY_TOO_LARGE';
        reject(error);
      } else {
        resolve(Buffer.concat(chunks));
      }
    });
    req.on('error', () => {
      const error = new Error('INVALID_REQUEST_BODY');
      error.statusCode = 400;
      error.publicCode = 'INVALID_REQUEST_BODY';
      reject(error);
    });
  });
}

function send(res, status, payload) {
  if (res.destroyed || res.writableEnded) return;
  const bytes = Buffer.from(JSON.stringify(payload));
  res.writeHead(status, {
    'content-type': 'application/json; charset=utf-8',
    'content-length': bytes.length,
    'cache-control': 'no-store',
    'x-content-type-options': 'nosniff',
  });
  res.end(bytes);
}

module.exports = { createReceiverServer, validateEnvelope, verifySignature };
