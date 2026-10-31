# TASK023F.3 — durable deduplication design

Date: 2026-10-02, Asia/Bangkok. Mode: read-only investigation and design approval gate.

**FINAL VERDICT: DESIGN READY FOR APPROVAL.** This approves nothing by itself. All database objects, SQL protocols, workflow changes, and tests below are proposals, not implemented or runtime-verified behavior. This report is the only project file changed for TASK023F.3. TASK023F.4 has not started.

## 1. Recommendation and evidence boundary

Use a **dedicated PostgreSQL database `n8n_cvflow_automation`, schema `automation`**, on the existing non-Odoo PostgreSQL 16 cluster, accessed through n8n's built-in Postgres node. Keep n8n's own SQLite database unchanged. Use two core tables: accepted events and per-effect work/receipts. A third, FAKE-only table models an independently committed idempotent provider for crash tests. Put each state transition inside a short, parameterized database function call; do not span a transaction across workflow nodes or HTTP.

Create a separate `n8n_cvflow_automation_test` database for integration tests, only after explicit approval. Both databases are new additive integration-owned objects, not schemas in `cvflow`, `cvflow_test`, or Odoo. The historical endpoint for the non-Odoo cluster is Windows loopback port 55432 through the existing relay; provisioning must independently verify its identity before any write. Never fall back to port 5432. A shared cluster gives database/role isolation, not independent CPU, disk, administrator, or failure domains. A separate server is unnecessary for this local fake phase; if effective privilege isolation cannot be established without touching existing applications, stop for a revised provisioning approval.

No broker, Redis, new service, community SQLite node, n8n internal database patch, or CVFlow domain change is proposed. The current 503 ingress stays in place until the implementation and actual-runtime acceptance tests pass, followed by separately approved publication.

Evidence obtained this task:

- Read PRD interview/automation use cases and idempotency requirements; Architecture sections 28–31; canonical DDL outbox and inbound webhook log; agent implementation, verification, and learning rules; the existing n8n contract and F1/F2 report; workflow exports and preparation/test scripts; dispatcher, adapter, HMAC, invitation-token, and callback code. TASK023E was not re-audited or rerun.
- Independently read installed package metadata: `D:\npm-global\node_modules\n8n\package.json` reports **2.22.6**. Its absence from this agent process's PATH does not mean it is absent from the machine.
- Observed SQLite, WAL, and SHM file metadata under `D:\n8n-data\.n8n`. Did not open database contents, credentials, encryption configuration, or execution payloads.
- Read installed 2.22.6 Data Tables and Postgres node implementation files. Findings below are source inspection, not concurrency/restart test results.
- The user reports localhost:5678 editor availability, imported guarded ingress, successful FAKE flows, and a configured test HMAC secret. Accepted as the supplied baseline; no workflow was invoked, imported, published, or modified to reconfirm it. The earlier F1/F2 runtime-absent finding is historical and is superseded by this baseline.
- Historical baseline remains TASK023E 461/461 and F1/F2 25 Node checks; **no tests executed in this design-only task**. No SQL was executed against any database.

## 2. Storage comparison

| Criterion | A. Existing n8n SQLite | B. Dedicated PostgreSQL database — chosen | C. n8n Data Tables 2.22.6 |
| --- | --- | --- | --- |
| Complexity | SQLite transactions are simple; obtaining a supported workflow transaction interface into n8n's internal store is not established. Direct file access/custom driver increases coupling | Moderate: provisioning, two core tables, small transition functions, standard Postgres nodes | Simple CRUD UI, but required uniqueness/ownership/recovery semantics are not provided as an established contract |
| Atomic uniqueness | SQLite supports primary/unique keys, but adding our key/table to the internal schema is forbidden here and no supported extension boundary was identified | PK(event_id), PK(event_id,effect_kind), unique effect key; database functions own transactions | Installed DDL creates an automatic integer row ID. User-defined eventId has no unique declaration in inspected column conversion |
| Concurrency | One writer; busy handling and shared contention with n8n internal writes. SQLite capability alone does not establish n8n workflow support | Row locks, SKIP LOCKED, unique constraints, compare-and-set ownership; must test real independent connections | Upsert is update-then-insert inside a transaction. This is not a unique business-key guarantee across all supported engines/execution paths |
| Crash/restart safety | SQLite can persist safely with appropriate journaling/sync; our acceptance/receipt transaction boundary remains unestablished | Committed WAL-backed acceptance survives process restart; expired claims recovered by polling | Rows persist internally, but persistence alone does not prove exclusive claims, conflict identity, or fenced recovery |
| Recovery | Would need custom supported queue operations and ownership protocol | Explicit lease, generation, per-effect receipts, durable next_attempt_at; no dependence on n8n execution history | Would need additional workflow protocol and atomic conditional operations with demonstrated guarantees |
| Resources | Lowest incremental storage/process overhead; contends with editor/execution DB | Reuses existing server; small additional relations/WAL and bounded connections. No measured memory estimate claimed | Low incremental overhead but shares internal limits/storage with editor |
| Ownership | Integration would share n8n-owned schema/migrations/backups | Dedicated DB, non-login owner, limited runtime roles; no CVFlow/Odoo foreign keys | n8n/project-owned data, manually editable/deletable; tied to n8n schema and lifecycle |
| Backup | Consistent SQLite backup including WAL semantics and separate encryption-key backup, coordinated with n8n | Separate logical backup and restore rehearsal; n8n configuration/key backup remains separate | Covered by n8n's internal DB backup; export alone is not a transactional acceptance backup |
| Maintenance | Highest risk of dependence on internal schema/version changes | Explicit versioned integration schema, standard SQL, narrow node surface | Easy maintenance only if guarantees suffice; not established for this requirement |
| Decision | Reject for this design: no supported acceptance transaction boundary established; do not modify internal SQLite | Recommend, subject to additive provisioning and implementation approval | Reject as the source of truth for this design; do not confuse transactional upsert with a unique eventId constraint |

