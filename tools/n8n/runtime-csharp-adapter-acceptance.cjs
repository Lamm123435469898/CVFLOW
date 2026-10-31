'use strict';
const fs = require('node:fs');
const path = require('node:path');
const crypto = require('node:crypto');
const { spawn } = require('node:child_process');
const { startFixtureService } = require('./fixture-service.cjs');

const root = 'D:/CVFlow';
const outputDirectory = path.join(root, 'scratch', 'n8n-runtime-evidence');
const tempRoot = path.join(root, '.local', 'n8n-temp');
const apphost = path.join(root, 'tools', 'n8n', 'csharp-adapter-harness', 'bin', 'Debug', 'net8.0', 'CSharpAdapterHarness.exe');
const receipt = {
  observedUtc: new Date().toISOString(),
  passed: 0,
  failed: 0,
  blocked: 0,
  cases: [],
  realEffects: false,
  mainCvflowIntegrated: false,
  databaseUsed: false
};
let service;
let directory;
let key;
let stage = 'n8n-health';

function pass(name) { receipt.cases.push({ name, result: 'PASS' }); receipt.passed++; }
function fail(name, category) { receipt.cases.push({ name, result: 'FAIL', category }); receipt.failed++; }
function blocked(name, category) { receipt.cases.push({ name, result: 'BLOCKED', category }); receipt.blocked++; }
function assert(condition, category) { if (!condition) throw new Error(category); }

async function runHarness() {
  const health = await fetch('http://127.0.0.1:5678/healthz', { signal: AbortSignal.timeout(5000), redirect: 'error' });
  assert(health.status === 200, 'N8N_HEALTH_UNAVAILABLE');
  stage = 'harness-prerequisite';
  assert(fs.existsSync(apphost), 'HARNESS_BUILD_MISSING');

  directory = fs.mkdtempSync(path.join(tempRoot, 'n8n-csharp-adapter-'));
  // An ASCII random secret survives the one-time base64 stdin handoff exactly.
  key = Buffer.from(crypto.randomBytes(32).toString('base64url'), 'ascii');
  stage = 'fixture-start';
  service = await startFixtureService({ filename: path.join(directory, 'synthetic-ledger.sqlite'), key });

  stage = 'csharp-adapter-delivery';
  const child = spawn(apphost, [], { cwd: root, stdio: ['pipe', 'pipe', 'pipe'], windowsHide: true });
  let stdout = '';
  let stderr = '';
  let overflow = false;
  const capture = (target, chunk) => {
    const next = target + chunk.toString('utf8');
    if (Buffer.byteLength(next) > 8192) { overflow = true; return target; }
    return next;
  };
  child.stdout.on('data', chunk => { stdout = capture(stdout, chunk); });
  child.stderr.on('data', chunk => { stderr = capture(stderr, chunk); });
  child.stdin.end(key.toString('base64') + '\n');

  const close = new Promise(resolve => child.once('close', (code, signal) => resolve({ code, signal })));
  let deadlineTimer;
  const deadline = new Promise((_, reject) => { deadlineTimer = setTimeout(() => reject(new Error('HARNESS_DEADLINE')), 45000); });
  let exit;
  try {
    exit = await Promise.race([close, deadline]).catch(async error => {
      if (error.message !== 'HARNESS_DEADLINE') throw error;
      child.kill();
      const cleaned = await Promise.race([
        close.then(result => ({ result })),
        new Promise(resolve => setTimeout(() => resolve({ timeout: true }), 5000))
      ]);
      if (cleaned.timeout) throw new Error('HARNESS_CLEANUP_UNVERIFIED');
      throw new Error('HARNESS_DEADLINE');
    });
  } finally {
    clearTimeout(deadlineTimer);
  }

  assert(!overflow, 'HARNESS_OUTPUT_LIMIT');
  if (exit.code !== 0 || exit.signal !== null) {
    const known = [
      'SYNTHETIC_KEY_INPUT_REQUIRED', 'SYNTHETIC_KEY_INPUT_INVALID', 'SYNTHETIC_KEY_TOO_SHORT',
      'SYNTHETIC_DELIVERY_NOT_ACKNOWLEDGED', 'NON_FIXTURE_EVENT_WAS_NOT_REJECTED',
      'DISPATCHER_SYNTHETIC_COMPLETION_INVALID', 'APPROVAL_PAYLOAD_CONTRACT_INVALID', 'SYNTHETIC_INVITATION_TOKEN_MISSING',
      'CONFIRMATION_PAYLOAD_CONTRACT_INVALID', 'DUPLICATE_DELIVERY_NOT_ACKNOWLEDGED'
    ];
    const safeError = known.find(value => stderr.includes(value));
    const adapterFailure = /(?:ADAPTER|DISPATCHER)_ACCEPTANCE_FAILED:(HttpRequestException|InvalidOperationException|TaskCanceledException)(?::(?:HTTP_STATUS_[1-5]\d\d|CONTRACT_FAILURE|TRANSPORT_FAILURE|EVENT_InterviewApproved|EVENT_InterviewConfirmed|ADAPTER_HTTP_[1-5]\d\d))*/.exec(stderr)?.[0];
    throw new Error(safeError || adapterFailure || 'HARNESS_EXIT_FAILURE');
  }
  const parsed = JSON.parse(stdout.trim());
  assert(parsed.path === 'CVFlow.InterviewOutboxDispatcherWorker->N8nAdapter->n8n->synthetic-SQLite-ledger' &&
    parsed.syntheticOnly === true && parsed.approved === true && parsed.confirmed === true &&
    parsed.recipientAndUtcSlotVerified === true && parsed.duplicateReplayAcknowledged === true && parsed.nonFixtureRejected === true,
    'HARNESS_RESULT_INVALID');
  pass('actual-dispatcher-adapter-hmac-delivery-and-n8n-durable-dedup');

  stage = 'ledger-invariants';
  const summary = service.summary();
  assert(service.calls() === 5, 'EXPECTED_FIVE_SIGNED_REQUESTS');
  assert(summary.events === 2 && summary.effects === 3 && summary.realEffects === false, 'SYNTHETIC_LEDGER_STATE_INVALID');
  pass('sqlite-fixture-ledger-duplicate-and-nonfixture-invariants');
  receipt.runtimeVerified = true;
  receipt.summary = summary;
}

