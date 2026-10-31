# Independent second engineering review / traceability

2026-10-02. Verdict: REVIEW COMPLETE; deployment BLOCKED. Single engineer applied six review perspectives in two separate passes; no independently privileged agents created. Independence means adversarial re-review, not a claim that another person/team audited this.

## Findings, highest severity first

| ID | Severity / perspective | Finding | Offline disposition / required next evidence |
|---|---|---|---|
| A01 | CRITICAL security | Historical socket/TCP trust permits role impersonation, including TCP postgres | No fresh probe; target/HBA reports historical; cannot repair offline. Credential correspondence and separate HBA approval required before isolation/provisioning |
| A02 | HIGH security | B5 C# public Run can bypass CLI signature/logging gates although fixed ADMIN gate holds | Preserved source; authorize scoped patch or restrict approved entry point before adapter reuse |
| A03 | HIGH reliability/security | Independent Linux owned-process containment absent | Cancellation/error/flood/timeouts blocked; no kill-tree workaround; supervisor design/runtime evidence needed |
| A04 | HIGH distributed systems | Remote success before local receipt cannot be inferred or fenced by lease | Resolved at design scope: OutcomeUnknown quarantine, independent provider oracle; no exactly-once claim. Real provider reconciliation unimplemented |
| A05 | HIGH business authorization | Approval can be revoked after signed acceptance; no revocation/current-eligibility contract | Resolved current draft by FAKE-only schema; live still BLOCKED. New business rule/API requires separate approval, no invented endpoint |
| A06 | HIGH backend | CHECK/FK draft lacks implemented transaction functions, exact plan/immutable-request/hash semantic enforcement and runtime privilege grants | Explicit deployment BLOCKED; DDL not migration; actual DB parser/integration tests NOT RUN |
| A07 | HIGH security | Key custody/logging/verifier safety and real vault not established | Cipher-only design, live rotation blocked; effective logging/host tracing and recovery custody must be reviewed in authorized context |
| A08 | MEDIUM QA | B5 isatty assertion can pass default false without identity frame | Existing code unchanged; future assertion requires IdentityVerified; historical21 not transport proof |
| A09 | MEDIUM contract | Current guarded JSON.parse accepts duplicate keys and broader URL shapes than proposal | Proposed stronger strict parser explicitly unimplemented; future generator/export/test update together |
| A10 | MEDIUM reliability | Callback dedup retention24h vs indefinite outbound keys | <23h retry horizon from first callback; beyond needs reconciliation; no added callback event types |
| A11 | MEDIUM credentials | Standalone helper default5432 and null-coalescing differ from wrapper missing/empty behavior | Always explicit55432 and nonempty primary injection; no helper/wrapper edits |
| A12 | MEDIUM operations | Authentication proof under trust impossible; rotation/HBA dependency cycle | Controlled separately approved auth window with peer recovery; no fabricated pre-change password proof |
| A13 | MEDIUM retention | Privacy/growth and restoration can invalidate durable dedup | Preserve minimal tombstones; approved retention/consistent backup+provider reconciliation required |

## PASS A — implementation/document quality

Reviewed B5 path/SID/parser/cancellation controls; generator exclusive creates, authorized write roots, explicit public-file hash allowlist; no secrets/env values/database calls. SQL row-shape CHECKs, uniqueness/FKs/indexes reviewed; transaction templates distinguish acceptance, begin intent and finish commit. All lifecycle states specify gates/stops/recovery. Referenced contract/source files exist. No new live adapter or workflow export. Validator results provide actual syntax/structural/scope/preservation counts; PostgreSQL grammar, constraint execution and concurrency NOT RUN.

## PASS B — adversarial challenges

1. Two acceptance sessions: ON CONFLICT winner read must be a second statement/fresh snapshot; same-CTE fallback rejected.
2. Stale worker after recovery: match status, token, generation and live DB-time lease, parent lock first; no receipt insertion before gate. Provider itself not fenced.
3. Missing receipt after provider success: explicitly UNKNOWN; independent durable fake oracle distinct from local receipts; existing FAKE deterministic strings insufficient.
4. Event duplicate with changed payload: full meaningful identity equality; token refresh only never frozen; new type/field needs review.
5. Approval revoked during send: schema FAKE only and live gap disclosed; no unsupported promise of current approval.
6. UID threshold/nobody:65534 would pass; existence/numeric threshold not low-privilege proof. No security relaxation.
7. Default false isatty: identified false-positive assertion rather than preserving historical PASS as adequate.
8. Missing verifier/correspondence and logging: safe classification not evidence; independent SCRAM and explicit approval needed; no verifier inspection.
9. SQL CHECK nullable pitfalls: explicit two-branch null shapes; receipt composite FK; cross-row invariants assigned to functions and real tests, not implicit checks.
10. Restart/exhaustion/restore: persistent counts no reset, tombstones not deleted; restore requires reconciliation.

