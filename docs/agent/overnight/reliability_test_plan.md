# Reliability verification matrix — future execution only

Verdict: COMPLETE PREPARATION; all PostgreSQL/WSL/n8n/provider tests NOT RUN.
Every case below names independent actors, persisted-state oracle and provider-count expectation. No mock proves unique constraints, locking, durability, privileges or isolation.
Use only a separately approved automation test database and isolated callback host, fake data/test-only secrets, real independent DB connections and controlled failure barriers. Never run against CVFlow production or Odoo. Disable unrelated hosted services/real dispatcher and live provider nodes. Exact event/callback contracts are in durable_ledger_design.md.

Notifications are proposed local sanitized operator audit categories, not new wire callback types. Current contract supports only InterviewCalendarCreated; no automatic email/notification channel is approved. 'One logical notification' requires its own durable effect if later implemented; logs may repeat categorically.

Evidence DB means real PostgreSQL16 independent connections/transactions and fresh untracked readers after Act, exact SQL row counts, constraints, committed receipt contents and fake store operation counts. HTTP means approved isolated host/raw signatures/status captures without secrets; durability means independent process restart plus reread. Time advances are deterministic barriers/controlled test clock where supported; do not rely on sleep races. Each case requires control cleanup and independent no-side-effect audit. Model tests are separate illustrative evidence only.

## R01 — L01,L04

- Initial state: Accepted E, one effect plan.
- Input: Same E/normalized identity with fresh timestamp.
- Worker arrangement: Two requests, separate connections.
- Failure injection: Lost first response.
- Expected SQL transaction effect: Conflict branch reads winner after wait; no insert.
- Expected persisted state: One E and original plan.
- Expected fake provider invocation count: 0 before polling. Distinguish invocations from applied logical effects; do not conflate HTTP retries with duplicate effects.
- Expected receipt: None yet.
- Expected notification: No completion notification.
- Prohibited side effects: real email/calendar, production/schema/role changes, plaintext secret output, unsupported callbacks, unrelated-process termination, blind ambiguous retry.
- Evidence required: real DB transaction/constraint/lock observations with fresh contexts; isolated HTTP for ingress/callback; independent fake provider durable oracle and controlled restart/failure barriers where relevant. NOT RUN.

## R02 — L03

- Initial state: Accepted confirmed E/SlotId A.
- Input: E with SlotId B.
- Worker arrangement: Two independent requests.
- Failure injection: Changed identity.
- Expected SQL transaction effect: Compare locked winner;409; no mutation.
- Expected persisted state: Original SlotId/plan/counts unchanged.
- Expected fake provider invocation count: 0. Distinguish invocations from applied logical effects; do not conflate HTTP retries with duplicate effects.
- Expected receipt: None.
- Expected notification: Conflict category only.
- Prohibited side effects: real email/calendar, production/schema/role changes, plaintext secret output, unsupported callbacks, unrelated-process termination, blind ambiguous retry.
- Evidence required: real DB transaction/constraint/lock observations with fresh contexts; isolated HTTP for ingress/callback; independent fake provider durable oracle and controlled restart/failure barriers where relevant. NOT RUN.

## R03 — L02

- Initial state: Empty ledger.
- Input: Tampered raw bytes/signature.
- Worker arrangement: One ingress request.
- Failure injection: Invalid HMAC.
- Expected SQL transaction effect: No acceptance transaction.
- Expected persisted state: Zero rows.
- Expected fake provider invocation count: 0. Distinguish invocations from applied logical effects; do not conflate HTTP retries with duplicate effects.
- Expected receipt: None.
- Expected notification: 401 only.
- Prohibited side effects: real email/calendar, production/schema/role changes, plaintext secret output, unsupported callbacks, unrelated-process termination, blind ambiguous retry.
- Evidence required: real DB transaction/constraint/lock observations with fresh contexts; isolated HTTP for ingress/callback; independent fake provider durable oracle and controlled restart/failure barriers where relevant. NOT RUN.

## R04 — L02,L12

- Initial state: Accepted E.
- Input: Stale/future signed timestamp; also fresh older equivalent delivery.
- Worker arrangement: Independent ingress requests.
- Failure injection: Replay and out of order.
- Expected SQL transaction effect: Stale rejects401; fresh equivalent no reset.
- Expected persisted state: Original attempts/link never regresses.
- Expected fake provider invocation count: 0 new. Distinguish invocations from applied logical effects; do not conflate HTTP retries with duplicate effects.
- Expected receipt: Existing retained.
- Expected notification: No completion notification.
- Prohibited side effects: real email/calendar, production/schema/role changes, plaintext secret output, unsupported callbacks, unrelated-process termination, blind ambiguous retry.
- Evidence required: real DB transaction/constraint/lock observations with fresh contexts; isolated HTTP for ingress/callback; independent fake provider durable oracle and controlled restart/failure barriers where relevant. NOT RUN.