Specific local evidence: `D:\npm-global\node_modules\n8n\dist\modules\data-table\data-table.service.js` lines 182–220 wraps insert/upsert in a transaction, updating matches before inserting if none. `data-table-ddl.service.js:27` adds the generated `id` primary key; `utils\sql-utils.js` converts user columns to primitive types without a business unique constraint. The unique indexes on table/column *names* are metadata constraints, not uniqueness of an outbound event ID. This is not a claim that SQLite transactions are unsafe or that a duplicate was reproduced; it is insufficient proof for the required acceptance contract. No bypass of n8n's API or unsupported index modification is proposed.

The [n8n Postgres node](https://docs.n8n.io/integrations/builtin/app-nodes/n8n-nodes-base.postgres/) supports query parameters and transactional batching. Local `Postgres\v2\actions\database\executeQuery.operation.js` and `helpers\utils.js` corroborate parameter arrays and `db.tx`. Each proposed function call is executed as a single-item transaction, and the workflow awaits transaction completion before responding. There is no assumed transaction shared across nodes.

[SQLite isolation](https://www.sqlite.org/isolation.html) documents its serialized writer behavior. A live-file copy must not substitute for a [consistent SQLite backup](https://www.sqlite.org/backup.html). The [Data Table node reference](https://docs.n8n.io/integrations/builtin/core-nodes/n8n-nodes-base.datatable/) describes CRUD/upsert; it is not evidence of our required event identity constraint.

## 3. Event identity and invitation-link rules

HMAC validation is first: exact raw bytes; `x-cvflow-timestamp`; `x-cvflow-signature`; HMAC-SHA256 of ASCII(timestamp + period) followed by body; decoded signature comparison in constant time; +/-300 seconds for this configuration, synchronized with CVFlow. Reject missing/unreadable raw bytes and unavailable secret. Limit input to 64 KiB. Do not parse/reserialize before authentication.

Then strict contract validation: reject duplicate JSON property names, unexpected fields, malformed UUIDs/empty IDs, unsupported types/actions, ambiguous casing, and invalid URL structure. Use current wire field names, normalize UUID values to lower-case canonical form, and build the following identity object internally. Never accept an attacker-supplied identity digest/object as authoritative. A future contract field requires a versioned identity review rather than being silently ignored.

| Event | Immutable meaningful identity, stored as JSONB and compared by full equality |
| --- | --- |
| InterviewApproved | contractVersion=1, eventType, InterviewId, Action=Approve, CandidateId, JobId, normalized invitation origin and exact `/` path with one `interview` fragment parameter |
| InterviewConfirmed | contractVersion=1, eventType, InterviewId, SlotId, Action=Confirm |

`eventId` is the database key, not a hash of the body. Compare the full normalized identity, not merely a collision-prone/application-computed hash. JSON property order and UUID textual case are irrelevant. Transport timestamps/signatures are excluded. For approved events only the allowed invitation `token` query value is excluded; changes to candidate, job, interview, action, origin/path, or type conflict. Allow exactly one token query parameter and no other query fields, fragment, or user-info. Enforce the configured CVFlow public-origin allowlist, with HTTP only on loopback in local testing. Do not use the supplied URL to select callback destinations.

Preserving a usable link:

1. Validate link structure and decode the current token format (base64 of interviewId:candidateId:expiry:signature) only to confirm IDs and read expiry. IDs must match the envelope; token signature syntax must be valid. The outer HMAC authenticates that CVFlow issued these bytes. n8n does not receive InterviewToken:SecretKey and does not independently verify the inner signature or promise current business eligibility.
2. First acceptance requires expiry at least five minutes beyond database UTC. Persist the exact original URL encrypted, plus expiry, transport signed-at time, and encryption key ID. The first accepted payload remains usable; it is not replaced with a reconstructed or redacted URL. Test harnesses must generate realistic synthetic tokens under a test-only key; the existing literal SYNTHETIC-NOT-A-VALID-TOKEN fixture is intentionally insufficient for this later check.
3. Equivalent retry: do not create work again. A newer-expiring authenticated URL can replace the encrypted URL only while the invitation effect is Pending/RetryableFailure, has **never frozen its request**, and the event is Accepted/RetryableFailure. Lock the event row first. Do not reset attempts or reopen TerminalFailure/Completed. An old but structurally valid expired duplicate can still acknowledge the existing identity; it cannot overwrite a useful link. Missing/malformed links still fail validation.
4. At begin-effect, decrypt and recheck expiry with a 60-second delivery margin, freeze the exact request representation/digest and link version atomically with effect intent. Once frozen, a retry uses the same request. Never change a potentially sent message underneath a stable provider key.
5. If the link expires while queued or before an unsent retry, stop with `INVITATION_LINK_EXPIRED`; do not send an unusable invitation. The current contract has no refresh endpoint. Operator-assisted generation/redelivery must be separately designed/authorized if needed. A first-acceptance freshness check cannot guarantee indefinite future validity or stop CVFlow cancellation after acceptance.

Storage of an encrypted link is a new sensitive-data boundary requiring approval. Proposed encryption is AES-256-GCM with a fresh nonce, key ID, authentication tag, and AAD binding eventId + contract version; use Node's built-in crypto, with a dedicated key outside workflows/database backups. Keep the existing webhook secret separate. No key is generated or configured in this task.

## 4. Exact proposed data model

SQL below is design text only, not a migration to execute. No extensions required. Normal logged tables; no cross-database foreign keys. Database and schema/roles are provisioned separately by the approved owner. Proposed tables in **each new database**:

```sql
CREATE TABLE automation.events (
  event_id uuid PRIMARY KEY,
  event_type text NOT NULL CHECK (event_type IN ('InterviewApproved','InterviewConfirmed')),
  contract_version smallint NOT NULL DEFAULT 1 CHECK (contract_version = 1),
  identity jsonb NOT NULL CHECK (jsonb_typeof(identity) = 'object'),
  status text NOT NULL DEFAULT 'Accepted' CHECK (status IN
    ('Accepted','Processing','Completed','RetryableFailure','TerminalFailure')),
  attempt_count integer NOT NULL DEFAULT 0 CHECK (attempt_count >= 0),
  max_attempts integer NOT NULL DEFAULT 5 CHECK (max_attempts BETWEEN 1 AND 20),
  next_attempt_at timestamptz,
  claim_token uuid,
  lease_until timestamptz,
  invitation_cipher jsonb,
  invitation_expires_at timestamptz,
  invitation_signed_at bigint,
  accepted_at timestamptz NOT NULL DEFAULT clock_timestamp(),
  updated_at timestamptz NOT NULL DEFAULT clock_timestamp(),
  finished_at timestamptz,
  last_error_code varchar(80),
  CHECK (attempt_count <= max_attempts),
  CHECK ((status = 'Processing') = (claim_token IS NOT NULL AND lease_until IS NOT NULL)),
  CHECK (status = 'Processing' OR (claim_token IS NULL AND lease_until IS NULL)),
  CHECK ((status IN ('Accepted','RetryableFailure')) = (next_attempt_at IS NOT NULL)),
  CHECK ((status IN ('Completed','TerminalFailure')) = (finished_at IS NOT NULL))
);

CREATE TABLE automation.effects (
  event_id uuid NOT NULL REFERENCES automation.events(event_id),
  effect_kind text NOT NULL CHECK (effect_kind IN
    ('InvitationEmail','CalendarCreate','ConfirmationEmail','CalendarCallback')),
  ordinal smallint NOT NULL CHECK (ordinal BETWEEN 1 AND 3),
  effect_key text NOT NULL UNIQUE,
  status text NOT NULL DEFAULT 'Pending' CHECK (status IN
    ('Pending','InFlight','Completed','RetryableFailure','TerminalFailure','OutcomeUnknown')),
  attempt_count integer NOT NULL DEFAULT 0 CHECK (attempt_count BETWEEN 0 AND 5),
  claim_token uuid,
  claim_generation integer,
  request_data jsonb,
  request_sha256 bytea CHECK (request_sha256 IS NULL OR octet_length(request_sha256) = 32),
  receipt jsonb,
  first_attempt_at timestamptz,
  completed_at timestamptz,
  last_error_code varchar(80),
  PRIMARY KEY (event_id,effect_kind),
  UNIQUE (event_id,ordinal),
  CHECK (status <> 'InFlight' OR
    (claim_token IS NOT NULL AND claim_generation IS NOT NULL AND request_sha256 IS NOT NULL)),
  CHECK (status <> 'Completed' OR completed_at IS NOT NULL)
);

-- FAKE phase only: a separate commit models a provider's durable action.
-- Deliberately no FK: the provider receipt is independent of orchestration rows.
CREATE TABLE automation.fake_provider_receipts (
  effect_key text PRIMARY KEY,
  request_sha256 bytea NOT NULL CHECK (octet_length(request_sha256) = 32),
  response jsonb NOT NULL,
  committed_at timestamptz NOT NULL DEFAULT clock_timestamp()
);

CREATE INDEX events_due ON automation.events(next_attempt_at,accepted_at,event_id)
  WHERE status IN ('Accepted','RetryableFailure');
CREATE INDEX events_expired ON automation.events(lease_until,event_id)
  WHERE status = 'Processing';
CREATE INDEX events_finished ON automation.events(finished_at,event_id)
  WHERE status IN ('Completed','TerminalFailure');
```

Insert functions explicitly set next_attempt_at=database UTC for Accepted; defaults alone do not produce a valid event row. Effect rows are inserted in the **same acceptance transaction**, using only these plans:

- Approved: InvitationEmail ordinal 1.
- Confirmed: CalendarCreate ordinal 1, ConfirmationEmail ordinal 2, CalendarCallback ordinal 3. Confirmation uses persisted calendar receipt; callback uses that same metadata. A failure later never reruns a Completed earlier effect.

Effect key is `cvflow:v1:<eventId>:<effect_kind>`. This is independent of attempts, timestamp, execution ID, and n8n restarts. `request_data` contains a frozen provider request, with any bearer link encrypted using the same envelope format; callback raw JSON is frozen once produced. `receipt` contains allowlisted provider/fake identifiers, result category, and necessary calendar metadata, never full HTTP dumps or authorization headers. For FAKE responses record sent=false/created=false explicitly.

Functions enforce invariants beyond SQL CHECKs: valid type-specific identities, allowed effect plan, exact required effect count, immutable request once started, valid claim, state transitions, encryption envelope format/size, matching identity and link metadata. Runtime roles have no direct DML, so callers cannot insert incomplete plans or mark an event Completed without all expected effect receipts. Return only necessary fields; errors use safe categorical codes.

Proposed function surface (names/signatures are an implementation contract, bodies still to be implemented/tested):

| Function | Transaction responsibility |
| --- | --- |
| accept_event(event_id uuid, event_type text, identity jsonb, invitation_cipher jsonb, expires_at timestamptz, signed_at bigint) | Validate normalized inputs; atomic insert/compare; insert effect plan on first acceptance; optional safe link refresh; return Accepted/Duplicate/Conflict/Invalid |
| claim_event(worker_token uuid) | One due eligible event; increment persisted generation; set Processing/lease; return claimed event |
| renew_claim(event_id uuid, token uuid, generation integer) | Extend only still-live matching claim; never revive an expired lease |
| begin_effect(event_id uuid, token uuid, generation integer, kind text, request_data jsonb, request_hash bytea) | Parent row lock; dependency/lease/attempt validation; freeze request; persist InFlight before provider action |
| finish_effect(event_id uuid, token uuid, generation integer, kind text, receipt jsonb) | Match current event and effect claim; persist validated receipt/Completed; complete parent if full plan done |
| fail_effect(event_id uuid, token uuid, generation integer, kind text, classification text) | Fenced transition; safe retry, terminal failure, or OutcomeUnknown; update event schedule/status |
| recover_expired(batch_size integer) | Bounded SKIP LOCKED scan; preserve attempts and completed effects; recover safe work or quarantine ambiguity |
| fake_apply(event_id uuid, token uuid, generation integer, kind text, request_hash bytea) | FAKE-only provider transaction; require live claim/intent; insert-or-compare stable receipt; return deterministic result |
| purge_sensitive_data(batch_size integer) | Approved retention policy only; never remove event/effect identity tombstones |

No arbitrary table/schema identifier comes from a webhook. Functions use fully qualified names, a fixed safe search_path, and validated parameters. Privileged SECURITY DEFINER functions would be owned by the dedicated non-login owner; revoke default PUBLIC execute, grant only the narrowly required functions to each runtime role. The fake function's execute privilege is not part of a future live role. This is an explicit proposed permission change restricted to the new databases, not an action performed now.

## 5. Atomic acceptance protocol

Use a single Postgres node transaction calling `accept_event`. It must finish COMMIT before the Respond to Webhook node can emit 200. `fsync=on`, normal logged tables, and `synchronous_commit=on` are prerequisites; verify them without silently changing server settings. Disk/hardware reliability and backup loss are separate limits. [PostgreSQL WAL settings](https://www.postgresql.org/docs/16/runtime-config-wal.html) describe these durability controls.

Function algorithm, READ COMMITTED, one connection/transaction:

```text
Validate all normalized fields; take database clock, never trust a supplied next-at/state.
INSERT event with next_attempt_at = database time
  ON CONFLICT (event_id) DO NOTHING
  RETURNING event_id;
If inserted:
    require currently usable approval link, if applicable;
    -- Failure here must RAISE a fixed validation SQLSTATE/error code,
    -- rolling back the inserted row; never return Invalid after a write.
    INSERT exactly the required effect rows;
    return Accepted (not to the HTTP client until transaction commit).
Else:
    SELECT event WHERE event_id = input FOR UPDATE;
    -- This is a SECOND statement inside a VOLATILE PL/pgSQL function,
    -- using a fresh READ COMMITTED command snapshot after conflict waiting.
    compare contract_version, event_type, and full identity JSONB;
    mismatch -> return Conflict without changing accepted work;
    equivalent -> optionally refresh a never-frozen approval link under the rules above;
    return Duplicate, regardless of current event state. Do not insert effects/reset work.
```

The primary key arbitrates concurrent first acceptance. There is no check-then-insert race and no same-statement CTE fallback read that assumes it can see a just-committed conflicting row from an older snapshot. No normal operation deletes event keys, so the conflict winner remains readable. If a supposedly conflicting row cannot be read, fail the transaction/503 rather than invent acceptance. A concurrent acceptance rollback lets the other contender become the first insertion. All Invalid outcomes returned normally occur before writes; post-insert validation failure raises a dedicated fixed error code, rolls back the entire node transaction, and only then maps to HTTP 400. Unknown database errors remain 503. Details follow PostgreSQL [ON CONFLICT](https://www.postgresql.org/docs/16/sql-insert.html) and [READ COMMITTED snapshots](https://www.postgresql.org/docs/16/transaction-iso.html); real tests are still required.

| Outcome | HTTP behavior |
| --- | --- |
| Accepted or equivalent Duplicate, commit confirmed | Exactly 200; accepted=true; include safe event ID/status if useful |
| Same ID, conflicting meaningful identity | 409 IDEMPOTENCY_CONFLICT; never alter existing work |
| Invalid HMAC/time | 401, zero ledger work |
| Invalid/unsupported contract or unusable first link | 400, zero accepted work |
| Store unavailable, lock timeout, SQL error, missing crypto/key, uncertain commit response | 503, never 200. A later retry resolves uncertain commit by the stable ID |

A duplicate of TerminalFailure returns 200 because acceptance already happened; it does not mean the effects succeeded. After first 200, n8n owns execution/recovery; CVFlow's outbox will not retry business execution. Terminal failures must therefore remain visible for operator review. No unsupported status callback is invented.

Do not use n8n's immediate webhook acknowledgment. Explicitly route each result/error to Respond to Webhook with a status. Handle empty/malformed DB results as 503, preserve an output item on failure, and test that no skipped branch/workflow-ending fallback yields an automatic 200. No generic Continue On Fail branch may flow into success. A notification/Execute Workflow call after response may reduce latency later, but is not the source of recoverability.

## 6. Execution, claiming, fencing, and recovery

States: Accepted -> Processing -> Completed; Processing -> RetryableFailure -> Processing; exhausted/permanent/ambiguous work -> TerminalFailure. Completed and TerminalFailure never reopen through ingress. OutcomeUnknown is an effect state that forces parent TerminalFailure with RECONCILIATION_REQUIRED, not automatic resending.

Suggested local defaults, proposed for approval: poll every 5 seconds, one event per claim, 5 total event claims, 5-minute lease, effect call timeout 30 seconds, require at least 60 seconds of lease before starting an effect, recovery on each poll in batches of 20. Claiming a crashed execution still consumes one attempt. Database time controls all due/lease decisions. These values belong to the integration database functions/versioned configuration, so concurrent workflows cannot disagree about them.

Atomic claim core, inside the function/short transaction (illustrative SQL; not run):

```sql
WITH candidate AS (
  SELECT event_id FROM automation.events
  WHERE status IN ('Accepted','RetryableFailure')
    AND next_attempt_at <= clock_timestamp()
    AND attempt_count < max_attempts
    AND event_type IN ('InterviewApproved','InterviewConfirmed')
  ORDER BY next_attempt_at, accepted_at, event_id
  LIMIT 1 FOR UPDATE SKIP LOCKED
)
UPDATE automation.events e
SET status = 'Processing',
    attempt_count = e.attempt_count + 1,
    claim_token = $1::uuid,
    lease_until = clock_timestamp() + interval '5 minutes',
    next_attempt_at = NULL,
    updated_at = clock_timestamp()
FROM candidate c WHERE e.event_id = c.event_id
RETURNING e.*;
```

Generate a fresh random token for each attempted claim. Treat returned attempt_count as the generation; do not derive it from n8n execution counters. [SKIP LOCKED](https://www.postgresql.org/docs/16/sql-select.html) is suitable here for competing queue consumers; it is not a general consistent read.

Every mutation (`renew`, `begin`, `finish`, `fail`) locks the parent event first, then the effect, in that order. After obtaining the lock, capture current database time and require all of: status Processing, matching eventId + claim_token + generation, lease_until > current time. No long transaction crosses HTTP. Refreshing a lease uses the same predicate. A zero-row/failed ownership check means **stop this execution**; it cannot mark success, change schedules, or start another effect.

Begin-effect persists its InFlight intent, request hash/body, current claim generation/token, first_attempt_at if absent, and incremented effect attempt count **before** invoking an action. It checks the event's allowed plan and completed predecessors. Completed effects return their stored receipt without invoking providers. A partial retry skips them. Renewal precedes begin when less than 60 seconds remain. If renewal fails or storage is lost before intent commit, no action is allowed. The predicate only protects our database; it does not magically fence a remote Google request paused between validation and network transmission.

Receipt/finalization transaction requires the same live parent claim and exact matching effect intent/hash. It marks the effect Completed and stores a bounded receipt. If every required effect in the expected plan is Completed, mark the event Completed, clear claim/lease/due time, set finished_at, and delete the no-longer-needed encrypted invitation URL. Otherwise keep the lease for the next effect. Do not equate an effect row merely existing with completion.

Retry delay after generation n is `min(900, 10 * 2^(n-1))` seconds (10,20,40,80 before claim 5); a valid provider Retry-After may lengthen it up to 900 seconds. Set the due timestamp once under the failed claim; duplicates cannot bring it forward. Classify 429/5xx/timeouts as retry candidates only where the effect is safely repeatable or a definitive no-action result is established. Schema/auth/payload errors are terminal; potentially completed non-idempotent calls are OutcomeUnknown. Built-in n8n node retries must be disabled for these effects; otherwise they bypass persisted attempt accounting.

Recovery on each scheduled tick:

1. Lock expired Processing events with SKIP LOCKED. Recheck lease after acquiring the lock; ignore still-live renewals.
2. Never reset/increment attempts in recovery; never undo Completed effects. If all expected effects are already Completed, finalize the parent without another action/claim.
3. If an InFlight effect is FAKE, recover through its independent receipt/key. If it is the supported callback and within its retry deadline, reissue the same semantic body safely. For future non-idempotent effects without conclusive reconciliation, set OutcomeUnknown/TerminalFailure.
4. If safely retryable work remains and attempts are below max, set RetryableFailure, clear owner/lease, schedule bounded backoff. Otherwise TerminalFailure/RETRY_EXHAUSTED; preserve any ambiguous/completed evidence. No claim 6.
5. The next scheduled run starts this same scan after n8n restart. No timer, running workflow, static data, or execution record is authoritative. Overlapping pollers are safe by DB arbitration; they are not necessary for local throughput.

The processor Schedule Trigger must later be published for automatic polling; importing an inactive schedule will not recover work. That publication is an explicit later operation. The combined poll/recovery design needs no separate daemon or in-memory retry queue.

## 7. Per-effect guarantees and external crash window

**Durable acceptance is not exactly-once external delivery.** Timeline: persist intent -> provider succeeds -> n8n crashes before receipt commit. The new worker sees InFlight without a completion receipt. Blind resend may duplicate; blind completion may lose work. An expired lease cannot tell which occurred.

FAKE phase: `fake_apply` is a separate transaction from `finish_effect`. Under the current claim it inserts a fake receipt keyed by effect_key, or returns the existing matching receipt; conflicting request hashes fail. It commits a deterministic fake Gmail/calendar response with sent=false/created=false. A crash after fake_apply but before finish is recovered using that row. Duplicate/concurrent calls create one simulated provider action. Stale callers cannot modify orchestration rows; a fake_apply that starts after claim expiry fails its parent check. The independent receipt makes the crash test meaningful, while sharing a database is still a simulation of a provider with durable idempotency—not evidence about Gmail or Calendar.

Future live constraints, outside this approval:

- **Gmail:** the [send API](https://developers.google.com/workspace/gmail/api/reference/rest/v1/users.messages/send) does not document a general idempotency-key parameter. A deterministic MIME Message-ID or a sent-mail search alone is not proof that a send did not occur. An uncertain send must stop for reconciliation; do not automatically resend. Exactly-once mail delivery is not promised.
- **Calendar:** a future integration may use a deterministic provider-supported event ID and reconcile by that ID and expected metadata, subject to the provider's documented constraints and actual tests. This is not implemented or sufficient merely because the local ledger has a key. Conference creation and guest notifications require their own review. Consult the [Calendar event insert contract](https://developers.google.com/workspace/calendar/api/v3/reference/events/insert) before live design approval.
- **Callback:** stable `EventId = n8n-calendar:<outbound-eventId>` and immutable EventType/InterviewId/SlotId/CalendarEventId/MeetingUrl. Persist that body once, serialize once per request, sign those exact bytes with a fresh timestamp, POST only to `/api/webhooks/n8n/interview-events`. Same content returns 200 while CVFlow's inbound dedup record exists; changed content returns 409 and is terminal. No InvitationSent callback. Retry deadline is **23 hours from the first callback attempt**, below the current 24-hour inbound retention, allowing margin for cleanup/clock drift; ordinary five-attempt retries finish much sooner. After that deadline, require review rather than assuming the inbound key still exists. Unknown/invalid interview or cancelled-state rejection stops this effect and preserves earlier fake successes.

Fencing stops stale local writes. It cannot prevent every stale external network action unless the provider participates in idempotency/fencing. Freezing requests before intent and never automatically retrying OutcomeUnknown avoid pretending a lease solves that problem.

## 8. Proposed n8n topology and CVFlow boundary

```mermaid
flowchart TD
  O[CVFlow InterviewOutbox] --> H[Signed POST]
  H --> V[n8n raw-body HMAC and strict validation]
  V --> A[Postgres atomic accept event and effect plan]
  A --> C{Commit confirmed?}
  C -->|accepted or equivalent duplicate| OK[Explicit HTTP 200]
  C -->|conflict| CON[HTTP 409]
  C -->|store or commit uncertain| ERR[HTTP 503]
  P[Scheduled poll after restart] --> R[Recover expired claims]
  R --> Q[Atomic claim]
  Q --> B[Fenced begin next effect]
  B --> F[FAKE provider receipt or isolated callback]
  F --> S[Fenced receipt and completion]
  S --> N{Remaining effects?}
  N -->|yes| B
  N -->|no| DONE[Completed]
```

This diagram describes the proposed end state. Current guarded ingress remains 503 and has not been rewired. After approval, modify the generator and exports together: split validation output from guarded response, add Postgres acceptance with exhaustive response routing; add one processor/recovery workflow; adapt the two FAKE business branches to execute accepted input and return receipts. Keep their current manual synthetic demonstrations separate. No live provider node or credential is needed. Failure handling is persisted through functions, not only n8n's Error Trigger.

The current confirmation payload contains IDs/action, not candidate email or slot start/end. FAKE steps may use reserved synthetic values. Filling real recipients/times and the candidate-facing invitation page remains a later contract/UI design, not a reason to reach directly into CVFlow tables with the automation role.

CVFlow's `N8n:IsEnabled` gates both dispatch and callbacks. Keep the real application disabled. An approved later test host must remove InterviewOutboxDispatcherWorker and unrelated hosted services while enabling only the callback controller with synthetic data/test secrets. An in-process WebApplicationFactory/TestServer alone is not accessible to n8n over TCP. A loopback listening isolated host, with a distinct test port and dedicated existing `cvflow_test` fixtures, is needed to test the actual callback. No schema change is required on the CVFlow side.

## 9. Security, ownership, retention, and backup

Roles proposed per new database: non-login owner; restricted ingress login (accept function only); processor login (claim/renew/begin/finish/fail/recover and FAKE apply only in fake deployment). Exact proposed role names are `n8n_cvflow_automation_owner`, `n8n_cvflow_automation_ingress`, `n8n_cvflow_automation_processor`, and the separate test equivalents `n8n_cvflow_automation_test_owner`, `n8n_cvflow_automation_test_ingress`, `n8n_cvflow_automation_test_processor`. Test runtime roles receive no rights in the non-test automation database. Owner/migrator credential never enters n8n. New databases revoke default public schema creation/database access/function execution as appropriate **only within those new databases**. Audit effective rights: no role membership or usable table privileges in CVFlow/Odoo; PUBLIC privileges must be considered, not assumed absent. No FDW/dblink/cross-database reads. If existing PUBLIC grants prevent the required boundary, report it for separate approval, not alter existing permissions silently.

Use n8n's existing credential mechanism for the new DB logins; secrets stay out of workflow JSON, SQL text, fixtures, logs, reports, and command arguments. Use parameter arrays, not string-built SQL. Pin database name/host; verify identity at setup; never auto-fallback. The existing HMAC test secret is neither read nor changed by this task. Proposed additional link-encryption key is private configuration with a separately approved backup/rotation procedure.

Trust assumptions: CVFlow webhook signing authority is trusted to issue business-authorized events; workflow editors, n8n host administrators, database owners, and secret custodians are trusted. HMAC verification in n8n does not protect against an administrator bypassing that node. Function validation protects malformed parameters and state transitions but is not independent cryptographic authentication of the sender. Limit database and workflow administration accordingly. Transport/secret-store hardening for any remote deployment requires separate review.

Retention proposal:

- Keep nonterminal work and unresolved OutcomeUnknown evidence until resolved; never age it into apparent success.
- Remove encrypted invitation delivery content immediately after successful invitation receipt where no remaining step needs it, or at terminal event finalization. This also means clearing the encrypted copy from the effect request after its receipt is committed; retain its digest and key identity. A failed unsent terminal invitation needs new authorized input before manual retry.
- Keep full nonsecret receipts/frozen callback content for 30 days after finish; then reduce to minimal event identity, effect key, request hash, status, timestamps, and provider ID needed to prevent replay.
- Keep minimal event/effect **tombstones indefinitely in this initial local design**. No ingress key deletion job. A finite retention period would let an old event with a fresh signature become new again, since the contract has no immutable event-issued-at cutoff. Any finite tombstone purge requires an explicit replay-horizon contract change and separate approval. Growth/privacy tradeoff is listed as a risk.
- The hourly CVFlow 24-hour inbound cleanup stays unchanged and must not be copied to this outbound ledger.

Backup: back up the integration database independently of n8n's internal SQLite and separately back up the n8n credential encryption key and link-encryption key. Use consistent tools, restrict/encrypt backup storage, and test restore into isolated names. Daily logical backup is a proposed local starting policy with nonzero RPO, not protection for every acknowledged event against disk loss. Losing ledger rows after a backup restore can cause a replay or lose accepted work after CVFlow stopped retrying. Therefore restores must keep ingress/processor/dispatcher disabled until reconciliation of acceptance and provider receipts is complete. Zero acknowledged-event loss across media failure requires a stronger WAL/backup/replication design; no such service/configuration change is included now.

## 10. Executable acceptance-test design — all NOT RUN

Implement later in the existing xUnit/Npgsql test tooling plus actual local n8n HTTP/workflow tests. Use independent connections per actor, barriers/latches at explicit fault points, fresh reads for durable assertions, and known clean data in the separately approved integration test DB. Never execute migrations from test startup or recreate databases. Schema is provisioned once after approval. Fault injection belongs only to a test harness/test deployment; do not add production kill-switch parameters to exposed functions.

For workflow tests, record n8n version, imported workflow IDs, explicit HTTP status/body, DB state from a fresh connection, effect count, and callback state. Disable automatic HTTP/node retries so counts are meaningful. Actual restart tests terminate/restart only the dedicated test n8n process after explicit operational approval, not a user's shared instance. The existing fake test scripts do not count as these tests.

| # | Executable arrange/action | Required assertions |
| --- | --- | --- |
| 1 First acceptance | Signed supported event -> ingress; observe commit before releasing response | 200 only after one event and full allowed effect plan committed; no effect before acceptance |
| 2 Sequential retry | Same ID/identity twice, new timestamp/signature and regenerated valid invitation token | Both 200; one event/plan; attempts unchanged; link refresh only before request freeze; one eventual fake receipt |
| 3 Concurrent retry | 20 independent HTTP senders/DB transactions synchronize before acceptance | One first acceptance, all equivalent duplicates 200, one row per key/effect; no unique errors turned into success without comparison |
| 4 Conflicting identity | Same ID with different type/interview/candidate/job/slot/action/origin; also race two conflicting first inputs | Exactly one accepted identity; other valid conflict 409; original work untouched. Malformed payload is 400 |
| 5 Crash before commit | Hold transaction after event/effect inserts, kill that test connection before commit | No committed event/effects, no observed 200; retry accepts once |
| 6 Crash after acceptance | Commit acceptance, pause processor, lose HTTP response/kill test n8n | Ledger intact; retry returns duplicate 200; after restart processor completes once |
| 7 Worker crash | Crash after begin-effect and separately after fake_apply commit before finish_effect | First case safely retried; second reuses provider receipt; one fake action, no duplicated Completed effects |
| 8 Expired lease | Crash claim owner; wait short test lease under test-only configuration; recovery scan | Recovered due work/terminal exhaustion as specified; attempts not reset; live lease untouched |
| 9 Stale fencing | Claim A expires; B claims new token/generation; release paused A's renew/begin/finish/fail | All A mutations rejected; B's state/receipt unchanged. Test lease expiration even without B claiming |
| 10 Exhaustion | Definitively retryable fake failure on every claim, with persisted due times | Five claims maximum, correct increasing delay, no early claim or sixth call, TerminalFailure; redelivery does not reset |
| 11 n8n restart | Persist Accepted, RetryableFailure, and partially Completed work, then restart dedicated instance | Poll/recovery resumes from DB despite lost n8n execution history; earlier receipts never repeated |
| 12 Store failure | Use test-only unavailable endpoint/connection fault and lost commit acknowledgment | No 200 without confirmed commit; zero provider calls before intent commit; ambiguous committed acceptance resolved by retry |
| 13 Fake Gmail dedup | Duplicate approved input and crash at fake Gmail receipt boundary | Exactly one InvitationEmail fake_provider_receipt, sent=false, none for unsupported invitation callback |
| 14 Fake Calendar dedup | Duplicate confirmed input; crash after calendar receipt, then during confirmation | One calendar and one confirmation receipt each; stable IDs/meeting URL; completed calendar not recreated |
| 15 Callback duplicate | Against isolated real CVFlow controller/PG fixture, drop response after commit; resend fresh HMAC | Same immutable callback -> 200 and one inbound log entry/metadata result; changed content -> 409. Beyond retry deadline, processor refuses automatic retry |
| 16 No production effects | Inspect workflow node allowlist/credentials/targets, isolated API host worker registrations, and effective DB role rights | No Gmail/Calendar/OAuth node, no production API target/dispatcher, no CVFlow/Odoo write permission, only fake receipts and synthetic callback metadata |
| 17 Strict authentication | Tampered bytes/time, stale/future time, malformed/duplicate JSON keys, unavailable raw bytes/key | Correct 401/400/503; zero accepted rows and effect actions; no default n8n 200 on errors/empty outputs |
| 18 Link usability | Regenerate token, race link refresh with begin-effect; queue until token expires | Frozen request immutable; no expired link delivered; candidate/interview binding checked; no bearer URL in logs/DB plaintext |
| 19 Partial completion | Calendar and confirmation complete, callback fails definitively | Only callback retried; exhausted event remains visible, previous receipts preserved |
| 20 Ambiguous provider | Fake non-idempotent test double records success then loses response; no lookup guarantee | OutcomeUnknown + TerminalFailure; no automatic resend and no claim of exactly-once |
| 21 Backup/restore and purge | Restore approved test backup to isolated target; run proposed redaction | Retained IDs still deduplicate; restore does not auto-enable processing; key mismatch fails closed; tombstones survive purge |
| 22 Transaction boundary | Force effect-plan insert failure and COMMIT failure; inspect actual n8n Postgres/Respond behavior | All-or-nothing acceptance; explicit 503; no response based on a pre-COMMIT result |

A read-only design review cannot establish these guarantees. Implementation closure requires actual PostgreSQL concurrency/fault tests and n8n restart tests, not a matching test count or VM mock.

## 11. Minimal migration, rollout, rollback, and required approvals

Proposed migration: a separately versioned integration-owned SQL artifact, e.g. `integrations/n8n/storage/001_acceptance_ledger.sql`, applied by an approved owner only to the two named new databases. It creates the two core tables, fake-only table, indexes and validated transition functions, then establishes narrowly scoped grants. Preflight checks exact database/server identity, PostgreSQL version, durability settings, and empty intended schema; abort on mismatches. Do not use broad IF NOT EXISTS to conceal an incompatible existing schema. Maintain a migration checksum/version record through the chosen deployment procedure; no n8n internal migration registration and no EF/CVFlow migration.

Minimum rollout sequence after authorization: provision isolated test storage/roles -> implement and SQL-test transitions -> implement fake receipts/fault tests -> adapt exports/generator -> import into isolated n8n -> test explicit responses and processor/restart behavior -> isolated callback E2E -> review evidence -> separately approve guarded-ingress replacement/publication. Keep the normal CVFlow dispatcher disabled throughout this fake phase. Integration design changes need an approved architecture addendum; **canonical CVFlow DDL does not change** because these are integration-owned objects.

Rollback after a future deployment: disable the integration processor and durable ingress publication; restore/import the known 503 guard; verify no new 200 and no claims; keep dispatcher disabled; allow bounded in-flight requests to resolve or expire; preserve all accepted records/receipts and keys for reconciliation. Do not drop the ledger, reset attempts, roll back to an old ledger snapshot, or replay accepted IDs as new. An older workflow version must fail closed on incompatible contract/schema version. A later destructive removal of unused databases/roles requires its own explicit authorization and backup decision. Technical rollback cannot unsend mail or erase provider actions.

**Exact approvals needed for a later implementation task:**

1. Approve option B, the event/effect state protocol, strict identity rules, link persistence/encryption/expiry policy, callback retry deadline, retry defaults, and indefinite minimal tombstones. Approve an integration architecture addendum; no canonical CVFlow DDL modification.
2. Authorize creating only `n8n_cvflow_automation` and `n8n_cvflow_automation_test` on the verified existing non-Odoo cluster, schema automation and the named objects/functions/indexes, non-login owner and restricted ingress/processor roles, and grants/revocations scoped to those new DBs. No existing PostgreSQL permission/configuration/networking change is bundled into this approval. Provisioning stops if existing connectivity/authentication cannot support it.
3. Authorize privately supplying/storing those new DB credentials and a dedicated invitation encryption key in the approved local n8n runtime/secret mechanism. No HMAC secret rotation, OAuth, or blanket module/environment access change is requested.
4. Authorize the scoped code/workflow/test implementation, additive migration artifact, isolated callback test host, and synthetic test data operations in the designated test databases. No production dispatcher enablement.
5. Separately authorize imports/publication of **test-only** ingress/processor workflows and restart/fault injection of a dedicated n8n test instance, with approved backup handling. Existing imported guarded ingress is left untouched until its replacement passes tests and receives publication approval.

The attachment explicitly requires a design approval gate and forbids implementation, database creation/migrations, credential changes, workflow publication, and TASK023F.4 now. These approvals are listed for review; none were inferred from permission to write this report.

Estimated scope, not a delivery commitment: 1 integration migration plus provisioning notes; approximately 9 short database transition/maintenance functions; 1 generator update and roughly 4–5 workflow artifacts; fake provider and fault-injection fixtures; one isolated callback host/test arrangement; real SQL and n8n tests covering the 22 cases above; setup/operations report. Rough engineering estimate **4–7 focused days**, including concurrency/restart/debugging and review, assuming existing connectivity and no installation/network changes. OAuth/live providers, candidate UI, recipient/time enrichment, automatic token refresh, and high-availability/zero-RPO operations are excluded.

## 12. Remaining risks and decision

- Database guarantees are well-supported primitives, but this implementation is unbuilt and untested. Parameter handling, error routing, binary/raw-body handling, and actual n8n node transaction completion must pass tests on 2.22.6.
- Acknowledgment transfers responsibility to n8n; terminal failure monitoring/manual remediation must exist because there is no failure-status callback today. Use safe database status inspection initially, not invented CVFlow business events.
- Provider success without a durable receipt remains ambiguous for Gmail; eventual duplicates cannot be ruled out by this ledger alone. No live exactly-once claim.
- Link expiry/cancellation after acceptance cannot be solved indefinitely by storing a URL. No existing refresh contract or execution-time eligibility endpoint is assumed.
- Same-cluster operation shares resource and administrator risks. Current relay availability, role permissions, backup destinations, and durability settings require provisioning preflight, not undocumented changes.
- Restoration to an older ledger loses dedup knowledge. Indefinite tombstones consume storage and retain identifiers; finite retention requires an agreed replay horizon.
- Different eventIds referring to the same interview are different events under this contract. This proposal deduplicates deliveries of an event, not unauthorized creation of new event IDs or arbitrary cross-event business actions. CVFlow's existing approval/booking invariants remain responsible for legitimate event creation.
- No data exists to benchmark throughput or storage growth; start with bounded single-event claims and measure after the fake tests, not speculative infrastructure expansion.

AGENT LEARNINGS APPLIED: LEARN-001/002/006 keep static design and future tests distinct from runtime proof. LEARN-007 requires known isolated data, LEARN-008 fresh reads for durable assertions, and LEARN-009 independent contexts/connections for concurrent actors. No new learning entry is proposed; AGENT_LEARNINGS.md is unchanged.

**DESIGN READY FOR APPROVAL.** Only this report was produced. Guarded ingress remains unchanged; no database, role, secret, workflow publication, dispatcher, Google integration, or networking operation was performed. Stop before TASK023F.4.
