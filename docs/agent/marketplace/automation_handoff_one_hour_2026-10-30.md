# CVFlow automation — one-hour handoff and next-task plan

Date: 2026-10-30 (Asia/Bangkok)

## Handoff summary

The fake-only foundation is materially verified. Do not describe it as production automation or as a live Gmail/Calendar integration.

Fresh verification in the preceding task:

| Check | Result | Boundary |
|---|---:|---|
| n8n workflow, HMAC, SQLite fixture and fake-flow Node tests | 42 PASS, 0 FAIL | Synthetic fixtures; local loopback fixture tests; no real provider |
| CVFlow worker, adapter and webhook-fingerprint API tests | 39 PASS, 0 FAIL | Unit/fake handlers; no PostgreSQL |
| Interview outbox domain transitions | 6 PASS, 0 FAIL | Domain unit tests |
| C# dispatcher/adapter → n8n loopback workflow → SQLite fixture | 2 PASS, 0 FAIL, 0 BLOCKED | Real local n8n runtime path; fixed synthetic events; `realEffects=false`, `mainCvflowIntegrated=false`, `databaseUsed=false` |
| Creator-only authorization regressions from the preceding audit | 143 PASS, 0 FAIL | InMemory/TestServer and application fakes; no PostgreSQL |

The C# acceptance receipt is `scratch/n8n-runtime-evidence/csharp-adapter-<timestamp>.json`. Its latest observed receipt reports two accepted synthetic events and three fake effects. The fixture service and its temporary SQLite directory were closed/removed; port 5677 had no listener afterward. The n8n runtime was already serving the loopback acceptance when the harness ran; this task did not start or stop it. Do not infer its current process state from that test.

No application, database, schema, credential, HBA, n8n profile, OAuth, Google provider, or service configuration was changed in that task. Build/test artifacts and the sanitized receipt were generated.

## Current automation state

- CVFlow already has the interview outbox, signed `N8nAdapter`, strict acknowledgement validation, and terminal `Uncertain` handling in source.
- The dispatcher remains disabled by default. Do not enable `N8n:IsEnabled` or production workers as part of this one-hour task.
- The isolated n8n profile has the fixed-fixture durable synthetic workflow; prior handoff evidence records it imported and published. The invitation and booking fake workflows are inactive and have operator-reported manual executions. Those produce `sent=false`, `created=false`, and an unsigned callback preview.
- The synthetic SQLite ledger is single-host test infrastructure. It is not a production multi-instance inbox and does not provide exactly-once Gmail/Calendar effects.
- The application currently has a proposed but unapplied migration `docs/source-of-truth/migrations/v3.6_interview_outbox_uncertain.sql`. PostgreSQL-backed tests for migration/claim/recovery/callback behavior were not run in the preceding task.
- Development database identity/schema is not established by the historical `cvflow_test` observations. Do not conflate the two.
- The outbound worker now looks up recipient and booked-slot details at delivery; the invitation token is generated at dispatch and is not persisted in the outbox. Its sensitive payload still requires a production execution/log-retention design.
- The current receiver is fixture-only. Production still needs a shared durable receiver, atomic event/content deduplication, per-effect state, safe crash recovery, and a policy for ambiguous Gmail/Calendar outcomes. No operator reconciliation path for `Uncertain` is present.
- The installed n8n runtime previously attempted an MCP registry request at startup. The pinned launcher now sets `N8N_DISABLED_MODULES=mcp-registry`; this is version-specific mitigation, not proof of zero outbound traffic.
- OAuth, production mailbox/calendar selection, public deployment, secret rotation, and provider side effects remain separate approvals.

## Recommended next task: one-hour PostgreSQL automation acceptance readiness gate

**Objective:** prepare the exact, reviewable boundary for separately authorized PostgreSQL-backed automation verification. This task should reduce uncertainty about which tests require the unapplied migration and what target/principal/privilege evidence is still needed. It must not execute a database operation.

### Timebox