## R05 — L01,L04

- Initial state: Empty ledger.
- Input: Identical approved E.
- Worker arrangement: Two connections barrier before insert.
- Failure injection: Concurrent first acceptance.
- Expected SQL transaction effect: Unique insert arbitration; second fresh winner-read.
- Expected persisted state: One event and one exact effect plan.
- Expected fake provider invocation count: 0. Distinguish invocations from applied logical effects; do not conflate HTTP retries with duplicate effects.
- Expected receipt: None.
- Expected notification: At most acceptance200 per equivalent request.
- Prohibited side effects: real email/calendar, production/schema/role changes, plaintext secret output, unsupported callbacks, unrelated-process termination, blind ambiguous retry.
- Evidence required: real DB transaction/constraint/lock observations with fresh contexts; isolated HTTP for ingress/callback; independent fake provider durable oracle and controlled restart/failure barriers where relevant. NOT RUN.

## R06 — L04

- Initial state: Empty ledger.
- Input: Confirmed E.
- Worker arrangement: One acceptance tx.
- Failure injection: Fail third effect insertion.
- Expected SQL transaction effect: Rollback parent and all effect inserts;503/400 by category.
- Expected persisted state: Zero accepted rows.
- Expected fake provider invocation count: 0. Distinguish invocations from applied logical effects; do not conflate HTTP retries with duplicate effects.
- Expected receipt: None.
- Expected notification: No200.
- Prohibited side effects: real email/calendar, production/schema/role changes, plaintext secret output, unsupported callbacks, unrelated-process termination, blind ambiguous retry.
- Evidence required: real DB transaction/constraint/lock observations with fresh contexts; isolated HTTP for ingress/callback; independent fake provider durable oracle and controlled restart/failure barriers where relevant. NOT RUN.

## R07 — L06

- Initial state: Due E.
- Input: Two fresh claim tokens.
- Worker arrangement: Two independent worker connections.
- Failure injection: Barrier at row lock.
- Expected SQL transaction effect: SKIP LOCKED claim update once.
- Expected persisted state: One live token/generation and count+1.
- Expected fake provider invocation count: 0. Distinguish invocations from applied logical effects; do not conflate HTTP retries with duplicate effects.
- Expected receipt: None.
- Expected notification: No provider notice.
- Prohibited side effects: real email/calendar, production/schema/role changes, plaintext secret output, unsupported callbacks, unrelated-process termination, blind ambiguous retry.
- Evidence required: real DB transaction/constraint/lock observations with fresh contexts; isolated HTTP for ingress/callback; independent fake provider durable oracle and controlled restart/failure barriers where relevant. NOT RUN.

## R08 — L06,L07

- Initial state: Processing E, no intent, expired lease.
- Input: Recovery then new claim.
- Worker arrangement: Recovery/current/stale actors.
- Failure injection: Deterministic clock after lease expiry.
- Expected SQL transaction effect: Clear expired claim; preserve count; claim increments generation.
- Expected persisted state: New generation strictly greater.
- Expected fake provider invocation count: 0. Distinguish invocations from applied logical effects; do not conflate HTTP retries with duplicate effects.
- Expected receipt: None.
- Expected notification: No completion notice.
- Prohibited side effects: real email/calendar, production/schema/role changes, plaintext secret output, unsupported callbacks, unrelated-process termination, blind ambiguous retry.
- Evidence required: real DB transaction/constraint/lock observations with fresh contexts; isolated HTTP for ingress/callback; independent fake provider durable oracle and controlled restart/failure barriers where relevant. NOT RUN.

## R09 — L06

- Initial state: New live gen2, old gen1 intent/result.
- Input: Old gen1 finish/fail/renew/begin.
- Worker arrangement: Stale A and current B.
- Failure injection: Delayed A resumes.
- Expected SQL transaction effect: Parent lock/live fence rejects all A writes.
- Expected persisted state: Gen2 state unchanged.
- Expected fake provider invocation count: 0 NEW calls after stale rejection. Distinguish invocations from applied logical effects; do not conflate HTTP retries with duplicate effects.
- Expected receipt: No stale receipt.
- Expected notification: Ownership rejection only.
- Prohibited side effects: real email/calendar, production/schema/role changes, plaintext secret output, unsupported callbacks, unrelated-process termination, blind ambiguous retry.
- Evidence required: real DB transaction/constraint/lock observations with fresh contexts; isolated HTTP for ingress/callback; independent fake provider durable oracle and controlled restart/failure barriers where relevant. NOT RUN.

