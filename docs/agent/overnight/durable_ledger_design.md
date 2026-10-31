# Durable ledger design — highest-priority review draft

Verdict: **COMPLETE PREPARATION; implementation/DB verification/provisioning BLOCKED.** No SQL executed. No endpoint/event fields invented. This refines the existing `D:/CVFlow/docs/agent/task023f3_dedup_design.md` by separating effect attempts and receipts into explicit relations; it is a proposed v2 review, not an approved replacement. Existing guarded ingress remains 503/inactive as exported; import/publication not verified. No migration or live integration is ready.

## Source-of-truth contract and requirements

Read `D:/CVFlow/docs/integration/n8n-workflow-contract.md`, `D:/CVFlow/integrations/n8n/00-guarded-ingress.json`, both FAKE exports, `D:/CVFlow/src/CVFlow.Infrastructure/Automation/N8nAdapter.cs`, `WebhookSecurity.cs`, dispatcher/InterviewPersistence/token service and `D:/CVFlow/src/CVFlow.Api/Controllers/N8nWebhooksController.cs`. No unrelated module audit.

| Requirement | Verified source contract / proposed invariant |
|---|---|
| L01 Identity | Envelope eventId = stable outbox UUID, eventType, payload. Supported InterviewApproved and InterviewConfirmed only; event key never n8n execution ID/hash/timestamp |
| L02 Authentication | x-cvflow-timestamp decimal UTC seconds; x-cvflow-signature hex HMAC-SHA256 over ASCII(timestamp+'.') concatenated EXACT body bytes; constant-time comparison before JSON/acceptance; synchronized clocks, configured bounded replay window (guard 300s) |
| L03 Conflict | Same event UUID + incompatible normalized meaningful identity ->409, no reset or effects; JSON order/casing policy explicitly normalized, strict proposed ingress parser rejects duplicate/unknown fields |
| L04 Acceptance | Event + exact effect plan one committed transaction; exactly HTTP 200 only after durable COMMIT; network/unknown commit/store errors503; acceptance != provider completion |
| L05 Effects | Stable logical effect key cvflow:v1:<canonical-event-uuid>:<effect_kind>; one receipt per logical effect; partial failure never reexecutes Completed effect |
| L06 Fencing | Atomic supported-type claims; persisted count + monotonic generation + random token + live lease fence; parent lock before effect lock; stale writes rejected |
| L07 Retry | Persistent attempts/due times, bounded backoff/exhaustion; restart reads DB, not execution/static data; disable built-in node retries |
| L08 Ambiguity | Provider may succeed before receipt commit; unknown never blindly retry; need independent provider-specific reconcile or explicit human action |
| L09 Approval | AI assists, Recruiter decides; signed approval/booking is a historical authorized snapshot, not proof of current eligibility after queue delay; FAKE-only draft, live revocation boundary BLOCKED |
| L10 Secrets | No plaintext invitation bearer URL/raw payload in ledger/logs/execution history; separately approved encryption key/custody/AAD/retention, never webhook secret reuse |
| L11 Callback | POST /api/webhooks/n8n/interview-events; EventId='n8n-calendar:'+outbound eventId, EventType='InterviewCalendarCreated', InterviewId, SlotId, CalendarEventId, MeetingUrl; immutable frozen body, fresh signature/timestamp |
| L12 Retention | Outbound event/effect keys persist as tombstones; current inbound dedup is only24h; callback retry horizon <23h from first attempt; unresolved ambiguity never purged into success |

Approved payload fields are InterviewId, Action='Approve', CandidateId, JobId, InvitationUrl. Confirmed fields are InterviewId, SlotId, Action='Confirm'. Approved immutable identity includes type/version, IDs/action and normalized allowlisted invitation origin plus exact `/` path with one `interview` URL-fragment parameter. Exclude ONLY that bearer token value and signed transport timestamp: token expiry can vary across CVFlow retries. Confirmed identity includes type/version/InterviewId/SlotId/action. Full canonical object equality is authoritative, not a digest alone. Parse exact current uppercase payload fields; envelope fields are lowercase. Proposed strict unknown/duplicate-field validation is stronger than current JSON.parse guard and must be implemented/tested later, not claimed present.