1. **0–10 minutes — rules and source-of-truth.** Read `docs/agent/ANTIGRAVITY_MASTER_PROMPT.md`, `docs/agent/IMPLEMENTATION_RULES.md`, `docs/agent/VERIFICATION_RULES.md`, `docs/agent/AGENT_LEARNINGS.md`, `docs/source-of-truth/ARCHITECTURE.md`, `docs/source-of-truth/DDL.sql`, and `docs/integration/n8n-workflow-contract.md`. Read the latest report sections on `Uncertain`, migration, runtime acceptance, and remaining production gate in `docs/agent/marketplace/n8n_automation_execution_2026-10-30.md`.
2. **10–25 minutes — migration impact map.** Inspect `v3.6_interview_outbox_uncertain.sql`, current outbox status mapping, and affected PostgreSQL integration tests. Identify exact statements, required privileges, expected rollback, and whether the change is additive. Do not apply it or infer that TEST and Development are interchangeable.
3. **25–40 minutes — test isolation review.** Trace `AutomationPostgresTest`, `InterviewOutboxDispatcherTests`, `N8nPostgresIntegrationTests`, and `N8nWebhooksControllerTests`. Record which tests write rows, how they scope cleanup, which helpers they use, and whether any test can create/drop/reset a database. Flag any test that cannot be safely authorized as-is; do not run it.
4. **40–50 minutes — target and privilege checklist.** Using source and already sanitized evidence only, list what is known for the proposed test target and what must be reconfirmed: endpoint, database, schema, login/effective role, application principal, migration principal, and allowed query/test set. Never read credential values. Do not inspect runtime environment variables or secret stores.
5. **50–60 minutes — handoff report.** Create one concise report at `docs/agent/marketplace/automation_pg_acceptance_readiness_2026-10-30.md`. Include a test-to-migration matrix, static safety findings, exact approval wording needed for a later DB-writing phase, and a stop verdict. No source edits.

### Acceptance criteria for that one-hour task

- Every proposed PostgreSQL test is classified `READ-ONLY`, `DATABASE-WRITING`, or `UNSAFE/UNCLEAR` from its actual code path.
- Migration effects and the database principal required to apply them are stated from source, not guessed.
- The test target is explicitly limited to `cvflow_test` and the already approved historical endpoint only if the operator reconfirms it for the next phase; no Development database or native port 5432 fallback is allowed.
- No SQL, database connection, migration, test that writes to PostgreSQL, dispatcher startup, or provider operation occurs in the one-hour preparation task.
- Final verdict is `READY FOR SEPARATE DB-WRITE APPROVAL` or `BLOCKED`; never `AUTOMATION COMPLETE`.

### Explicit stop boundary

The handoff agent must stop after producing the readiness report. Applying the migration, running PostgreSQL integration tests, starting/stopping n8n, enabling the dispatcher, creating production receiver storage/roles, and configuring Gmail/Calendar each require separate explicit authorization. OAuth secrets must never be requested in chat or copied into workflow JSON, command arguments, reports, or logs.

## Immediate downstream sequence

1. Review and separately approve the PostgreSQL test/migration phase against the exact disposable test target, with a bounded test list and cleanup policy.
2. Resolve production durable receiver and effect-recovery design before any live side effect.
3. Complete API/React-to-outbox-to-booking acceptance against an approved synthetic database and local host; add no guessed status or reconciliation endpoint.
4. Only then conduct an operator-controlled OAuth/provider pilot with test mailbox/calendar and explicit per-effect approval.
5. Finish secret custody, execution-data retention, monitoring for `Uncertain`, backup/restore, rollback, and staged operations acceptance before public use.

## Agent learnings applied

- `LEARN-001` — runtime synthetic acceptance is reported separately from production completion.
- `LEARN-003` — existing local Node/.NET tools were used without restore or user-cache repair.
- `LEARN-006` — only executed tests are counted; PostgreSQL/provider cases remain unverified when not run.

## New learning candidates

None.