## R10 — L07

- Initial state: RetryableFailure count2/frozen request/due.
- Input: Restart fresh worker before/after due.
- Worker arrangement: New process independent connection.
- Failure injection: Destroy original process/local timers.
- Expected SQL transaction effect: No claim before due; count increments once after due.
- Expected persisted state: Same frozen hash/key; no count reset.
- Expected fake provider invocation count: 1 safe fake apply. Distinguish invocations from applied logical effects; do not conflate HTTP retries with duplicate effects.
- Expected receipt: Same-key receipt.
- Expected notification: No false completion before receipt.
- Prohibited side effects: real email/calendar, production/schema/role changes, plaintext secret output, unsupported callbacks, unrelated-process termination, blind ambiguous retry.
- Evidence required: real DB transaction/constraint/lock observations with fresh contexts; isolated HTTP for ingress/callback; independent fake provider durable oracle and controlled restart/failure barriers where relevant. NOT RUN.

## R11 — L08

- Initial state: Committed InFlight, no provider call known externally.
- Input: Recovery after lease.
- Worker arrangement: Two generations.
- Failure injection: Crash immediately before call.
- Expected SQL transaction effect: No-action needs independent oracle; absent oracle quarantine.
- Expected persisted state: OutcomeUnknown/TerminalFailure unless proven safe.
- Expected fake provider invocation count: 0 without explicit reconciliation. Distinguish invocations from applied logical effects; do not conflate HTTP retries with duplicate effects.
- Expected receipt: None.
- Expected notification: RECONCILIATION_REQUIRED.
- Prohibited side effects: real email/calendar, production/schema/role changes, plaintext secret output, unsupported callbacks, unrelated-process termination, blind ambiguous retry.
- Evidence required: real DB transaction/constraint/lock observations with fresh contexts; isolated HTTP for ingress/callback; independent fake provider durable oracle and controlled restart/failure barriers where relevant. NOT RUN.

## R12 — L05,L08

- Initial state: Provider durable success, local InFlight.
- Input: Recover same key/hash.
- Worker arrangement: Old/new workers, independent fake store.
- Failure injection: Crash after remote commit before local receipt.
- Expected SQL transaction effect: New fenced reconciliation reads remote durable record.
- Expected persisted state: One Completed effect/receipt; earlier work retained.
- Expected fake provider invocation count: 1 applied fake effect total. Distinguish invocations from applied logical effects; do not conflate HTTP retries with duplicate effects.
- Expected receipt: Matching current reconciliation attempt receipt.
- Expected notification: One logical completion.
- Prohibited side effects: real email/calendar, production/schema/role changes, plaintext secret output, unsupported callbacks, unrelated-process termination, blind ambiguous retry.
- Evidence required: real DB transaction/constraint/lock observations with fresh contexts; isolated HTTP for ingress/callback; independent fake provider durable oracle and controlled restart/failure barriers where relevant. NOT RUN.

## R13 — L08

- Initial state: InFlight with provider applied.
- Input: Timeout/no provider ACK.
- Worker arrangement: Non-idempotent provider simulation.
- Failure injection: Drop ACK; no searchable conclusive receipt.
- Expected SQL transaction effect: Unknown quarantined, no reschedule to automatic resend.
- Expected persisted state: OutcomeUnknown; parent reconciliation terminal.
- Expected fake provider invocation count: 1 applied effect, no second call. Distinguish invocations from applied logical effects; do not conflate HTTP retries with duplicate effects.
- Expected receipt: No invented success receipt.
- Expected notification: RECONCILIATION_REQUIRED.
- Prohibited side effects: real email/calendar, production/schema/role changes, plaintext secret output, unsupported callbacks, unrelated-process termination, blind ambiguous retry.
- Evidence required: real DB transaction/constraint/lock observations with fresh contexts; isolated HTTP for ingress/callback; independent fake provider durable oracle and controlled restart/failure barriers where relevant. NOT RUN.

## R14 — L04

