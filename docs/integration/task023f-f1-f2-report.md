# TASK023F — single F1/F2 report and local setup guide

Date: 2026-10-01. Project: D:\CVFlow. Baseline: TASK023E closed, 461/461 tests passed in the earlier verification report; this task did not rerun or increase that .NET baseline.

**Result: preparation artifacts validated; F2 runtime verification BLOCKED. Durable outbound deduplication is NOT implemented. Workflows were NOT imported, published, or executed in n8n.**

## Files delivered

| File under D:\CVFlow | Purpose |
| --- | --- |
| integrations/n8n/00-guarded-ingress.json | Single outbound webhook boundary, exact-byte HMAC validation, explicit fail-closed responses |
| integrations/n8n/01-approved-invitation.fake.json | Manual synthetic approved invitation with FAKE Gmail |
| integrations/n8n/02-booking-confirmation.fake.json | Manual synthetic booking with FAKE Calendar, FAKE confirmation Gmail, signed callback preview |
| integrations/n8n/synthetic-events.json | Nonexistent identities, reserved example.invalid addresses, invalid synthetic invitation token |
| tools/n8n/build-workflows.cjs | Reproducible workflow generator; Node built-ins only |
| tools/n8n/verify-workflows.test.cjs | Executable JSON, security, and fake-flow checks against generated Code nodes |
| tools/n8n/probe-local-ingress.cjs | Prepared optional HTTP probe against an actual loopback n8n instance; not executed |
| docs/integration/task023f-f1-f2-report.md | This report, setup instructions, blockers, and remaining E2E acceptance plan |

The two business workflows are deliberately manual synthetic demonstrations. They are not connected to the webhook and do not claim durable acceptance. There is no bypass flag that changes ingress to 200. All three workflow exports have active=false. No HTTP Request, Gmail, Calendar, database, credential, installation, or network configuration node is included.

## Sources and discovered contract

Inspected the canonical PRD, Architecture sections 28–31, DDL interview_outbox and processed_webhook_events, Feature Map D-06, master agent prompt, implementation/verification rules, learnings, integration contract, InterviewApplicationService, InterviewOutboxDispatcherWorker, N8nAdapter, WebhookSecurity, N8nOptions, N8nWebhooksController, and API launch profiles.

Authoritative integration reference: D:\CVFlow\docs\integration\n8n-workflow-contract.md. No production source or canonical document was changed.

| Direction | Exact contract |
| --- | --- |
| CVFlow -> n8n envelope | eventId, eventType, payload; eventId is the outbox row UUID, stable across claims/retries |
| InterviewApproved | payload has InterviewId, Action="Approve", CandidateId, JobId, InvitationUrl. Application persists InterviewId/Action; dispatcher adds candidate/job/link at delivery |
| InterviewConfirmed | payload has InterviewId, SlotId, Action="Confirm"; booking transaction queues it |
| Authentication both directions | x-cvflow-timestamp = decimal Unix UTC seconds; x-cvflow-signature = hex HMAC-SHA256 over ASCII(timestamp + ".") followed by exact raw UTF-8 HTTP body bytes |
| Replay protection | Default +/-300 seconds; CVFlow supports configured 1–3600 seconds. Prepared ingress deliberately fixes 300 and requires a matching isolated test configuration |
| Acceptance | Exactly HTTP 200 only after durable acceptance/deduplication. 200 means acceptance, not Gmail/Calendar completion |
| Retry | Network/timeout, 429, 5xx are transient. 201/202/204 and other statuses are terminal; max claims defaults to 5 |
| Candidate access | GET /api/interviews/public/slots?token=...; POST /api/interviews/public/select-slot with Token, SlotId, ExpectedVersion |
| Callback | POST /api/webhooks/n8n/interview-events; only InterviewCalendarCreated is supported |
| Callback body | EventId, EventType="InterviewCalendarCreated", InterviewId; optional SlotId, CalendarEventId, MeetingUrl |
| Callback validity | SlotId must identify this interview's booked slot. CalendarEventId <=255 chars. MeetingUrl must be HTTPS. New callbacks for cancelled interviews return 409 |
| Callback idempotency | Same EventId + same meaningful content -> 200/no-op; changed EventType/interview/slot/calendar/link -> 409. Insert + metadata update are atomic in PostgreSQL |
| Callback failures | Invalid signature/timestamp 401; invalid contract 400; unknown interview 404; disabled integration/missing secret 503 |

