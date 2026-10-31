-- REVIEW-ONLY DRAFT — DO NOT EXECUTE.
-- New dedicated n8n_cvflow_automation / n8n_cvflow_automation_test databases ONLY.
-- Schema automation and non-login owner must be separately approved/provisioned.
-- No role creation, grants, connections, migration or function implementation here.
-- NORMAL LOGGED tables; runtime direct DML forbidden in future deployment.
-- Required transactional APIs and provider reconciliation are NOT implemented.

CREATE TABLE automation.events (
  event_id uuid PRIMARY KEY CHECK (event_id <> '00000000-0000-0000-0000-000000000000'::uuid),
  event_type text NOT NULL CHECK (event_type IN ('InterviewApproved','InterviewConfirmed')),
  contract_version smallint NOT NULL DEFAULT 1 CHECK (contract_version = 1),
  identity jsonb NOT NULL CHECK (jsonb_typeof(identity) = 'object'),
  execution_mode text NOT NULL DEFAULT 'FAKE' CHECK (execution_mode = 'FAKE'),
  approval_state text NOT NULL DEFAULT 'SnapshotOnly' CHECK (approval_state IN ('SnapshotOnly','Revoked','Unverified')),
  status text NOT NULL DEFAULT 'Accepted' CHECK (status IN ('Accepted','Processing','RetryableFailure','Completed','TerminalFailure')),
  attempt_count integer NOT NULL DEFAULT 0 CHECK (attempt_count >= 0),
  max_attempts integer NOT NULL DEFAULT 5 CHECK (max_attempts BETWEEN 1 AND 20),
  generation bigint NOT NULL DEFAULT 0 CHECK (generation >= 0),
  claim_token uuid,
  lease_until timestamptz,
  next_attempt_at timestamptz,
  invitation_cipher jsonb CHECK (invitation_cipher IS NULL OR jsonb_typeof(invitation_cipher) = 'object'),
  invitation_expires_at timestamptz,
  invitation_signed_at bigint,
  accepted_at timestamptz NOT NULL DEFAULT clock_timestamp(),
  updated_at timestamptz NOT NULL DEFAULT clock_timestamp(),
  finished_at timestamptz,
  last_error_code varchar(80),
  CHECK (attempt_count <= max_attempts AND generation >= attempt_count),
  CHECK ((status = 'Processing' AND claim_token IS NOT NULL AND lease_until IS NOT NULL)
      OR (status <> 'Processing' AND claim_token IS NULL AND lease_until IS NULL)),
  CHECK ((status IN ('Accepted','RetryableFailure')) = (next_attempt_at IS NOT NULL)),
  CHECK ((status IN ('Completed','TerminalFailure')) = (finished_at IS NOT NULL)),
  CHECK (event_type = 'InterviewApproved' OR
      (invitation_cipher IS NULL AND invitation_expires_at IS NULL AND invitation_signed_at IS NULL)),
  CHECK ((invitation_cipher IS NULL AND invitation_expires_at IS NULL AND invitation_signed_at IS NULL)
      OR (invitation_cipher IS NOT NULL AND invitation_expires_at IS NOT NULL AND invitation_signed_at IS NOT NULL))
);

CREATE TABLE automation.effects (
  event_id uuid NOT NULL REFERENCES automation.events(event_id) ON DELETE RESTRICT,
  effect_kind text NOT NULL CHECK (effect_kind IN ('InvitationEmail','CalendarCreate','ConfirmationEmail','CalendarCallback')),
  ordinal smallint NOT NULL CHECK (ordinal BETWEEN 1 AND 3),
  effect_key text NOT NULL UNIQUE,
  status text NOT NULL DEFAULT 'Pending' CHECK (status IN ('Pending','InFlight','RetryableFailure','Completed','TerminalFailure','OutcomeUnknown')),
  attempt_count integer NOT NULL DEFAULT 0 CHECK (attempt_count BETWEEN 0 AND 5),
  claim_generation bigint,
  claim_token uuid,
  request_frozen_at timestamptz,
  request_cipher jsonb CHECK (request_cipher IS NULL OR jsonb_typeof(request_cipher) = 'object'),
  request_sha256 bytea CHECK (request_sha256 IS NULL OR octet_length(request_sha256) = 32),
  receipt_generation bigint,
  next_attempt_at timestamptz,
  first_attempt_at timestamptz,
  finished_at timestamptz,
  last_error_code varchar(80),
  PRIMARY KEY (event_id,effect_kind),
  UNIQUE (event_id,ordinal),
  CHECK (effect_key = 'cvflow:v1:' || event_id::text || ':' || effect_kind),
  CHECK ((status = 'InFlight' AND claim_generation IS NOT NULL AND claim_generation > 0 AND claim_token IS NOT NULL)
      OR (status <> 'InFlight' AND claim_generation IS NULL AND claim_token IS NULL)),
  CHECK ((request_frozen_at IS NULL AND request_sha256 IS NULL AND request_cipher IS NULL)
      OR (request_frozen_at IS NOT NULL AND request_sha256 IS NOT NULL)),
  CHECK (status <> 'InFlight' OR (request_frozen_at IS NOT NULL AND request_cipher IS NOT NULL)),
  CHECK ((status = 'Completed') = (receipt_generation IS NOT NULL)),
  CHECK ((status IN ('Completed','TerminalFailure','OutcomeUnknown')) = (finished_at IS NOT NULL)),
  CHECK ((status = 'RetryableFailure') = (next_attempt_at IS NOT NULL))
);