- Initial state: Acceptance committed.
- Input: Equivalent retry E.
- Worker arrangement: Separate ingress tx.
- Failure injection: Lost HTTP ACK.
- Expected SQL transaction effect: Read duplicate;200 after commit; no new plan.
- Expected persisted state: Original accepted work unchanged.
- Expected fake provider invocation count: 0 extra. Distinguish invocations from applied logical effects; do not conflate HTTP retries with duplicate effects.
- Expected receipt: Existing retained.
- Expected notification: Acceptance only.
- Prohibited side effects: real email/calendar, production/schema/role changes, plaintext secret output, unsupported callbacks, unrelated-process termination, blind ambiguous retry.
- Evidence required: real DB transaction/constraint/lock observations with fresh contexts; isolated HTTP for ingress/callback; independent fake provider durable oracle and controlled restart/failure barriers where relevant. NOT RUN.

## R15 — L07

- Initial state: Live InFlight.
- Input: Definitive validation rejection; also no-effect transient429.
- Worker arrangement: One worker/current claim.
- Failure injection: Categorical fake rejection.
- Expected SQL transaction effect: Permanent terminal; definite no-effect transient due backoff.
- Expected persisted state: Persistent classification/count/due.
- Expected fake provider invocation count: 1 attempted,0 applied. Distinguish invocations from applied logical effects; do not conflate HTTP retries with duplicate effects.
- Expected receipt: None.
- Expected notification: Terminal or retry category, no completed notice.
- Prohibited side effects: real email/calendar, production/schema/role changes, plaintext secret output, unsupported callbacks, unrelated-process termination, blind ambiguous retry.
- Evidence required: real DB transaction/constraint/lock observations with fresh contexts; isolated HTTP for ingress/callback; independent fake provider durable oracle and controlled restart/failure barriers where relevant. NOT RUN.

## R16 — L08

- Initial state: InFlight.
- Input: Provider timeout.
- Worker arrangement: One worker.
- Failure injection: Timeout before/after potential transmission variants.
- Expected SQL transaction effect: Only proven no-effect safe retry; ambiguous unknown.
- Expected persisted state: RetryableFailure or OutcomeUnknown by evidence.
- Expected fake provider invocation count: 0 proven unsent; otherwise0/1 unknown, never resend. Distinguish invocations from applied logical effects; do not conflate HTTP retries with duplicate effects.
- Expected receipt: None until reconciliation.
- Expected notification: Ambiguity notification.
- Prohibited side effects: real email/calendar, production/schema/role changes, plaintext secret output, unsupported callbacks, unrelated-process termination, blind ambiguous retry.
- Evidence required: real DB transaction/constraint/lock observations with fresh contexts; isolated HTTP for ingress/callback; independent fake provider durable oracle and controlled restart/failure barriers where relevant. NOT RUN.

## R17 — L07

- Initial state: Last permitted claim/effect attempt.
- Input: Definite no-effect transient failure.
- Worker arrangement: Worker and overlapping recovery.
- Failure injection: Restart after exhaustion.
- Expected SQL transaction effect: Terminal, dueNULL; no claim6.
- Expected persisted state: Counts retained at limits.
- Expected fake provider invocation count: <=5 attempts;0 additional. Distinguish invocations from applied logical effects; do not conflate HTTP retries with duplicate effects.
- Expected receipt: No invented receipt.
- Expected notification: RETRY_EXHAUSTED once logically.
- Prohibited side effects: real email/calendar, production/schema/role changes, plaintext secret output, unsupported callbacks, unrelated-process termination, blind ambiguous retry.
- Evidence required: real DB transaction/constraint/lock observations with fresh contexts; isolated HTTP for ingress/callback; independent fake provider durable oracle and controlled restart/failure barriers where relevant. NOT RUN.

## R18 — L11,L12

- Initial state: Booked synthetic interview, callback receipt absent.
- Input: Same n8n-calendar:E body, fresh signatures.
- Worker arrangement: Two callback HTTP clients and independent API DB contexts.
- Failure injection: Duplicate response lost; also changed CalendarEventId.
- Expected SQL transaction effect: Inbound unique insert+metadata atomic;same200/changed409.
- Expected persisted state: One inbound identity and metadata change.
- Expected fake provider invocation count: 2 HTTP deliveries but1 metadata application. Distinguish invocations from applied logical effects; do not conflate HTTP retries with duplicate effects.
- Expected receipt: Callback200 receipt once locally.
- Expected notification: No duplicate notification.
- Prohibited side effects: real email/calendar, production/schema/role changes, plaintext secret output, unsupported callbacks, unrelated-process termination, blind ambiguous retry.
- Evidence required: real DB transaction/constraint/lock observations with fresh contexts; isolated HTTP for ingress/callback; independent fake provider durable oracle and controlled restart/failure barriers where relevant. NOT RUN.