InvitationUrl contains a bearer token and can change on retries because expiry is generated at dispatch. Do not deduplicate by timestamp, signature, full body hash, or token text. Do not fetch it in these tests. It currently targets a slots JSON API, not an implemented candidate booking page. PRD's conceptual CandidateShortlisted flow is not an additional implemented outbound interview event.

Prepared callback identity is deterministic: n8n-calendar:<outbound-eventId>; FAKE calendar ID is fake-calendar-<outbound-eventId>. Same fake booking generates the same callback content. Timestamp/signature are freshly calculated for each preview over one serialized rawBody. There is no invitation callback because the API does not support InvitationSent.

## Workflow behavior and JSON validation

Ingress path: /webhook/cvflow/interview-events; test variant: /webhook-test/cvflow/interview-events. POST only. Webhook v2 enables rawBody; verifier uses binary.data.data inline base64, matching the inspected official node implementation. Parsed JSON is never reserialized before HMAC verification. Signature bytes are compared with crypto.timingSafeEqual. If a deployed version returns a different/opaque binary representation, it returns RAW_BODY_UNAVAILABLE (503) rather than verifying parsed JSON. Actual-version compatibility remains unverified.

Responses: bad signature/timestamp 401; invalid envelope/payload/unsupported event 400; body over 64 KiB 413; unavailable test secret/crypto/raw bytes 503; every valid event 503 DURABLE_DEDUPLICATION_NOT_CONFIGURED. Valid signed requests never reach an external effect and never receive a success acknowledgment.

The manual invitation flow produces sent=false, candidate@example.invalid, a deterministic fake message ID, and no callback. The manual booking flow produces created=false/sent=false, an HTTPS example.invalid meeting URL, and a callbackPreview with sent=false. The preview has no URL or HTTP node; it cannot send fake metadata to CVFlow.

Workflow execution persistence is disabled in exported settings for both successes and errors, including manual runs. The editor can still display a request during manual webhook testing: use synthetic data only. No secret is committed; Code nodes refer only to private CVFLOW_N8N_TEST_SECRET. No Google/OAuth credentials are requested.

JSON parsing, unique node IDs/names, connections and reachability, inactive state, allowed safe node types, credential absence, Code syntax, and security behavior were executed under Node. This is **not n8n import validation** or its sandbox runtime. Node versions: Windows v22.17.0. Export node versions: Webhook 2, Code 2, Manual Trigger 1, Respond to Webhook 1.4; official source lists these Webhook/Code/Respond versions. Target instance/version remains unknown.

## Durable deduplication blocker and minimum completion plan

No available n8n runtime or approved atomic durable outbound acceptance store was identified. n8n workflow static data, an in-memory Set/Map, execution history, or a sequential lookup-then-insert check is not accepted as evidence of crash/concurrency-safe deduplication. Built-in Data Tables describe marker storage but their documentation alone does not establish the required atomic uniqueness/claim/recovery guarantees. No table or schema was created to fill this gap.

Do not repurpose CVFlow processed_webhook_events: Architecture explicitly restricts it to inbound callbacks. CVFlow interview_outbox protects dispatch, not n8n-side Gmail/Calendar execution. A duplicate may arrive after a side effect but before the previous acknowledgment.