CREATE TABLE automation.effect_attempts (
  event_id uuid NOT NULL,
  effect_kind text NOT NULL,
  generation bigint NOT NULL CHECK (generation > 0),
  attempt_no integer NOT NULL CHECK (attempt_no BETWEEN 1 AND 5),
  claim_token uuid NOT NULL,
  request_sha256 bytea NOT NULL CHECK (octet_length(request_sha256) = 32),
  status text NOT NULL CHECK (status IN ('InFlight','Succeeded','DefiniteNoEffect','Unknown')),
  began_at timestamptz NOT NULL DEFAULT clock_timestamp(),
  finished_at timestamptz,
  error_code varchar(80),
  PRIMARY KEY (event_id,effect_kind,generation),
  UNIQUE (event_id,effect_kind,attempt_no),
  FOREIGN KEY (event_id,effect_kind) REFERENCES automation.effects(event_id,effect_kind) ON DELETE RESTRICT,
  CHECK ((status <> 'InFlight') = (finished_at IS NOT NULL))
);

CREATE TABLE automation.receipts (
  event_id uuid NOT NULL,
  effect_kind text NOT NULL,
  generation bigint NOT NULL,
  request_sha256 bytea NOT NULL CHECK (octet_length(request_sha256) = 32),
  provider_id varchar(255),
  category text NOT NULL CHECK (category IN ('FAKE_ACCEPTED','CALLBACK_ACCEPTED')),
  safe_metadata jsonb NOT NULL CHECK (jsonb_typeof(safe_metadata) = 'object'),
  recorded_at timestamptz NOT NULL DEFAULT clock_timestamp(),
  PRIMARY KEY (event_id,effect_kind),
  UNIQUE (event_id,effect_kind,generation),
  FOREIGN KEY (event_id,effect_kind,generation)
      REFERENCES automation.effect_attempts(event_id,effect_kind,generation) ON DELETE RESTRICT
);

ALTER TABLE automation.effects ADD CONSTRAINT completed_receipt_reference
  FOREIGN KEY (event_id,effect_kind,receipt_generation)
  REFERENCES automation.receipts(event_id,effect_kind,generation) ON DELETE RESTRICT;

CREATE INDEX events_due ON automation.events(next_attempt_at,accepted_at,event_id)
  WHERE status IN ('Accepted','RetryableFailure');
CREATE INDEX events_expired ON automation.events(lease_until,event_id) WHERE status = 'Processing';
CREATE INDEX effects_retry_due ON automation.effects(next_attempt_at,event_id) WHERE status = 'RetryableFailure';
CREATE INDEX attempts_unresolved ON automation.effect_attempts(began_at,event_id) WHERE status IN ('InFlight','Unknown');
CREATE INDEX receipts_retention ON automation.receipts(recorded_at,event_id);

