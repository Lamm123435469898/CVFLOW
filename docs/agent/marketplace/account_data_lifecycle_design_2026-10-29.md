# Account and CV lifecycle — implementation boundary and next design

## Cập nhật sau thiết kế — 2026-10-29

Nghiệm thu mới hơn sau phê duyệt: [reliability_execution_2026-10-29.md](reliability_execution_2026-10-29.md). Schema/grants đã được cài chỉ trên DB verification, luồng verify/reset có PostgreSQL/HTTP/JWT/React evidence với mail fake; flags vẫn OFF ngoài fixture. Các mô tả chưa cài/chưa chạy bên dưới là lịch sử. Retention vẫn chưa chốt; không xóa CV.

Các đoạn dưới là hồ sơ thiết kế ban đầu. Verify/reset hiện đã có source và tests giả lập, mặc định OFF; schema mới chưa cài, PostgreSQL acceptance chưa chạy. Người dùng chọn verify 24h/reset 30 phút/tổng 3 yêu cầu mỗi giờ mỗi tài khoản, tài khoản mới phải verify trước login; legacy không bị tự đánh dấu verified. Xem [báo cáo hiện tại](account_release_hardening_2026-10-29.md). Retention vẫn chưa chốt; không triển khai xóa. Không hiểu mô tả lịch sử “NOT implemented” bên dưới là trạng thái source mới nhất hoặc hiểu source mới là runtime đã bật.

Date: 2026-10-29. User selected **policy undecided; design/tests only, no deletion implementation**. No retention duration is selected. No deletion, withdrawal, token email, account reset, schema installation or database operation was performed.

## Delivered account-session boundary

The API now issues a signed `cvflow_session_version` derived from the account's existing `users.updated_at`, normalized to PostgreSQL microseconds. Production bearer validation first validates identity, then requires exactly one subject, role and version. It checks current active status, current role and matching version through a metadata-only projection. No email, password hash or CV is selected by that projection. Missing/legacy version claims are rejected; clients must log in again after rollout. No permissive fallback or positive-result cache is introduced.

`POST /api/auth/logout-all` authorizes Recruiter/Admin/Candidate, ignores body-selected identities, and updates only the authenticated active account. Its ten-second cooperative operation budget covers a transaction that locks the active account row, uses `GREATEST(updated_at + INTERVAL '1 microsecond', clock_timestamp())`, rereads metadata and requires a strictly greater stamp with unchanged active role before commit. Row count alone is not sufficient acknowledgement if a physical trigger overrides the stamp. HTTP 204 means commit was acknowledged; failure/timeout must not be described as acknowledged revocation. The browser clears its session/private UI after acknowledgement; local-only logout still exists. API failures are not retried automatically. Session-generation checks prevent a late acknowledgement from clearing a newer login.

Source lives in `AccountSessions.cs`, `AccountBearerValidation.cs`, `AccountSessionStore.cs`, `JwtTokenGenerator.cs` and AuthController. Production Program and the owned persisted acceptance host use the new gate. Older PostgreSQL golden-path fixture source was aligned but **not executed**. Existing controller fixtures explicitly substitute session validation; the new independent AccountSessionPipelineTests use the real gate/validator with synthetic metadata and real signed JWTs.

Limits: the five-second metadata deadline is cooperative, not hard process containment. A DB outage denies authenticated access. A request already authorized before revocation can remain in flight. A concurrent login that read old metadata may receive a token subsequently rejected. Any legitimate account update to updated_at invalidates prior tokens. Exact physical permissions, triggers, timestamp behavior and SQL mutation need separately scoped PostgreSQL acceptance. Do not overwrite updated_at with an earlier value; database restores require a session-invalidating recovery plan before reopening access. No claim of persisted revocation is made from fake metadata tests.

## Email verification and password recovery — design, NOT implemented

Current Candidate registration still creates an active account; email ownership has not been verified. This remains a public-release blocker. Existing IsActive cannot safely represent both administrative suspension and email-verification state without an explicit model change. Existing users are not silently grandfathered as verified, locked, or rewritten.

Minimum proposed follow-on:

1. Review a small additive schema for email-verification state and durable, purpose-bound account-action token records. Do not reuse access JWTs, webhook ledgers or CV tables as reset-token storage. No schema is added by this document.
2. Generate at least 32 cryptographically random bytes per token. Store only a one-way token digest plus account, purpose, expiry and consumption metadata. No token in logs/reports or access-token responses; separate verification and reset purposes. Expiry values and resend limits need explicit policy approval.
3. Uniform public request response for unknown, inactive and existing addresses; do not change a password or account state merely because a reset was requested. Rate-limit by observed IP and by a non-disclosing account bucket; bound mail sends and expensive hashing.
4. A fixed configured HTTPS application origin forms links; never trust request Host/forwarded headers. A reset page must avoid third-party content and referrer leakage. Prefer fragment-to-POST handoff with bounded in-memory state; prevent query-token logging if a query link is selected.
5. Consume the matching unexpired token and update password/verification/session version atomically, locking only intended records. Parallel redemption must permit exactly one state change. Password reset invalidates existing sessions and does not auto-login. Verification must not reactivate an administratively suspended account.
6. Use a synthetic capturing mail adapter for initial tests. No Gmail/OAuth/SMTP credentials are requested here. Live delivery needs its own provider/configuration approval and acceptance. If delivery is unavailable, return a truthful unavailable result under the approved uniform-response policy; never expose the token as a workaround.
7. Recovery errors, tokens, new passwords and recipients must be excluded from terminal/provider/proxy logs. If delivery is durable, encrypt any recoverable token payload using separately managed keys and define expiry/cleanup; do not pretend a plaintext outbox is private merely because it is in PostgreSQL.

Required acceptance, not executed: purpose substitution, expired/consumed token, concurrent replay, unknown account enumeration, suspended account, changed email, delivery failure, forged Host, rate-limit bypass, reset/session invalidation, output/log redaction and rollback on persistence failure. These are future tests, not current PASS counts.

## CV lifecycle — no destructive implementation

Confirmed source relationships:

- PrivateCvCheck owns original StorageKey plus ResultJson; the private result is not sent to the recruiter.
- Apply creates a Resume with the **same StorageKey/FileHash** and creates JobApplication referencing both the check and resume.
- `schema_001.sql` and MarketplaceConfiguration define RESTRICT foreign keys from applications to checks/resumes/users. Deleting a check row after application is therefore not currently a valid erasure procedure.
- Uncertain SaveCheck outcomes deliberately retain the file; a failed client response does not prove the file is orphaned.

The follow-on must distinguish hiding a private check, withdrawing a submitted application, erasing personal data and physically deleting a blob. No automatic withdrawal or recruiter decision change may be inferred from private-history deletion.

Before implementation, choose retention separately for private results/originals, submitted originals, parsed text/embeddings/evidence, consent/audit receipts and backups. Decide who can request withdrawal, what remains visible afterward and which operational/legal holds apply. No default number of days is assumed.

Reference-safe design requirements:

1. Authorize the requesting actor before resource reads/writes; another Candidate or recruiter must not delete private checks by ID.
2. A private-history tombstone must preserve required FK anchors without exposing the prior result; current DTOs/history queries need an explicit deleted-state contract. Do not replace ResultJson with invalid JSON and break ordinary history reads.
3. Physical deletion requires authoritative checks of every live reference, including applied Resumes. A grace interval alone does not prove no references exist. Unknown persistence outcomes/active work/holds fail closed.
4. Apply versus deletion must serialize through an approved lock/ledger design; checking references then deleting outside synchronization is unsafe. A future durable deletion request/outbox may be needed; design/review it before any schema change.
5. Filesystem and DB are not one ACID transaction. Record intent, recheck ownership/references, perform only opaque-key/root-confined deletion, and acknowledge completion/retry without broad directory sweeps. Failed or uncertain deletion remains pending reconciliation.
6. Treat backup copies and derived text/embeddings separately; do not promise immediate full erasure from deleting an original alone.

Future acceptance matrix (NOT RUN): foreign IDs denied before side effects; private-only erasure; applied shared file retained; concurrent apply/delete; active parser; uncertain commit; file missing; permission failure; traversal/reparse attempts; retry/idempotency; FK-anchor/history behavior; scoped withdrawal; restored backup/session reopening. No test is called PASS without the actual approved implementation and execution.

## Next authorization boundary

- Source/synthetic work can continue on account verification/recovery after approval of the verification/suspension/token-expiry contract and proposed additive schema.
- Installing that schema, approving real email delivery/secrets and database-writing acceptance are distinct steps. Nothing here starts them.
- CV deletion/retention remains **DESIGN ONLY, POLICY UNDECIDED** per the user's answer. No automatic cleanup worker, deletion endpoint or new delete privilege was added.

**Status: session revocation implemented with synthetic acceptance; email verification/recovery and CV lifecycle remain incomplete release gates.**