The source-only draft corrections are design choices: separate attempt/receipt relations, completed-receipt FK, explicit NULL shape checks, FAKE-only mode, same-transaction finish and UNKNOWN quarantine. They do not modify the existing implementation. Development-check failures and final counts are recorded in verification JSON and morning summary; no count is invented.

## Traceability

| Requirement | Design element | Invariant | Tests | Evidence status | Blocker |
|---|---|---|---|---|---|
| L01 | Event PK/canonical identity | One logical E | R01,R05,R26 | DB NOT RUN | Approved DB/function setup |
| L02 | Raw-byte HMAC/time guard | No unauthenticated acceptance | R03,R04 | Source reviewed; future HTTP NOT RUN | Isolated host |
| L03 | Full identity equality | No incompatible duplicate | R02,R23 | Design only | Strict parser/function tests |
| L04 | Acceptance tx/explicit200 | Event+plan atomic before ACK | R05,R06,R14 | DB NOT RUN | Transition APIs |
| L05 | Effect key/receipt composite FK | No second logical effect/receipt-less completion | R12,R22 | SQL structural review only | DB FK/semantic verification |
| L06 | Generation/token/lease/parent lock | Stale mutation rejected | R07,R08,R09 | Model only if executed; DB NOT RUN | Independent DB actors |
| L07 | Counters/due/max5 | Restart-safe bounded retry | R10,R15,R17 | Design/model boundary | Real restart tests |
| L08 | Intent/UNKNOWN/reconcile | Missing receipt never implies safe resend | R11,R12,R13,R16 | Design; fake oracle unimplemented | Provider support/owned fake store |
| L09 | FAKE-only authorization snapshot | No AI approval/live bypass | R19,R20 | Live BLOCKED | Eligibility/revocation contract |
| L10 | Cipher request/AAD/key custody | No plaintext bearer persistence | R21,R23,R24 | Design only | Approved keys/logging/protection |
| L11 | Existing immutable callback | Stable same-content callback200 | R18,R25 | Controller source reviewed; HTTP NOT RUN | Isolated callback host |
| L12 | Tombstones/<23h callback | No horizon-based silent reopen | R04,R25,R26 | Design only | Retention/backup rehearsal |

## Cross-document agreement

- [b5_preparation.md](D:/CVFlow/docs/agent/overnight/b5_preparation.md): reviewed boundaries agree; preparation is not runtime verification.
- [b6_protocol_test_plan.md](D:/CVFlow/docs/agent/overnight/b6_protocol_test_plan.md): reviewed boundaries agree; preparation is not runtime verification.
- [credential_rotation_runbook.md](D:/CVFlow/docs/agent/overnight/credential_rotation_runbook.md): reviewed boundaries agree; preparation is not runtime verification.
- [hba_scram_plan.md](D:/CVFlow/docs/agent/overnight/hba_scram_plan.md): reviewed boundaries agree; preparation is not runtime verification.
- [durable_ledger_design.md](D:/CVFlow/docs/agent/overnight/durable_ledger_design.md): reviewed boundaries agree; preparation is not runtime verification.
- [durable_ledger_schema_proposal.sql](D:/CVFlow/docs/agent/overnight/durable_ledger_schema_proposal.sql): reviewed boundaries agree; preparation is not runtime verification.
- [reliability_test_plan.md](D:/CVFlow/docs/agent/overnight/reliability_test_plan.md): reviewed boundaries agree; preparation is not runtime verification.

PASS (design consistency): exact event/callback names and IDs; FAKE-only schema/effects plan; monotonic generation; UNKNOWN quarantine; no SQL over provider boundary; retained approval; separate auth/rotation/HBA/regression approvals. BLOCKED (operational consistency): B5 owned Linux cleanup, B6 actual psql, target SCRAM/private correspondence, transition functions and actual SQL tests, live current-approval semantics. No claim of deployment PASS.

Agent learnings applied: LEARN-001/002/006 truthful evidence boundaries; LEARN-004 existing stdlib/runtime only; LEARN-005 filter supported types before ownership; LEARN-007 deterministic isolated fixtures; LEARN-008/009 fresh contexts/independent actors; LEARN-010 one rollback owner. No agent rule file changed.