/* TRANSACTION SPECIFICATIONS, NOT executable function bodies:

ACCEPT (READ COMMITTED, single connection/node transaction):
 Authenticate exact raw HTTP bytes BEFORE parsing or opening acceptance transaction.
 Strictly normalize supported identities; enforce body sizes and encryption contract.
 INSERT event ... ON CONFLICT(event_id) DO NOTHING RETURNING event_id;
 If inserted: insert EXACT approved effect plan in this same transaction.
 If conflicted: SECOND SQL statement SELECT ... FOR UPDATE using fresh snapshot;
   compare full identity/event_type/version; mismatch -> 409, no updates.
   equivalent -> 200 only after COMMIT; no new effects/reset/reopen.
 Raise on validation failure AFTER a write so all writes roll back.
 Commit result confirmed -> exactly HTTP 200; unknown COMMIT or store failure -> 503.

CLAIM (illustrative parameterized SQL, caller supplies fresh UUID $1):
 WITH candidate AS (
   SELECT event_id FROM automation.events
   WHERE status IN ('Accepted','RetryableFailure')
     AND execution_mode='FAKE' AND approval_state='SnapshotOnly'
     AND event_type IN ('InterviewApproved','InterviewConfirmed')
     AND next_attempt_at <= clock_timestamp() AND attempt_count < max_attempts
   ORDER BY next_attempt_at,accepted_at,event_id
   LIMIT 1 FOR UPDATE SKIP LOCKED
 ) UPDATE automation.events e
 SET status='Processing',attempt_count=e.attempt_count+1,generation=e.generation+1,
     claim_token=$1::uuid,lease_until=clock_timestamp()+interval '5 minutes',
     next_attempt_at=NULL,updated_at=clock_timestamp()
 FROM candidate c WHERE e.event_id=c.event_id
 RETURNING e.event_id,e.generation,e.attempt_count,e.claim_token,e.lease_until;

FENCE (all mutation APIs):
 SELECT ... FROM automation.events WHERE event_id=$1 FOR UPDATE;
 Capture clock_timestamp AFTER acquiring lock; require Processing + token $2 +
 generation $3 + lease_until > captured clock + approval_state SnapshotOnly.
 Then lock effect row, then attempt/receipt, in that fixed order. No transaction over HTTP.
 A mismatched/expired owner raises before any writes; ZERO row result is not success.

RENEW: after parent lock/fence, conditional UPDATE
 SET lease_until=captured_now+interval '5 minutes', updated_at=captured_now
 WHERE event_id=$1 AND status='Processing' AND claim_token=$2
 AND generation=$3 AND lease_until>captured_now;
 require affected rows=1; never resurrect expired lease.

BEGIN EFFECT: require supported plan, all lower ordinals Completed, due timestamp,
 live fence with >=60s remaining and attempt_count<5; skip Completed using receipt.
 Freeze exact encrypted request and digest only once; immutable across retries.
 Increment effect attempt_count, INSERT attempt keyed (event,kind,generation), set
 InFlight/token/generation, clear effect due. COMMIT intent BEFORE provider call.
 No provider operation if intent COMMIT uncertain or fence lost.

FINISH: in one locked/fenced transaction, validate effect/attempt hash/token/generation;
 INSERT matching safe receipt, update attempt Succeeded/finished_at,
 update effect Completed/receipt_generation/finished_at, clear effect claim/due.
 If exact plan is all Completed, update event Completed/finished_at, clear claim/lease/due;
 remove unnecessary request_cipher and invitation fields together; retain hashes/tombstones.
 Otherwise keep Processing claim. COMMIT ALL or NONE. Repeat on Completed compares receipt.

FAIL: fenced transaction, categorize: definite no action -> RetryableFailure + due;
 permanent -> TerminalFailure; possibly executed without reconciliation -> OutcomeUnknown.
 Set attempt terminal status/time; preserve frozen hash, clear effect claim.
 Set parent retry due or terminal/finished_at and clear parent claim/lease.
 Next due = database now + min(900,10*2^(event_attempt_count-1)) seconds;
 persist once, optional bounded Retry-After only lengthens. Exhaustion forbids claim six.

RECOVERY: bounded expired Processing rows SKIP LOCKED; recheck clock after parent lock.
 No reset of counts or generation; old generation cannot finish without current Processing claim.
 InFlight without safe independent provider receipt => OutcomeUnknown/parent TerminalFailure.
 FAKE provider durable idempotency allows later new fenced claim to reconcile same frozen key;
 callback repeat only if immutable content and age <23h from FIRST attempt.
 No automatic retry for Gmail ambiguous outcomes. Live mode not represented by this draft.

SECURITY APIs remain to implement: accept_event, claim_event, renew_claim, begin_effect,
 finish_effect, fail_effect, recover_expired, reconcile_effect, purge_sensitive_data.
 Dedicated non-login owner; fixed search_path=pg_catalog,automation; qualified identifiers;
 revoke PUBLIC execute; parameterized inputs; runtime EXECUTE only, NO direct DML/DDL.
 Functions enforce JSON allowlists, exact plan, immutable hashes, receipt->attempt success,
 callback receipt category and same-generation fences; CHECK/FK alone is insufficient.
 FAKE provider must persist its independently committed key/hash receipt in separate
 test-owned storage, NOT reuse automation.receipts as the remote-action oracle.
*/