Invitation links: exactly one token parameter, no userinfo/fragment/extra query/path/origin deviation, HTTP only allowlisted loopback tests. Base64 token format is interviewId N-form:candidateId N-form:expiry:URL-safe-base64 HMAC; IDs agree with envelope. Outer HMAC authenticates issuance; n8n has no inner signing key and must not claim inner verification. First accepted link >=5min remaining; encrypted exact original link with AES-256-GCM proposed, fresh nonce/tag/key ID and AAD(eventId,contractVersion,field purpose). No keys created. Encryption/authentication envelope sizes and JSON keys require strict transition-function validation. Token syntax/ID/expiry decoding is not current business eligibility.

Equivalent retry may refresh newer-expiring link ONLY while never frozen and no attempts started; lock parent first; do not reset attempts/reopen finished work. Freeze exact protected provider request/hash before first intent; retries reuse same request/key. >=60s remaining link validity before send; expired frozen message stops INVITATION_LINK_EXPIRED, not change under potentially used provider key. Current contract has no refresh endpoint; separately reviewed new input needed. Clear link copies after invitation receipt/no remaining need, retain minimal digest/key metadata; never store encrypted blob in identity JSON.

## Storage, ownership and lifecycle

Dedicated proposed databases n8n_cvflow_automation and n8n_cvflow_automation_test, schema automation, separate non-login owner and narrowly privileged ingress/processor roles per database as in prior design. Do not use CVFlow/Odoo/n8n internal SQLite tables. Shared cluster isolation is not independent resource/admin/failure isolation. Current trust and possible PUBLIC privileges block effective runtime-role isolation; authentication/privilege verification must precede provisioning. No new grants/roles/databases now. New runtime EXECUTE only on reviewed transition APIs; no table DML/DDL, arbitrary schema/SQL, FDW or dblink. Fixed SECURITY DEFINER search_path and owner, revoke PUBLIC execute, qualified objects, parameter arrays; owner/migrator credential never enters n8n. Names remain proposed approval scope.

| Proposed table | Owner / keys and links | Constraints/indexes | Lifecycle / sensitive boundary / retention |
|---|---|---|---|
| events | Dedicated non-login owner; PK event_id; no FK to CVFlow | Nonzero UUID, known type/version, exact state/lease/due/finished shape, persistent bounded attempts/generation; due/expired indexes | Accepted->Processing->Completed/RetryableFailure/TerminalFailure; identity contains no bearer token; invitation_cipher protected; retain minimal key/identity tombstone indefinitely |
| effects | Same owner; PK(event,kind), event FK RESTRICT, unique ordinal and deterministic effect_key; completed receipt FK | Known kind/shape, request digest32, per-effect attempt<=5, InFlight claim required, Completed receipt required; retry index | Pending->InFlight->Completed/RetryableFailure/TerminalFailure/OutcomeUnknown; protected frozen request; clear ciphertext when unnecessary, never erase unresolved evidence |
| effect_attempts | Same owner; PK(event,kind,generation), unique per-effect attempt_no; composite effect FK | Positive generation/count, token/hash, InFlight vs terminal timestamps; unresolved index | InFlight->Succeeded/DefiniteNoEffect/Unknown; secret-free categorical audit only; no raw HTTP/error text; 30d rich audit then minimal retained association |
| receipts | Same owner; PK(event,kind), unique(event,kind,generation); FK to matching attempt | Bounded provider ID, hash32, FAKE_ACCEPTED/CALLBACK_ACCEPTED categories, allowlisted metadata; retention index | Append/compare once; no arbitrary provider dumps, auth headers, URLs with bearer tokens; 30d rich metadata then minimal id/hash/category/timestamp. Keep referential key tombstones |

Table CHECKs/FKs constrain row shape, not legal cross-row transitions, receipt semantic success, exact effect plan or SQL-role security. Transition functions must implement these before runtime gets access. SQL draft includes tables/constraints/indexes and commented transaction templates, NOT function bodies or a deployable migration. Live provider receipt categories are intentionally absent and execution_mode CHECK permits FAKE only. Protected frozen bodies may contain callback metadata; receipts safe_metadata must be allowlisted and scrubbed, not an excuse for token retention. Key loss means BLOCKED/recovery, never plaintext fallback. Key backup/rotation, finite privacy retention and indefinitely retained identities need approval; no finite dedup deletion without replay-horizon contract.