## R19 — L09

- Initial state: Accepted pending E; local revoke before begin.
- Input: Revoke then begin.
- Worker arrangement: Revoke/current worker parent lock barrier.
- Failure injection: Approval revoked before intent.
- Expected SQL transaction effect: Reject begin, terminal safe state.
- Expected persisted state: No intent/new receipt.
- Expected fake provider invocation count: 0. Distinguish invocations from applied logical effects; do not conflate HTTP retries with duplicate effects.
- Expected receipt: None.
- Expected notification: Cancellation review category.
- Prohibited side effects: real email/calendar, production/schema/role changes, plaintext secret output, unsupported callbacks, unrelated-process termination, blind ambiguous retry.
- Evidence required: real DB transaction/constraint/lock observations with fresh contexts; isolated HTTP for ingress/callback; independent fake provider durable oracle and controlled restart/failure barriers where relevant. NOT RUN.

## R20 — L09,L08

- Initial state: Committed intent/provider in progress.
- Input: Revocation races provider.
- Worker arrangement: Worker and authorization actor.
- Failure injection: Revoke after provider transmission.
- Expected SQL transaction effect: Cannot undo external action; record/quarantine and prohibit later effects.
- Expected persisted state: Evidence retained, live guarantee BLOCKED.
- Expected fake provider invocation count: 0/1 first effect;0 later effects. Distinguish invocations from applied logical effects; do not conflate HTTP retries with duplicate effects.
- Expected receipt: Only conclusive original receipt.
- Expected notification: Race/reconciliation notice; no false cancellation success.
- Prohibited side effects: real email/calendar, production/schema/role changes, plaintext secret output, unsupported callbacks, unrelated-process termination, blind ambiguous retry.
- Evidence required: real DB transaction/constraint/lock observations with fresh contexts; isolated HTTP for ingress/callback; independent fake provider durable oracle and controlled restart/failure barriers where relevant. NOT RUN.

## R21 — L10

- Initial state: Synthetic bearer-bearing approved E.
- Input: Leak attempts in errors/receipts/tracing.
- Worker arrangement: Ingress, worker, fake capture channels.
- Failure injection: Provider echo/raw error; key unavailable.
- Expected SQL transaction effect: Allowlist/protected content, fail closed on unavailable crypto.
- Expected persisted state: No plaintext URL/token in identity/receipt/audit.
- Expected fake provider invocation count: 0 unsafe call. Distinguish invocations from applied logical effects; do not conflate HTTP retries with duplicate effects.
- Expected receipt: No raw HTTP dump.
- Expected notification: Sanitized category only.
- Prohibited side effects: real email/calendar, production/schema/role changes, plaintext secret output, unsupported callbacks, unrelated-process termination, blind ambiguous retry.
- Evidence required: real DB transaction/constraint/lock observations with fresh contexts; isolated HTTP for ingress/callback; independent fake provider durable oracle and controlled restart/failure barriers where relevant. NOT RUN.

## R22 — L05

- Initial state: Live InFlight, provider conclusive receipt.
- Input: Finish matching hash then forged receipt.
- Worker arrangement: One tx then separate reader.
- Failure injection: Fail after receipt insert; wrong generation/hash/category.
- Expected SQL transaction effect: Rollback receipt+attempt+effect+parent atomically; forged data reject.
- Expected persisted state: No receipt-less Completed row; FK evidence.
- Expected fake provider invocation count: No extra provider call. Distinguish invocations from applied logical effects; do not conflate HTTP retries with duplicate effects.
- Expected receipt: All-or-none validated receipt.
- Expected notification: No completion before COMMIT.
- Prohibited side effects: real email/calendar, production/schema/role changes, plaintext secret output, unsupported callbacks, unrelated-process termination, blind ambiguous retry.
- Evidence required: real DB transaction/constraint/lock observations with fresh contexts; isolated HTTP for ingress/callback; independent fake provider durable oracle and controlled restart/failure barriers where relevant. NOT RUN.

## R23 — L03,L10