The minimum completion requires an approved **existing** persistent acceptance mechanism or explicit authorization for a separate storage change. It must atomically claim stable eventId, compare meaningful identity (exclude the changing invitation token from conflict identity), persist accepted payload/work state before 200, record per-effect completion, fence concurrent workers, and recover unfinished work after process restart. Conflicting reuse of IDs must be rejected; simultaneous duplicates must not trigger additional effects. Retention must cover delayed outbound retries/manual redelivery rather than copying CVFlow's inbound 24-hour cleanup blindly. Google-effect crash windows require provider idempotency or reconciliation before live use; a database claim alone does not guarantee exactly-once Gmail sending.

After that mechanism is approved and tested, connect one verified ingress/router to the two business branches. Keep manual synthetic fixtures separate from accepted event inputs. Wire the callback sender only to an isolated test host initially. None of that wiring is claimed complete here.

## Local availability and callback addresses

Read-only findings:

- Windows PATH resolves node and Python, but no n8n or docker command. Common user npm n8n shim and Docker Desktop executable path were absent. No matching n8n/Docker backend/dotnet/testhost process was observed.
- Ubuntu-24.04 is running WSL2. Read-only command -v found no n8n, docker, or node there. WSL listeners were DNS and the existing PostgreSQL/relay at 55432/55433; no 5678 or API listener.
- Windows netstat found no listener at 5678, 5170, or 7204. No n8n health/version/import HTTP request was possible. No runtime was started or installed.
- Existing .wslconfig has localhostForwarding=true; no networkingMode override was printed. WSL default route is 172.21.96.1 and its address is 172.21.111.161. This is consistent with default NAT; addresses can change. Mirrored mode was not assumed or enabled.
- API launch profiles specify Windows HTTP http://localhost:5170 and HTTPS https://localhost:7204; IIS Express uses different ports and was not running.

| Where n8n runs | Candidate callback to Windows API/test host on port 5170 | Current verification |
| --- | --- | --- |
| Windows process | http://127.0.0.1:5170/api/webhooks/n8n/interview-events | Correct local topology; no listener, so unreachable now |
| WSL2 default NAT | http://172.21.96.1:5170/api/webhooks/n8n/interview-events | Host gateway observed; Windows host must already listen on a reachable interface. Default localhost API binding is insufficient; no binding/firewall change authorized or made |
| Docker Desktop container | http://host.docker.internal:5170/api/webhooks/n8n/interview-events | Documented host alias; Docker unavailable, DNS/reachability unverified |
| n8n and isolated test API both in WSL | http://127.0.0.1:5170/api/webhooks/n8n/interview-events | Conditional same-namespace address; no such host exists now |

These are topology-dependent candidate addresses, not working URLs. Port 5170 must be replaced with the actual approved isolated host port. Within WSL NAT/container, localhost names that namespace rather than the Windows API. For a Windows dispatcher, a future n8n endpoint exposed on Windows loopback would be http://127.0.0.1:5678/webhook/cvflow/interview-events. CVFlow's adapter rejects plain HTTP URLs using a WSL IP or host.docker.internal because they are not Uri.IsLoopback; do not relax that protection. Callback addressing does not pass through that outbound URL validator.