## Transactions, claims and legal transitions

TX-A acceptance at READ COMMITTED: validate HMAC/time/raw size outside; strict server-derived normalized identity; INSERT event ON CONFLICT DO NOTHING RETURNING; inserted branch inserts exact plan (Approved: InvitationEmail ordinal1; Confirmed: CalendarCreate1, ConfirmationEmail2, CalendarCallback3). Errors after any insert RAISE to roll back; no normal Invalid return after write. Duplicate branch uses a SECOND statement after conflict wait, SELECT FOR UPDATE, full identity equality. No old-snapshot same-CTE winner lookup. Winner unavailable ->503. Commit before Respond to Webhook; lost COMMIT response->503 and stable-ID retry reconciles.

TX-C claim: scheduled poll/recovery every5s proposed, one due supported event, SKIP LOCKED atomic update, event attempts++ and generation++, new token/5min lease. Due timestamp from DB; no transaction held across provider call. Failed terminal/no due/completed/Revoked are never claimable. Renewal only while unexpired, same token/generation, after lock/current DB time; expired lease never resurrected. Fences use database time captured AFTER acquiring parent lock, then lock effect/attempt. Null/missing status defaults never authorize mutation.

TX-B begin effect: require Processing/live fence, correct plan and all earlier effects Completed, safe authority snapshot in FAKE mode, due effect and budget; request frozen exactly once, private decrypt/link freshness review, >=60s lease or successful renewal. Insert InFlight attempt + increment effect counter + persist intent in one commit. Provider not called if commit uncertain. Completed returns stored receipt, no call. One attempt per effect per event generation. Processor loop observes revocation marker before each new intent but cannot stop a network request already outside transaction.

TX-F finish: matching parent/current live token/gen + effect/attempt/hash required; one receipt insertion, attempt Succeeded, effect Completed with FK receipt generation, parent Completed only when exact plan complete; all changes one commit. FK prevents a Completed row with nonexistent/mismatched logical receipt; function enforces receipt category/attempt success/request equality. Clear claims/lease/due/needed ciphertext atomically when complete. Duplicate finish compares existing receipt; stale finish returns no mutation, not another provider call. Never adopt a stale caller's success blindly; approved reconciliation writes new current-generation attempt evidence using independently verified provider receipt.

TX-E failure: definite no-action retryable failure persists effect+parent due and clears owner; permanent rejection TerminalFailure; potentially executed ->OutcomeUnknown effect and TerminalFailure/RECONCILIATION_REQUIRED parent. Attempt records DefiniteNoEffect or Unknown. Proposed ledger delay min(900,10*2^(event-attempt-count-1)) seconds, five event claims; effect max5. Retry-After may only lengthen within reviewed bound. This is NEW ledger policy, not existing dispatcher policy (which uses base*2^AttemptCount); do not conflate counters/defaults. Exhaustion requires explicit terminal transition, no sixth claim; recovery does not reset count/generation.

TX-R recovery: bounded20 expired Processing parents SKIP LOCKED, recheck actual time after lock, no live renewals touched; preserve completed receipts. No InFlight -> retry safe pending if budget remains; InFlight needs independent provider reconciliation or quarantine, never infer no-call from missing receipt. FAKE provider oracle must commit independently in separate test-owned store keyed effect_key+request hash; NOT the same local receipt transaction. Existing manual FAKE JSON emits sent=false/created=false only and has no durable remote store. New independent fake store/protocol still needs approval/implementation. Callback can retry frozen content only <23h from first call; later requires manual reconciliation. After restart polling reads persisted rows and due schedules, not running workflows/execution data. Poll publication remains future approved action.

## Explicit design-level invariant examples