- Initial state: Accepted approved E never frozen.
- Input: Newer token/expiry, then equivalent after freeze.
- Worker arrangement: Ingress and begin worker parent lock.
- Failure injection: Refresh/freezing barrier.
- Expected SQL transaction effect: Before freeze newer cipher allowed; after freeze immutable.
- Expected persisted state: Same identity/plan; never reset attempts.
- Expected fake provider invocation count: 0 until one valid intent. Distinguish invocations from applied logical effects; do not conflate HTTP retries with duplicate effects.
- Expected receipt: None then fixed-hash receipt.
- Expected notification: Acceptance only.
- Prohibited side effects: real email/calendar, production/schema/role changes, plaintext secret output, unsupported callbacks, unrelated-process termination, blind ambiguous retry.
- Evidence required: real DB transaction/constraint/lock observations with fresh contexts; isolated HTTP for ingress/callback; independent fake provider durable oracle and controlled restart/failure barriers where relevant. NOT RUN.

## R24 — L10

- Initial state: Queued/frozen invitation expires.
- Input: Attempt after expiry margin.
- Worker arrangement: Worker controlled DB clock.
- Failure injection: Delay past valid link lifetime.
- Expected SQL transaction effect: Stop INVITATION_LINK_EXPIRED, no mutation of used key.
- Expected persisted state: Terminal needs separately approved fresh input.
- Expected fake provider invocation count: 0. Distinguish invocations from applied logical effects; do not conflate HTTP retries with duplicate effects.
- Expected receipt: None.
- Expected notification: Operator action category.
- Prohibited side effects: real email/calendar, production/schema/role changes, plaintext secret output, unsupported callbacks, unrelated-process termination, blind ambiguous retry.
- Evidence required: real DB transaction/constraint/lock observations with fresh contexts; isolated HTTP for ingress/callback; independent fake provider durable oracle and controlled restart/failure barriers where relevant. NOT RUN.

## R25 — L11,L12

- Initial state: Uncertain callback >=23h from first attempt.
- Input: Retry frozen callback.
- Worker arrangement: Recovery worker.
- Failure injection: Delay beyond retry deadline/current24h cleanup.
- Expected SQL transaction effect: Do not automatic resend; manual reconcile.
- Expected persisted state: Terminal reconciliation state with frozen body.
- Expected fake provider invocation count: 0 additional HTTP calls. Distinguish invocations from applied logical effects; do not conflate HTTP retries with duplicate effects.
- Expected receipt: No invented200 receipt.
- Expected notification: Reconciliation notice.
- Prohibited side effects: real email/calendar, production/schema/role changes, plaintext secret output, unsupported callbacks, unrelated-process termination, blind ambiguous retry.
- Evidence required: real DB transaction/constraint/lock observations with fresh contexts; isolated HTTP for ingress/callback; independent fake provider durable oracle and controlled restart/failure barriers where relevant. NOT RUN.

## R26 — L01,L10,L12

- Initial state: Completed tombstones; narrow runtime roles.
- Input: Fresh signed old E; direct unauthorized DML; restore rehearsal.
- Worker arrangement: Independent ingress/security sessions.
- Failure injection: Restart/backup restore/key loss.
- Expected SQL transaction effect: Tombstone duplicate no reopen; DML denied; restore reconcile missing state.
- Expected persisted state: No new event/effect or plaintext fallback.
- Expected fake provider invocation count: 0 additional. Distinguish invocations from applied logical effects; do not conflate HTTP retries with duplicate effects.
- Expected receipt: Minimal receipt retained.
- Expected notification: No duplicate completion; restore uncertainty disclosed.
- Prohibited side effects: real email/calendar, production/schema/role changes, plaintext secret output, unsupported callbacks, unrelated-process termination, blind ambiguous retry.
- Evidence required: real DB transaction/constraint/lock observations with fresh contexts; isolated HTTP for ingress/callback; independent fake provider durable oracle and controlled restart/failure barriers where relevant. NOT RUN.

## Approval gates and test ownership

R01-R26 require separate database setup/fixture-write/cleanup approval; R18 needs callback-enabled isolated listening host approval without real dispatcher. R19/R20 expose the current missing revocation contract, not a newly implemented endpoint. R20 strong live guarantee remains BLOCKED until business semantics/provider participation are reviewed. R21 includes error/audit/backup/crypto and execution-history channels, with no secret values/verifiers in evidence. R26 includes effective PUBLIC/database/role membership checks and restores: a backup losing accepted tombstones/receipts cannot preserve external exactly-once effects. No finite dedup key purge accepted.

Optional offline model cases demonstrate expected state transitions only. They are not substitute results for R01-R26, even when IDs/conditions overlap. Historical461/B1-B5 counts remain historical.