Microsoft documents WSL default NAT host-address routing and mirrored-mode differences in [WSL networking](https://learn.microsoft.com/en-us/windows/wsl/networking). Docker documents the host alias in [Docker Desktop container-to-host networking](https://docs.docker.com/desktop/features/networking/networking-how-tos/). Neither route was exercised here.

## Test evidence

Actually executed from D:\CVFlow:

```powershell
node tools/n8n/build-workflows.cjs
node --test tools/n8n/verify-workflows.test.cjs
```

Generator exit 0. Test exit 0: **25 passed, 0 failed, 0 skipped**. Security cases include missing/wrong/malformed signature, tampered raw bytes and timestamp, stale/future timestamps and exact window boundaries, unavailable secret/crypto/raw body, malformed JSON, unknown event, missing booked slot identity, disallowed HTTP invitation target, oversized body, and both accepted-shape events returning 503. Twenty-five concurrent valid invocations all returned the durable-store blocker. Both synthetic business flows completed in the Node harness with zero sends/creates and a correctly signed callback preview.

The concurrent test proves only that this prepared gate consistently blocks; it does NOT prove durable deduplication. No in-memory state is used as a production acceptance ledger.

| Check | Result |
| --- | --- |
| Generated JSON and embedded Code checks | PASS, 25 executable tests |
| Actual n8n import/node execution | UNVERIFIED, runtime absent |
| Actual n8n HTTP probe | NOT RUN, script prepared |
| Durable outbound deduplication/restart recovery | BLOCKED, no approved implementation |
| CVFlow -> n8n -> isolated CVFlow callback E2E | BLOCKED, no runtime/isolated callback host |
| New .NET build/full regression/PG tests | NOT RUN; production code unchanged; historical 461/461 remains the TASK023E baseline |
| Real emails/calendar/OAuth | NOT RUN, explicitly outside scope |

## Exact user actions and safe local setup

1. Provide the location, launch method, and version of an already approved local n8n instance, or explicitly authorize a separate installation/provisioning task. No installation command was run or is required merely to inspect these artifacts. Windows-local n8n plus a Windows-local isolated callback test host avoids cross-namespace routing changes.
2. For that isolated n8n test instance, privately provide a random test-only CVFLOW_N8N_TEST_SECRET and make Node's built-in crypto available to these Code nodes using the deployed version's supported configuration. Do not reuse production/Google credentials, paste a secret into exported JSON, or broadly permit all modules. If environment access or crypto is restricted, keep the restriction and report the gate until an administrator approves a narrow configuration. Nothing was changed here.
3. In n8n, use Import from File for the three workflow JSON files listed above; do NOT import synthetic-events.json as a workflow. Keep all inactive. Inspect that all nodes resolve and save each imported workflow. Record actual n8n version, resulting workflow IDs, and import/node compatibility results; file validation alone is insufficient. Do not connect Google nodes.
4. Manually execute each FAKE business workflow. Verify sent=false, created=false where applicable, reserved example.invalid recipients/URLs, and callbackPreview.sent=false. Record execution IDs and observed outputs with secrets/signatures excluded from the report. There must be no network/effect nodes.
5. Inspect ingress POST/rawBody and explicit Respond to Webhook. For one-off boundary checks use Listen for Test Event and re-arm it for each request. The provided repeated/concurrent probe requires a persistent webhook: only publish this guarded ingress on the approved isolated loopback instance after inspecting that valid requests still return 503. Leave both business workflows inactive, and leave CVFlow integration disabled.
6. With the same private test secret available to the local probe process, run the following against the actual editor-advertised loopback production URL (adjust only the port if necessary):

   ```powershell
   node D:\CVFlow\tools\n8n\probe-local-ingress.cjs http://127.0.0.1:5678/webhook/cvflow/interview-events
   ```

   Expected: 10 HTTP requests; valid/repeated deliveries -> 503 with DURABLE_DEDUPLICATION_NOT_CONFIGURED, invalid signature/stale timestamp -> 401, unsupported event -> 400. The script rejects non-loopback URLs and redirects, uses only synthetic data, and calls only n8n. If using the transient test URL, re-arm manually; do not mistake expiry-related 404 for contract failure. Do not point CVFlow's dispatcher at this blocker: 503 consumes its finite retry budget.
7. Identify an approved existing durable atomic ledger with documented operations, or authorize a separate scoped design/implementation task. Without this, F2 remains blocked; do not replace the blocker with workflow static data or a Data Table lookup/insert workaround.
8. Authorize/provide an isolated callback host that removes InterviewOutboxDispatcherWorker and other unrelated hosted services while enabling callback authentication with a test-only secret and the existing test database/fixtures. The normal API couples callbacks and dispatcher through N8n:IsEnabled; do not set it true there. The existing SafeWebApplicationFactory removes hosted services but uses TestServer, which is not itself a TCP endpoint accessible to n8n. A real isolated listening host is still needed for E2E. No database recreation or schema change is necessary/allowed for that follow-up.

Steps 7–8 are explicit completion blockers; steps 3–6 can verify preparation boundaries without durable acceptance. No WSL, firewall, portproxy, PostgreSQL, permissions, production settings, or credentials were changed during this task.

## Prepared synthetic full E2E acceptance matrix — not executed

Run only after the durable gate and isolated callback host are implemented. Use an existing dedicated test database with synthetic recruiter/candidate/job/interview/booked-slot data and the approved test fixture cleanup. Remove production dispatcher/AI workers; use a manually invoked isolated adapter or signed synthetic sender. Never create/drop databases or apply schema. Fake outputs must go only to synthetic interviews in that test host.

| Test | Required observed result |
| --- | --- |
| Approved event delivery | Durable acceptance before exact 200; one fake invitation receipt, no calendar and no unsupported invitation callback |
| Confirmed booking delivery | Durable acceptance before 200; one fake calendar + one fake confirmation; signed InterviewCalendarCreated callback to isolated host -> 200 and matching persisted metadata |
| Sequential and simultaneous duplicates | Same outbox event ID, fresh timestamps/signatures, and changed invitation expiry/token cause no additional fake effects |
| Conflicting reuse | Same ID with changed interview/type/slot identity rejected; no overwritten acceptance or effects |
| Restart after acceptance | Stop/restart n8n after persisted acceptance before fake effects; accepted unfinished job recovered exactly once |
| Crash windows | Crash after individual fake effect completion but before workflow completion/ack; persist effect receipt, resume remaining work, no duplicate fake receipt |
| Callback retry | Drop response after test-host metadata commit; resend exact semantic callback with fresh signature -> 200/no second mutation; changed semantic callback -> 409 |
| Invalid callbacks | Tampered bytes/signature/timestamp -> 401; invalid slot -> 400; nonexistent interview -> 404; disabled callback host -> 503 |
| Failure and acknowledgment | Persist/ledger failure -> 5xx without acceptance; transient callback failure retains unfinished work; 201/202/204 are never treated as acceptance |
| Candidate booking concurrency | Real existing test fixture books a slot atomically and enqueues only one confirmed event; competing selection -> 409 |

Record runtime version/import IDs, HTTP status, ledger/effect receipts before and after restart, callback test-database metadata/log rows, and zero real Google actions. Assertions must observe persistence and effect counts, not just node success. This matrix is a prepared test specification; actual n8n/CVFlow E2E remains UNVERIFIED.

## Documentation references and learnings

Official [Webhook documentation](https://docs.n8n.io/integrations/builtin/core-nodes/n8n-nodes-base.webhook/) distinguishes registered test/published URLs and explicit response mode. Inspected [Webhook implementation](https://github.com/n8n-io/n8n/blob/master/packages/nodes-base/nodes/Webhook/Webhook.node.ts) supplies raw-body binary data; [Respond to Webhook implementation](https://github.com/n8n-io/n8n/blob/master/packages/nodes-base/nodes/RespondToWebhook/RespondToWebhook.node.ts) lists supported exported node version 1.4. These sources inform artifact preparation, not proof of compatibility with an unavailable installation.

AGENT LEARNINGS APPLIED:

- LEARN-001 — separate artifact verification from blocked runtime completion; do not label F2 PASS.
- LEARN-002 — execute adversarial HMAC/timestamp/raw-byte checks before describing those harness results as verified.
- LEARN-006 — assert actual outputs and refusal behavior; prepared runtime matrix and absent n8n imports do not count as executed tests.

NEW LEARNING CANDIDATES: None requiring a repository learning entry. AGENT_LEARNINGS.md was not modified.

STOP: F1/F2 report delivered. Google OAuth and live Gmail/Calendar integration remain outside scope.