(async () => {
  try {
    await runHarness();
  } catch (error) {
    const category = ['N8N_HEALTH_UNAVAILABLE', 'HARNESS_BUILD_MISSING'].includes(error.message)
      ? 'PREREQUISITE_UNAVAILABLE'
      : 'SYNTHETIC_RUNTIME_ASSERTION_OR_TRANSPORT_FAILURE';
    const diagnostic = ['N8N_HEALTH_UNAVAILABLE', 'HARNESS_BUILD_MISSING', 'HARNESS_EXIT_FAILURE',
      'SYNTHETIC_DELIVERY_NOT_ACKNOWLEDGED', 'NON_FIXTURE_EVENT_WAS_NOT_REJECTED',
      'SYNTHETIC_KEY_INPUT_REQUIRED', 'SYNTHETIC_KEY_INPUT_INVALID', 'SYNTHETIC_KEY_TOO_SHORT',
      'ADAPTER_ACCEPTANCE_FAILED:HttpRequestException', 'ADAPTER_ACCEPTANCE_FAILED:InvalidOperationException',
      'ADAPTER_ACCEPTANCE_FAILED:TaskCanceledException', 'DISPATCHER_ACCEPTANCE_FAILED:HttpRequestException',
      'DISPATCHER_ACCEPTANCE_FAILED:InvalidOperationException', 'DISPATCHER_ACCEPTANCE_FAILED:TaskCanceledException',
      'DISPATCHER_ACCEPTANCE_FAILED:InvalidOperationException:CONTRACT_FAILURE',
      'DISPATCHER_ACCEPTANCE_FAILED:InvalidOperationException:TRANSPORT_FAILURE',
      'HARNESS_RESULT_INVALID', 'EXPECTED_FIVE_SIGNED_REQUESTS',
      'SYNTHETIC_LEDGER_STATE_INVALID', 'HARNESS_DEADLINE', 'HARNESS_CLEANUP_UNVERIFIED'].includes(error.message) ? error.message : 'UNCLASSIFIED_FAILURE';
    const adapterStatus = /(?:ADAPTER|DISPATCHER)_ACCEPTANCE_FAILED:(?:HttpRequestException|InvalidOperationException|TaskCanceledException):HTTP_STATUS_([1-5]\d\d)/.exec(error.message);
    const eventAndStatus = /DISPATCHER_ACCEPTANCE_FAILED:[^:]+(?::(?:CONTRACT_FAILURE|TRANSPORT_FAILURE))?:(EVENT_InterviewApproved|EVENT_InterviewConfirmed):ADAPTER_HTTP_([1-5]\d\d)/.exec(error.message);
    const reportedDiagnostic = eventAndStatus ? `${eventAndStatus[1]}_ADAPTER_HTTP_${eventAndStatus[2]}` : adapterStatus ? `ADAPTER_HTTP_STATUS_${adapterStatus[1]}` : diagnostic;
    const caseName = stage.startsWith('csharp-adapter-') ? stage : 'csharp-adapter-' + stage;
    if (category === 'PREREQUISITE_UNAVAILABLE') blocked(caseName, reportedDiagnostic);
    else fail(caseName, reportedDiagnostic);
    if (service) receipt.observedFixtureRequests = service.calls();
    process.exitCode = 1;
  } finally {
    if (service) {
      try { await service.close(); }
      catch { fail('owned-fixture-service-cleanup', 'CLEANUP_FAILED'); process.exitCode = 1; }
    }
    if (key) key.fill(0);
    if (directory) {
      try { fs.rmSync(directory, { recursive: true, force: false }); }
      catch { fail('owned-fixture-directory-cleanup', 'CLEANUP_FAILED'); process.exitCode = 1; }
    }
    fs.mkdirSync(outputDirectory, { recursive: true });
    const filename = path.join(outputDirectory, `csharp-adapter-${Date.now()}.json`);
    fs.writeFileSync(filename, JSON.stringify(receipt, null, 2), { flag: 'wx' });
    console.log(JSON.stringify(receipt));
  }
})();