| Invariant | Transaction/interleaving argument | Required real test |
|---|---|---|
| One logical event | A inserts event E but not commit; B same PK waits. A commits event+plan; B insertion does nothing, SECOND SELECT sees winner and compares. A rollback lets B insert atomically | R01,R05 |
| Conflicting duplicate rejected | B uses E with changed SlotId; after lock full identity differs ->409; no reset/link update/effect insertion | R02 |
| All-or-none plan | Error inserting third confirmation effect aborts acceptance tx, including parent/two earlier effects; no200 | R06 |
| Exclusive current owner | A locks due row; B SKIP LOCKED gets none/another. Claim commits generation1. Recovery after expiry clears old claim; next generation2; A token/gen1 fails before any write | R07,R08,R09 |
| No receipt-less completion | FX finish insert receipt + success/Completed changes atomic; rollback removes all; Completed references matching receipt composite key | R12,R22 |
| No unsafe ambiguous retry | A committed intent, provider applies, receipt write lost. Recovery sees InFlight, requires independently durable same-key/hash provider receipt or OutcomeUnknown; no automatic resend | R11,R13 |
| Approval intact within available boundary | Revoked marker obtained before begin under parent lock -> reject new effect; cancellation after intent/network start cannot be made atomic by local DB fence | R19,R20; live gap HIGH |
| Lost ingress ACK | Commit E succeeds, response lost; fresh signed retry sees same event/plan, returns200 after read tx; creates no second event | R14 |
| Secrets protected | Identity excludes link/token; protected cipher only; raw-body signature checked first; n8n execution persistence disabled and trusted editor/key boundaries independently reviewed | R21 |

These arguments are conditional on correct implemented transaction functions and PostgreSQL semantics; they are not concurrency test evidence. [READ COMMITTED conflict/snapshot behavior](https://www.postgresql.org/docs/16/transaction-iso.html) requires the separate winner-read statement. [SELECT SKIP LOCKED](https://www.postgresql.org/docs/16/sql-select.html) is appropriate queue arbitration, not a general consistent read.

## Crash-point matrix

| Crash point | Durable observation | Recovery / prohibited inference |
|---|---|---|
| Before acceptance write | Nothing | Stable signed resend, no effects |
| During acceptance before commit | Transaction rollback or unknown commit |503; read stable ID in next tx; never200 from unconfirmed commit |
| After acceptance commit before ACK | Event+exact plan | Duplicate200; no effect plan duplication |
| After claim before intent | Processing lease only | Expiry safe reschedule if no InFlight; attempt consumed |
| During intent transaction | Commit uncertain | No provider call; later read state; persistent intent may still require conservative unknown handling |
| After intent before provider | InFlight/no receipt | Indistinguishable from post-provider; independent no-effect evidence or quarantine, never assume safe resend |
| Provider succeeds before receipt | InFlight/no local receipt | Independent stable provider oracle or OutcomeUnknown; no blind retry |
| Receipt transaction before commit | All or none/uncertain | Read receipt/state with fresh context; no isolated completion mark |
| Receipt commit before parent completion ACK | Effect and potentially parent completed | Read persisted receipt; skip Completed, do not resend |
| Lease expires while provider running | New generation or quarantined parent | Old result cannot finalize; provider not remotely fenced by SQL; reconcile explicitly |
| Restart after RetryableFailure | Counts/due/frozen key survive | Resume only due work, no counter reset/node retry |
| Operator rollback/restored backup | Potential loss of receipts/tombstones | Restore requires provider reconciliation; cannot promise dedup survives an inconsistent backup |

## Approval and external boundaries

Approved signed event is produced only after recruiter approval and dispatcher rechecks shortlist/active state; n8n has no present-time authorization query/cancellation event. FAKE-only schema refuses live mode; do not interpret SnapshotOnly as current authorization. Future live integration needs a separately approved eligibility/revocation contract or explicit bounded snapshot business rule. No endpoint invented. DB approval/fencing cannot atomically revoke already transmitted provider requests; describe accepted race/compensation before live work.

Confirmed payload lacks recipient address/start/end; FAKE reserved data only, not cross-database lookup. Live Gmail/Calendar mapping, OAuth/provider APIs and candidate-facing UI remain outside scope. Unknown non-idempotent success never claims exactly once. Current callback dedup same EventId/content200, changed content409; >24h retention can admit it again. Freeze EventId/body and bound callback retries <23h; cancelled interview callback conflict stops and preserves earlier effects. No InvitationSent/approval callback or unverified endpoint.

Current guarded ingress allows some URL/JSON shapes the stricter proposal rejects; generator/exports/tests must later change together under separate source authorization. Encryption key custody, transition function implementations, fake remote receipt service, actual independent DB connections and permissions, explicit publication and callback isolated test host remain blockers. Keep N8n:IsEnabled false; approval of documents is not approval to enable dispatcher or n8n.
