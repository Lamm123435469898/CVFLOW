# Thực thi automation local sau khi dọn ổ C — 30/10/2026

## Kết luận hiện tại

**Đã hoàn thiện source và kiểm thử độc lập cho bước tạo/phê duyệt phỏng vấn trên React, cùng adapter HMAC/SQLite và workflow synthetic. Chưa hoàn tất tích hợp n8n thật.** Các lượt cài đều timeout; CLI version xác nhận bản cài thiếu module package. Không có email, lịch hay callback thật được gửi. Không còn tiến trình cài của task chạy ngầm.

Kết quả mới đã thực thi:

| Bộ kiểm tra | Kết quả | Evidence |
|---|---|---|
| Tool workflow/showcase/adapter/SQLite |41 PASS, 0 FAIL|`scratch/n8n-runtime-evidence/offline-final.tap`|
| Frontend API/contracts/account/limits |37 PASS, 0 FAIL|`frontend-interviews-green.tap` trong cùng thư mục|
| Browser tạo/phê duyệt phỏng vấn |4 PASS, 0 FAIL|`scratch/interview-planning-frontend-2026-10-30/interview-browser-receipt.json`; HTTP giả lập, không PostgreSQL/n8n|
| Browser race/privacy regression |8 PASS, 0 FAIL|`scratch/n8n-runtime-evidence/candidate-races-regression.tap`|
| Vite build cuối |PASS|Bundle riêng `scratch/interview-planning-frontend-2026-10-30`, JS `index-DIZjrD7o.js`; không xóa bundle cũ, không deploy|
| Installer/launchers |Syntax PASS; metadata guard DENIED đúng bản cài dở|Chưa phải runtime acceptance|

Không cộng rerun thành tổng test của project. Không rerun .NET/PostgreSQL suites trong nhánh này và không gọi kết quả lịch sử là kết quả mới.

## Mục tiêu và phạm vi

Người dùng duyệt cài n8n local và storage riêng, rồi yêu cầu tự lên kế hoạch/thực hiện task dài. Kế hoạch: cài runtime → import/publish workflow synthetic trên profile mới → nhận HTTP thật qua n8n → kiểm HMAC raw bytes/SQLite → rehearsal/report. Không gọi Google/email/AI thật, không OAuth, không public, không thay database ứng dụng hay dữ liệu n8n cũ. Không bật dispatcher chung.

Sau khi operator dọn C, metadata đầu lượt: C10545MiB, D86280MiB. Đã chạy lại `tools/n8n/install-local.ps1` với pin n8n2.45.6/Node24.22.2; cache/temp/profile trênD. Các warnings ERESOLVE/deprecation được giữ là giới hạn dependency, không giả thành installPASS. Kết quả cuối bổ sung bên dưới.

## Source mới / sửa trong lượt này

- `tools/n8n/fixture-service.cjs`: adapterHTTPloopback, chỉ fixture IDs cố định; HMAC-SHA256timestamp.rawbytes, window300s, boundbody và deadlines. Ledger không nhận production outbox IDs. Không đọcsecret từenv/vault; keysynthetic tạm trong RAM củaprocess. Chỉ tạo fakeeffectrecords, không externalprovider.
- `tools/n8n/fixture-service.test.cjs`: test HMAC/tamper/stale/nonfixture; HTTPthật8duplicateconcurrent, SQLitecounts, close/reopen.
- `tools/n8n/build-local-durable-workflow.cjs` và `integrations/n8n/03-local-durable-synthetic.json`: inactiveexport, nativeWebhook(rawBody)→HTTPRequestfixed127.0.0.1:5677→Respond. Không Code node đọc environment; không sửa ingress00 đangblocked.
- `tools/n8n/runtime-demo.html`, `run-runtime-demo.cjs`: điều khiển syntheticfixture qua webhookfixed127.0.0.1:5678; response chưa được xác minh thì báouncertainty, khôngautoresend; córead-onlyrefresh, khôngreset/xóaSQLite.
- `tools/n8n/local-runtime.ps1`: actions import/publish riêng **chỉ workflowIDcvflowLocalDurableSynthetic**; khôngbulkpublish. ProfileACL mới cho currentowner, approvedADMINsid1002,SYSTEM,Administrators; không chỉnhACLoldn8n-data. Những action chưa thực thi không được tính làverified.

## Evidence đến thời điểm cập nhật

| Kiểm tra | Trạng thái | Giới hạn |
|---|---|---|
| Adapter+ledger test mới nhất |9 PASS / 0 FAIL / 0 SKIP|HTTP Node client local và SQLite thật; không phải n8n |
| Regression tools tổng hợp |41 PASS / 0 FAIL / 0 SKIP|`scratch/n8n-runtime-evidence/offline-final.tap`; gồm workflow checks, showcase, adapter và ledger; không cộng các lượt rerun |
| Export03generation |exit0|Chưa chứng minh schema hợp runtime |
| C đã đủ để retry |VERIFIED ở lượt kiểm|Không đảm bảo diskspace tương lai |
| n8n install lượt đầu sau dọn C |TIMEOUT|15 phút; launcher báo cleanup chưa xác nhận trong 10 giây. Kiểm tra độc lập sau đó không còn Node process |
| n8n install lượt điều chỉnh |TIMEOUT|Ưu tiên cache, maxsockets=5, timeout fetch30 giây, tổng deadline20 phút; không force/legacy-peer-deps |
| n8n install lượt 45 phút |TIMEOUT|CLI probe sau đó thiếu ../package; không tiếp tục retry |
| n8nworkflowexecution |NOT VERIFIED|Chưa claimend-to-end |
| React tạo/phê duyệt qua contract API |IMPLEMENTED + MOCK HTTP VERIFIED|Chưa có fresh PostgreSQL/API acceptance cho UI mới |
| MainCVFlowUI/API→n8n |BLOCKED / NOT VERIFIED|Fixture event không phải real recruiter approval; n8n chưa chạy |
| Gmail/Calendar/callback thật |NOT EXECUTED|OAuth và liveproof riêng |

SQLite dùng file riêng ngoài database ứng dụng, WAL+synchronous FULL và unique keys cho event/effect. Fake effects là các bản ghi trong SQLite; không bảo đảm exactly-once Gmail. Tám request đồng thời qua một Node event loop không thay kiểm thử nhiều host, mất điện, OS crash hoặc kết quả provider không chắc chắn.

## Ranh giới quan trọng

Luồng03 là **synthetic-only runtime acceptance**, không phải triển khai durableproductioningress. `/synthetic-raw-delivery` kiểm signature bằng keytạm, chỉ nhận fixedfixtureevent/interviewIDs, không lưu rawtoken vào ledger. Key đổi khi startprocess; client trangdemo ký bằng keyRAM hiện tại, không đưa key ra browser. Signature/rawbody có thể đi qua bộ nhớ n8n; settings tắt lưu executiondata; chưa chứng minh zeroexposure mọi OSlog/heap.

NativeHTTPnode chỉ gọi URLliteral loopback, không theo URLinput. Không nới SSRF/global env controls để qua test. Nếu runtime không hỗ trợrawbinary/parameters, phải sửa theo source/version được cài và test lại, không dùng reserialize JSON trước signaturecheck.

## Mở demo sau khi runtime được xác minh

Hai tiến trình riêng dự kiến: launcher `local-runtime.ps1 -Action Start` và Node24 `run-runtime-demo.cjs`, sau khi import/publish workflow03. UI `http://127.0.0.1:5677/demo`, editorn8n `http://127.0.0.1:5678`. Đây là hướng dẫn có điều kiện, chưa khẳng định chúng đanglisten.

Không yêu cầu operator OAuth cho tới khi local pipeline chạy và có secretcustody/unknownprovideroutcomeplan. MainReactapproval/booking UI chưa được nối chỉ vì UI5677chạy được. Khôngfabricate C/D/Ephases.

Các lệnh dự kiến sau khi installer exit0, dùng pwsh7 đã có (không chạy hết một chuỗi nếu bước trước fail):

```powershell
Set-Location D:\CVFlow
& 'C:\Users\ADMIN\.cache\codex-runtimes\codex-primary-runtime\dependencies\native\powershell\pwsh.exe' -NoProfile -File .\tools\n8n\local-runtime.ps1 -Action Version
# Chỉ tiếp tục sau version/import proof; không đọc secrets hoặc dùng profile cũ.
& 'C:\Users\ADMIN\.cache\codex-runtimes\codex-primary-runtime\dependencies\native\powershell\pwsh.exe' -NoProfile -File .\tools\n8n\local-runtime.ps1 -Action ImportDurableSynthetic
& 'C:\Users\ADMIN\.cache\codex-runtimes\codex-primary-runtime\dependencies\native\powershell\pwsh.exe' -NoProfile -File .\tools\n8n\local-runtime.ps1 -Action PublishDurableSynthetic
```

Nếu các bước trên đã được xác minh, chạy `-Action Start` trong terminal riêng rồi kiểm healthz của đúng process. `runtime-acceptance.cjs` sở hữu adapterport5677 khi chạy; không đồng thời chạy `run-runtime-demo.cjs` cùng port. Chỉ sau acceptance và cleanup, mở adapter demo trong terminal riêng. Không kill listener không thuộc test để giành port.

Các lệnh là kế hoạch phục hồi có thể review, chưa phải receipt đã thực thi. Chưa hướng dẫn OAuth hoặc tạo account thay operator. Nếu UI yêu cầu owner setup, operator tự tạo ở local editor, không gửi mật khẩu vào chat.

## Learnings áp dụng

LEARN-001/002/006: táchcompiler/JSON/adapter/n8nruntime/productionproof. LEARN-003: private workspacecache/temp, khôngdọnuserfiles. LEARN-007: scopedfixturestate, khôngresetapplicationDB. Không sửaAGENT_LEARNINGS tự động.

## Findings và giới hạn mới

- Log npm của lượt timeout ghi nhiều cache-miss tarball tải khoảng686–776giây và cóFETCH_ERROR. Đây là bằng chứng tải dependency chậm; chưa xác định nguyên nhân mạng/IO cụ thể. Không tiếp tục coi disk-full là nguyên nhân duy nhất khi C đã được dọn.
- Lượt điều chỉnh20phút cũng timeout; kiểm sau đó PID1000 không còn, C9678MiB. Log mới có tarball982–1079giây. Đã bắt đầu thêm một lượt giới hạn45phút, ownedPID34752, tiếp tục dùngcache và giữ checks. Nếu vẫn không hoàn tất, dừng nhánh install; không lặp vô hạn hay tự đổi runtime/version/disablecontrols.
- Sửa lỗi launcher argument grouping bằng `List[string[]]`; tránh `switch` output bị unwrap rồi chạy mỗi argument thành một lệnh. Đây là finding từ source/control-flow, chưa phải bằng chứng CLI n8n đã chạy.
- Thêm `runtime-acceptance.cjs`:4 nhóm kiểm actual n8n HTTP, signature/timestamp/nonfixture rejection, duplicate và adapter reopen. File đã syntax-check, chưa thực thi trước khi runtime/publish sẵn sàng. Không tự tính test chưa chạy làPASS.
- Bộ native workflow không chạy Code node hoặc lấy env secret. Profile mới vẫn chặn env access trong Code node; các workflow cũ tham chiếu testsecret không tự được coi tương thích runtime.
- Đã đọc lại `InterviewApplicationService` và dispatcher: service dùng Job/interview authorizer; dispatcher tạo token và kiểm Shortlist cho InterviewApproved. Chưa chạy backend integration trong task này và không sửa business policies. Main frontend chưa nối chỉ nhờ synthetic webhook này.
- Các khoảng trống UI, dữ liệu recipient/slot và live-provider state được ghi riêng ở `automation_integration_gaps_vi.md`; không nói bật OAuth là đủ hoàn tất luồng thật.
- `local-automation.ps1` là launcher mới cho adapter/acceptance với child env allowlist, tránh truyền nguyên môi trường chứa application secrets sang process demo. Syntax PASS; runtime acceptance chưa chạy trước khi install/import sẵn sàng.

## Kết quả cuối nhánh cài đặt

Lượt 45 phút cũng TIMEOUT, shell exit1; installer báo cleanup chưa xác nhận trong 10 giây. Kiểm tra độc lập sau đó không còn owned PID34752. Không mở thêm lượt cài. C vẫn khoảng9650MiB: không yêu cầu operator dọn tiếp và không đổ lỗi disk-full cho mọi lần thất bại.

Đã thử đúng một lần `local-runtime.ps1 -Action Version` trên bản cài dở: child PID28904 exit1, `MODULE_NOT_FOUND: ../package` từ n8n/bin/n8n; kiểm tra sau đó không còn PID28904. Bản cài không có package.json hoàn chỉnh. Không tự viết/copy package.json để ép chạy. Launcher đã thêm preflight metadata name/version để chặn sớm trường hợp này. Profile mới được tạo/áp DACL trong lần probe, nhưng n8n chưa khởi tạo database hoặc chạy server được xác minh; không đọc generated config hay vault.

**Runtime n8n / import / publish / end-to-end: BLOCKED.** Workflow03 vẫn inactive trên file; chưa có proof import vào n8n. Acceptance file chưa chạy. Chỉ port loopback ngẫu nhiên của các HTTP test đã được mở rồi đóng; chưa giữ n8n/adapter server chạy. Không callback/Gmail/Calendar, không update HBA/schema ứng dụng, không khởi động WSL/Docker/relay.

Quyết định bước tiếp theo cần thông tin: xác định runtime Docker/n8n cũ mà operator nhớ đã cài hoặc chẩn đoán tải/giải nén npm trên Windows. Không tự cài Docker Desktop/Visual Studio, đổi registry, tắt antivirus hoặc bỏ peer-dependency checks. Phần source/UI và kiểm thử độc lập vẫn được hoàn thiện trong task này.

## React đã nối gì?

- `frontend/src/api.js`: thêm createInterview và approveInterview, dùng đúng route/DTO hiện có. Lỗi422 có thông báo tiếng Việt riêng về Shortlist. Không tự phê duyệt sau create và không tự retry.
- `frontend/src/InterviewPanel.jsx`: form một slot theo múi giờ trình duyệt, gửi UTC; tạo đề xuất rồi phê duyệt riêng. Chỉ báo đã xếp hàng, không giả trạng thái Sent. Chặn acknowledgement sai Job/candidate/slot hoặc thiếu ID; giữ trạng thái chưa rõ khi server5xx/mất response.
- `frontend/src/RecruiterWorkspace.jsx`: nút Chuẩn bị phỏng vấn trên kết quả review; plan được giữ theo candidate trong Job view để tránh bấm lại tạo/approve sau lỗi trong cùng view. Đổi actor/Job làm remount, không lưu dữ liệu phỏng vấn vào localStorage.
- UI không thay quyền backend hoặc chính sách Shortlist. Không thêm endpoint đọc trạng thái hay tự suy ra thư đã gửi. Reconciliation sau reload vẫn thiếu; state trong view không phải idempotency bền vững.

Tests mới: `frontend/tests/interviews.test.mjs` (red3FAIL trước implementation, green sau đó); `interview-planning.mjs` (4case browser). `candidate-races.mjs` chỉ chỉnh flags của headless harness để chạy regression trên môi trường này.

Browser lượt đầu0PASS/4FAIL dừng ở fixture switch-live trước khi tới ca phỏng vấn; failure được giữ tại `scratch/n8n-runtime-evidence/interview-browser-first-failure.json`. Diagnostic xác nhận timeout ở switch-live. Lượt kiểm lại với GPU tắt trong headless harness:1case chẩn đoán PASS rồi đủ4case PASS, không force click hay nới security gate. Chưa chứng minh root cause của timeout là GPU. Đây không được tính thành bốn lỗi production đã sửa.

Sau đổi câu chữ giao diện, bundle đã build lại và4case browser chạy lại PASS trên bundle cuối. Regression8case chạy trên cùng logic trước thay câu chữ. Không giả đó là live backend/Google acceptance.

## Bàn giao

Main host5090 chưa được bật hay deploy bundle mới. Ảnh `interview-eligibility.png` trong bundle riêng là minh chứng HTTP giả lập, không phải thao tác trên dữ liệu người dùng. Workflow03 chưa import/publish; UI5677 cũng chưa được giữ chạy vì không có runtime n8n hợp lệ để kiểm chứng.

Lượt metadata cuối: không có process34752/28904; lệnh listener5677/5678 không trả matching record. C khoảng9605MiB, D84841MiB. Không kết luận PostgreSQL connectivity từ các quan sát OS này. Không cần operator dọn thêm C cho lỗi đang gặp.

## Follow-up install attempt after warm-cache review — 2026-10-30

A further run of `tools/n8n/install-local.ps1` reused the isolated npm cache and retained its 45-minute deadline. npm progressed through dependency resolution and emitted peer/deprecation warnings, but the script exited 1 at its timeout with `owned process cleanup UNVERIFIED`. Independent OS checks immediately afterward found no process with installer PID 5364 and no Node processes. The expected `D:\CVFlow\.local\n8n-runtime\node_modules\n8n\package.json` is absent, so the runtime is still incomplete. No n8n server, workflow import/publish, adapter or demo was started. The attempt used only the separate D: runtime/cache paths; the old `D:\n8n-data\.n8n` store was not accessed.

This does not establish whether npm spent the time downloading, extracting or resolving dependencies; the terminal output alone is insufficient to identify the bottleneck. Do not claim n8n available or retry the same 45-minute install as though it were a new remedy. Next work needs a targeted diagnosis of Windows npm I/O/network progress or a verified existing n8n runtime path. No registry change, dependency-check bypass, Docker installation or security-control change is approved by this result.

## Existing D:\n8n-data path clarification — 2026-10-30

Follow-up after the operator noted n8n may be installed on D:. Read-only path metadata shows `D:\n8n-data` contains `.n8n` user data and `.cache`; `.cache\n8n` contains only a `public` directory. No `package.json`, `n8n.cmd`, `n8n.exe`, or `node_modules\n8n` was found at the checked D:\n8n-data runtime locations. The `.n8n` directory has database/config/log filenames, which were not opened. This proves an existing n8n data store is present, but does not prove the n8n executable is installed there. Preserve this data; do not point the fresh runtime profile at it or migrate it without a separate plan.

## Existing n8n runtime discovery and isolated synthetic acceptance — 2026-10-30

The operator's correction was right: an installed n8n runtime exists at `D:\npm-global\node_modules\n8n`, with `D:\npm-global\n8n.cmd`; its package metadata and non-server `--version` command both report 2.22.6. Node `D:\node.exe` is compatible with the package's declared `>=22.16` engine. `D:\n8n-data` is the existing user-data location (`.n8n` and `.cache`), not where the executable package was found. Its database/config/log files were not opened. All new CLI actions used a separate ACL-restricted profile at `D:\CVFlow\.local\n8n-profile-existing-2.22.6`.

Workflow `cvflowLocalDurableSynthetic` was imported and then published in that isolated profile. A CLI export confirmed exactly one workflow there, active, with Webhook, HTTP Request and Respond nodes. The two inactive manual fake email/calendar workflows were not confirmed imported. The updated synthetic acceptance against n8n 2.22.6 passed 4/4: approved and booking duplicate deliveries, rejection of tampered/stale/non-fixture messages, and adapter SQLite reopen/concurrent duplicate handling. It reported `realEffects=false`; no Gmail/Calendar or CVFlow database was used, and `mainCvflowIntegrated=false`.

The first acceptance attempt was BLOCKED at health. Static inspection found `local-automation.ps1` cleared the child environment without preserving the three OS variables used by the n8n launcher; it now passes only `SystemRoot`, `ComSpec`, and `USERPROFILE` in addition to its explicit Node/temp path. After that correction the isolated acceptance passed.

**External-call finding:** while the n8n server ran on loopback, version 2.22.6 attempted to refresh `https://api.n8n.io/api/mcp-servers`; the request timed out and logged a failure. No successful response was observed, but the attempt means this session cannot claim “no outbound request.” Installed source `dist/modules/mcp-registry/registry/mcp-registry.service.js` calls `refreshFromApi('startup')` during initialization. A targeted search of this package's config/source did not find a verified environment switch to disable that call. The server was stopped; independent process/listener inspection confirmed port 5678 closed. `tools/n8n/existing-runtime.ps1` now blocks `Start` while this behavior remains unmitigated. Do not restart this version until a supported offline control is established or the operator separately approves the external registry request.

Changed source files this follow-up: new `tools/n8n/existing-runtime.ps1`; `tools/n8n/local-automation.ps1` now preserves the three OS environment variables above. No application, database, schema, credential, old n8n data, HBA, OAuth or provider files were changed. Workflow `cvflowLocalDurableSynthetic` remains active only in the isolated local SQLite profile; the n8n process is stopped. Main dispatcher, live email and calendar remain untested and disabled.

## MCP registry startup mitigation review — 2026-10-30

A supported control is now identified for the installed 2.22.6 package. Its bundled `@n8n/backend-common` module configuration declares `N8N_DISABLED_MODULES` as a comma-separated module list; the exact installed module registry includes `mcp-registry` in its default set and filters any disabled module out before loading it. The `mcp-registry` module's initialization loads `McpRegistryService`, whose startup hook calls `refreshFromApi('startup')`. This ties the observed startup request to a module that this exact runtime can exclude through its supported module setting.

`tools/n8n/existing-runtime.ps1` now passes `N8N_DISABLED_MODULES=mcp-registry` into its cleared child environment and no longer blocks the Start action. This disables the MCP registry module only; it does not disable the core workflow engine or the separate `mcp` module. The workflow runtime still has to be verified after a separately authorized start. Static PowerShell parsing passed. No n8n process was started during this mitigation review, and the prior observed outbound attempt remains part of the history.

Evidence used: installed package files `node_modules/@n8n/backend-common/dist/modules/modules.config.js`, `.../modules/module-registry.js`, `dist/modules/mcp-registry/mcp-registry.module.js`, and `dist/modules/mcp-registry/registry/mcp-registry.service.js`; official module system guide: https://github.com/n8n-io/n8n/blob/master/scripts/backend-module/backend-module-guide.md. The official guide documents `N8N_DISABLED_MODULES`; the exact `mcp-registry` name and its startup effect are confirmed from the installed 2.22.6 source. This is strong static evidence for the mitigation, not runtime proof that no outbound traffic occurs.

Next boundary: start only the isolated n8n profile with `N8N_DISABLED_MODULES=mcp-registry`, then verify local health and the synthetic workflow. Before that start, the operator should explicitly accept that runtime verification can produce local startup logs and state in the isolated profile. Do not enable Gmail, Calendar, public access, the main CVFlow dispatcher, or any provider credentials.

## Isolated local runtime resumed — 2026-10-30

After setting `N8N_DISABLED_MODULES=mcp-registry` in the isolated launcher, the existing n8n 2.22.6 profile was started on `127.0.0.1:5678`. The owned process is `D:\node.exe` (PID 32016); local `/healthz` returned HTTP 200. Startup logs did not show the prior MCP registry refresh error. This is not packet-capture proof that the runtime makes no outbound requests; the specific module responsible for the previously observed registry call is excluded by the supported, version-confirmed module setting.

The two fake workflows were imported, then exported for verification. The isolated SQLite profile contains exactly three workflows: `cvflowLocalDurableSynthetic` (active) and `cvflowLocalFakeInvitation` / `cvflowLocalFakeBooking` (both inactive manual-trigger workflows). No workflow was executed in this step. The invitation fake contains only synthetic `.invalid` recipient/URL data and returns `sent:false`; the booking fake returns `created:false` and `sent:false`. The callback node is preview-only and would need the synthetic test key in the child environment, which remains cleared; do not weaken `N8N_BLOCK_ENV_ACCESS_IN_NODE` or add a key just to make it run.

Startup emitted task-runner warnings: Python 3 is absent, and the internal JS runner connection reported an expired grant token/403 at `127.0.0.1:5679`. This may block manual execution of the fake Code-node workflows. It does not change the health result, but execution has not been accepted. No OAuth, Gmail, Calendar, main CVFlow dispatcher, database, or real provider action was enabled. The n8n editor is currently available on loopback at `http://127.0.0.1:5678`.

## Task-runner follow-up and current handoff — 2026-10-30

The first server start showed an internal JS task-runner 403 after its default grant token expired during startup. The exact installed config exposes `N8N_RUNNERS_GRANT_TOKEN_TTL`; the isolated launcher now sets it to 120 seconds. After restarting the owned service, health again returned HTTP 200. The captured startup output still warns that Python 3 is absent; no JS-runner 403 appeared in the captured startup output after the TTL change. This does not prove Code-node execution.

A one-off CLI attempt to execute `cvflowLocalFakeInvitation` exited 1 without stdout/stderr from the CLI wrapper. The isolated n8n audit event logs contain no execution event for that fake workflow, so it is not counted as executed or passed. The temporary execution CLI action was removed from the launcher to keep it small. The fake invitation and booking workflows remain imported but inactive. No workflow-level fake Gmail or Calendar action was performed.

Fresh local verification: PowerShell parser `PASS`; `/healthz` HTTP 200; owned `D:\node.exe` PID 17756 still running. Main dispatcher and real provider integrations remain off. Current UI: http://127.0.0.1:5678. Next safe operator step is to open that URL and complete local owner setup if prompted; then inspect the inactive fake workflows before any manual execution. Do not activate or execute them until the Code-node runner is verified. n8n stays bound to loopback by the launcher.

## Fake booking workflow cleanup and import verification — 2026-10-30

The user manually executed `CVFlow FAKE Approved Interview Invitation` in the local UI and reported the expected `fakeGmail.sent: false` result. This is UI-level evidence for that one synthetic path; no real mail was sent.

For the booking fixture, removed the `$env.CVFLOW_N8N_TEST_SECRET` dependency from its callback preview. The preview now emits the documented callback path and body shape, marks `hmacRequired=true` and `signatureIncluded=false`, and explicitly does not send. This is only a synthetic preview; the backend HMAC contract remains unchanged. The workflow stays inactive and contains no HTTP Request node. The first import correctly failed after a node rename left a stale connection name; the edge was fixed, and a subsequent n8n import/export succeeded. Export confirms `cvflowLocalFakeBooking` exists, is inactive, has four Code nodes, zero HTTP nodes, and zero environment-variable references.

Verification now: PowerShell parser PASS; workflow JSON parse and connection-target validation PASS; n8n import/export PASS; local health HTTP 200. Booking execution remains pending the user's manual UI test. A previous n8n CLI execution attempt exited 1 and produced no workflow audit event; it is not counted as a run or PASS.

AGENT LEARNINGS APPLIED
- LEARN-006 — counted only the reported actual invitation execution and kept booking unverified until it executes; import/static checks alone do not establish runtime success.

NEW LEARNING CANDIDATES
- None.

## Booking fake workflow runtime result — 2026-10-30

The operator executed the updated booking workflow in the n8n UI and supplied its output. Observed: `fakeCalendar.created=false`, `fakeGmail.sent=false`, and `callbackPreview.sent=false`; callback path/body were produced, `hmacRequired=true`, and no signature was included. The recipient and URLs are synthetic `.invalid` values. This verifies the local Code-node path and fake effect guards for the current workflow definition; it does not verify HMAC signing, HTTP callback delivery, API persistence, or real calendar/email effects.

## Đối chiếu hợp đồng CVFlow thật sau khi hai fake flow chạy — 2026-10-30

- `N8nOptions.IsEnabled` mặc định `false` (`src/CVFlow.Infrastructure/Automation/N8nOptions.cs`); API chỉ đăng ký dispatcher khi `Workers:Enabled` true (`src/CVFlow.Api/Program.cs`). Không bật dispatcher trong lần chạy này.
- Outbound `N8nAdapter` POST envelope `{eventId,eventType,payload}` tới URL cấu hình và ký raw JSON bằng `x-cvflow-timestamp` + `x-cvflow-signature` (`src/CVFlow.Infrastructure/Automation/N8nAdapter.cs`). Dispatcher event approval tạo InvitationUrl có bearer token vào payload gửi n8n (`src/CVFlow.Api/Workers/InterviewOutboxDispatcherWorker.cs`), vì vậy execution/log retention phải tiếp tục bị chặn và payload không được ghi vào ledger.
- Callback API là `POST /api/webhooks/n8n/interview-events`; callback cần HMAC hợp lệ, event `InterviewCalendarCreated`, InterviewId, slot đã đặt, CalendarEventId và HTTPS MeetingUrl (`src/CVFlow.Api/Controllers/N8nWebhooksController.cs`). Booking fake preview khớp trường body/path nhưng cố ý thiếu timestamp/signature và không gọi API.
- `integrations/n8n/00-guarded-ingress.json` hiện phụ thuộc `$env.CVFLOW_N8N_TEST_SECRET` trong Code node và kết thúc `503 DURABLE_DEDUPLICATION_NOT_CONFIGURED`; launcher chặn Code node đọc environment. Không nhập/kích hoạt ingress này để nhận dispatcher thật.
- Workflow `03-local-durable-synthetic` và SQLite adapter được giới hạn vào fixture UUID/event; không được trỏ dispatcher thật vào adapter này. Source audit cũng cho thấy approval envelope chưa có recipient email, confirmation payload chỉ có SlotId/Action chứ không có thời gian slot. Chưa được phép tự mở rộng PII gửi n8n hoặc đoán nguồn lịch.

Kết luận: cả hai fake UI workflows đã chạy, nhưng CVFlow outbox → n8n thật vẫn BLOCKED có chủ ý. Trước khi nối cần một ingress durable không log bearer token, secret custody tương thích với env-access block, và nguồn được phê duyệt cho recipient/slot details. OAuth chưa phải bước kế tiếp.

## Kiểm thử synthetic qua adapter C# thật — 2026-10-30

Thêm harness riêng trong `tools/n8n/csharp-adapter-harness/` và runner `tools/n8n/runtime-csharp-adapter-acceptance.cjs`. Harness gọi trực tiếp `CVFlow.Infrastructure.Automation.N8nAdapter`, gửi qua webhook workflow `03-local-durable-synthetic` đang chạy ở n8n loopback, rồi xác nhận ledger SQLite của fixture adapter. Khóa HMAC ngẫu nhiên chỉ được giữ trong bộ nhớ và truyền một lần qua stdin pipe; không đặt trong command line, environment, source, database hay receipt. Fixture chỉ dùng payload/UUID cố định từ `integrations/n8n/synthetic-events.json`.

Restore của project mới chỉ dùng nguồn package cục bộ `C:\Users\ADMIN\.nuget\packages`; build `Debug --no-restore` thành công với 0 warning/0 error. Acceptance cuối cùng: **2 PASS, 0 FAIL, 0 BLOCKED**. Nhóm một xác nhận adapter gửi bốn request đã ký cho hai event (mỗi event gửi hai lần) và workflow trả acknowledgement. Nhóm hai xác nhận event ngoài fixture bị từ chối, ledger chỉ giữ 2 event/3 hiệu ứng fake, `realEffects=false`. Temp SQLite directory được đóng và xóa; kiểm tra sau lượt chạy thấy không còn thư mục test riêng hoặc listener port 5677.

Một lượt harness đầu trả HTTP 401 vì chính fixture chuyển byte khóa tùy ý qua UTF-8, làm thay đổi khóa; không dùng kết quả đó làm bằng chứng lỗi adapter. Chuyển fixture sang khóa ngẫu nhiên ASCII và giữ cùng luồng stdin đã làm acceptance đạt. Đây là lần kiểm tra adapter thật đầu tiên qua n8n, nhưng phạm vi vẫn chỉ là mã adapter + workflow local + SQLite synthetic.

**Giới hạn:** không gọi CVFlow API, outbox dispatcher, PostgreSQL, Gmail, Calendar hoặc callback API; không kiểm chứng email/calendar thật, chất lượng dữ liệu recipient/slot, secret custody cho production, crash recovery/uncertain outcome của dispatcher hay tích hợp frontend. `N8nOptions.IsEnabled` vẫn mặc định false và worker không được bật. Không suy rộng kết quả này thành production-ready hoặc exactly-once external side effects.

Files mới: `tools/n8n/csharp-adapter-harness/CSharpAdapterHarness.csproj`, `tools/n8n/csharp-adapter-harness/Program.cs`, `tools/n8n/runtime-csharp-adapter-acceptance.cjs`. Build outputs và assets được tạo trong thư mục `obj/bin` riêng của harness; không sửa application source/configuration.

## Backend event contract — recipient và booked time, không bật dispatcher — 2026-10-30

Đối chiếu PRD xác nhận luồng phỏng vấn sau khi recruiter duyệt phải gửi thư mời; sau khi ứng viên chọn slot, hệ thống tạo Calendar event và gửi thư xác nhận. Event cũ chưa đủ dữ liệu cho các hiệu ứng này: `InterviewApproved` chỉ có URL mời sau khi worker bổ sung token, CandidateId và JobId; `InterviewConfirmed` chỉ có InterviewId, SlotId, Action.

Đã thêm `InterviewAutomationDetails` và `IInterviewPersistence.GetAutomationDetailsAsync`. `InterviewPersistence` đọc email từ Candidate; khi có SlotId thì chỉ trả slot có cùng InterviewId ở trạng thái Booked. Worker bổ sung `RecipientEmail` cho hai event và `StartTimeUtc`/`EndTimeUtc` cho event xác nhận. Không thêm dữ liệu recipient/time vào hàng outbox; invitation token vẫn chỉ được tạo tại thời điểm dispatch và không nằm trong outbox. Thiếu email, slot đã đặt hoặc thời gian khiến event fail ở contract/configuration trước HTTP; worker không tự suy diễn dữ liệu và không log PII.

Kiểm thử unit mới xác nhận outbound confirmation envelope chứa email cùng UTC slot times, và thiếu dữ liệu slot làm worker fail-closed trước HTTP. Test helper PostgreSQL đã được cập nhật để tạo slot booked cho event xác nhận, cùng integration assertion mới kiểm tra recipient/time được gửi nhưng không được lưu vào outbox. Những PostgreSQL integration assertions chỉ được biên dịch trong lượt này; **không được thực thi**.

Kiểm tra thực tế đã chạy: `dotnet test tests/CVFlow.Api.Tests/CVFlow.Api.Tests.csproj --no-restore --filter FullyQualifiedName~InterviewDispatcherWorkerUnitTests --configuration Debug` — **7 PASS, 0 FAIL, 0 SKIP**. Một lượt đầu có 1 assertion FAIL vì mock không cập nhật trạng thái outbox; mock đã được sửa theo hành vi persistence, rồi cùng filter chạy lại đạt 7/7. Không có PostgreSQL, API host, worker production, Gmail, Calendar hay callback live nào được gọi.

**Còn chặn trước tích hợp thật:** workflow `03-local-durable-synthetic` chỉ nhận fixture ID cố định và side effect giả; chưa được đổi thành workflow có Gmail/Calendar hoặc dùng dữ liệu tùy ý. Không có OAuth credentials và không bật dispatcher. PII/token-bearing event executions phải tiếp tục bị chặn cho tới khi log retention, credential custody và trạng thái side effect không chắc chắn sau crash được giải quyết. Chưa kiểm tra SQL translation của truy vấn projection mới hoặc chạy test PostgreSQL.

Files application thay đổi: `src/CVFlow.Application/Interviews/InterviewAutomationDetails.cs` (mới), `src/CVFlow.Application/Interfaces/IInterviewPersistence.cs`, `src/CVFlow.Infrastructure/Persistence/Repositories/InterviewPersistence.cs`, `src/CVFlow.Api/Workers/InterviewOutboxDispatcherWorker.cs`. Tests thay đổi: `tests/CVFlow.Api.Tests/Integration/Automation/InterviewDispatcherWorkerUnitTests.cs`, `AutomationPostgresTest.cs`, `InterviewOutboxDispatcherTests.cs`.

AGENT LEARNINGS APPLIED
- LEARN-003 — dùng cache package local và build scoped; không tự sửa user-level NuGet/temp state.
- LEARN-006 — chỉ tính 7 worker unit assertions đã thực thi; PostgreSQL test thêm mới không tính PASS.

NEW LEARNING CANDIDATES
- None. Lượt test đầu thất bại do fixture mock thiếu state transition; được sửa ngay trong test harness, không phải lỗi ứng dụng đã xác nhận.

## Synthetic outbox-to-n8n acceptance — cập nhật 2026-10-30

Harness cục bộ đã được nâng từ gọi riêng `N8nAdapter` lên chạy `InterviewOutboxDispatcherWorker` thật với persistence/decision fake trong bộ nhớ. Worker xử lý một fixture `InterviewApproved` và một fixture `InterviewConfirmed`, tạo invitation token giả, truy vấn delivery details giả, rồi gửi qua adapter HMAC thật đến workflow n8n loopback và SQLite sidecar tạm. Sau đó harness replay hai envelope đã capture qua adapter để kiểm tra dedup; event ID không thuộc fixture bị từ chối. Không có PostgreSQL, CVFlow API host, dữ liệu ứng viên thật hay Google credentials.

Contract fixture hiện xác nhận `RecipientEmail` là `candidate@example.invalid`; event confirmation phải mang `StartTimeUtc` và `EndTimeUtc` đúng ISO-8601 UTC với hậu tố `Z`. Sidecar chỉ lưu event identity/type và khóa hiệu ứng giả; PII và invitation token không được ghi vào ledger. Test harness chỉ in trạng thái boolean/category, không in body, recipient hoặc token. Workflow production vẫn chưa được tạo/bật; active workflow hiện tại tiếp tục khóa vào đúng fixture IDs.

Kết quả cuối: `runtime-csharp-adapter-acceptance.cjs` **2 PASS, 0 FAIL, 0 BLOCKED**; `InterviewDispatcherWorkerUnitTests` **7 PASS, 0 FAIL, 0 SKIP**; `fixture-service.test.cjs` **5 PASS, 0 FAIL**. Build harness: **0 warning, 0 error**. Mỗi acceptance runtime dùng temp SQLite riêng và runner xác nhận đóng service, xóa thư mục test; port 5677 không còn listener sau acceptance.

Một lượt end-to-end đầu bị từ chối do `DateTimeOffset.ToString("O")` sinh offset `+00:00`, trong khi contract fixture yêu cầu canonical UTC `Z`. Worker formatter được đổi sang `UtcDateTime.ToString("O")`; lượt end-to-end và worker unit tests sau sửa đều đạt. Đây là mismatch contract thật được phát hiện trong kiểm tra fixture, không phải lỗi PostgreSQL hoặc provider.

AGENT LEARNINGS APPLIED
- LEARN-003 — restore/build chỉ dùng local package cache; không sửa trạng thái NuGet cấp user.
- LEARN-006 — chỉ các suite thực sự chạy mới được tính PASS; PostgreSQL tests vẫn chưa chạy.

NEW LEARNING CANDIDATE
- Khi contract yêu cầu canonical UTC `Z`, `DateTimeOffset.ToString("O")` có thể giữ `+00:00`; dùng `UtcDateTime.ToString("O")` và assertion qua wire format để phát hiện mismatch.

Files thay đổi/được tạo trong tranche này:
- `src/CVFlow.Application/Interviews/InterviewAutomationDetails.cs` (mới)
- `src/CVFlow.Application/Interfaces/IInterviewPersistence.cs`
- `src/CVFlow.Infrastructure/Persistence/Repositories/InterviewPersistence.cs`
- `src/CVFlow.Api/Workers/InterviewOutboxDispatcherWorker.cs`
- `tests/CVFlow.Api.Tests/Integration/Automation/InterviewDispatcherWorkerUnitTests.cs`
- `tests/CVFlow.Api.Tests/Integration/Automation/AutomationPostgresTest.cs`
- `tests/CVFlow.Api.Tests/Integration/Automation/InterviewOutboxDispatcherTests.cs`
- `integrations/n8n/synthetic-events.json`
- `tools/n8n/fixture-service.cjs` và `fixture-service.test.cjs`
- `tools/n8n/csharp-adapter-harness/` và `tools/n8n/runtime-csharp-adapter-acceptance.cjs`
- Báo cáo hiện tại.

## Fake workflows aligned with dispatcher payload; PII exclusion checked — 2026-10-30

Đồng bộ generator và hai workflow fake để dùng `RecipientEmail` từ payload; booking flow kiểm tra và đưa `StartTimeUtc`/`EndTimeUtc` canonical vào preview của Calendar giả. Fixture chỉ chấp nhận `candidate@example.invalid` và hai thời điểm UTC tổng hợp cố định. Fake Gmail tiếp tục trả `sent:false`, Calendar trả `created:false`; callback là preview body không ký, đánh dấu `hmacRequired=true`, `signatureIncluded=false`, `sent=false`. Không có HTTP Request node, `$env` reference, OAuth credential hay provider action trong hai flow.

Kiểm thử mới đọc đúng các hàng `identity_json` của SQLite ledger tổng hợp do test vừa tạo: xác nhận email, invitation token, tên trường InvitationUrl và giờ slot không được ghi vào ledger. Test tự xóa đúng SQLite file/WAL/SHM và thư mục tạm riêng của nó. Đây là bằng chứng cho ledger fixture code, không phải bảo đảm về log/execution storage của mọi cấu hình n8n.

Kiểm tra offline: `node --test tools/n8n/verify-workflows.test.cjs tools/n8n/synthetic-ledger.test.cjs tools/n8n/showcase.test.cjs tools/n8n/fixture-service.test.cjs` — **42 PASS, 0 FAIL, 0 SKIP**. Lượt đầu sau khi sửa có 4 showcase FAIL vì import `crypto` còn cần cho SHA-256 artifact receipt đã bị bỏ; import được khôi phục và suite chạy lại sạch 42/42. `node tools/n8n/build-workflows.cjs` tạo lại ba workflow inactive và fixture; ingress vẫn trả blocker `DURABLE_DEDUPLICATION_NOT_CONFIGURED`.

Đã dùng action import có sẵn trên hồ sơ n8n local để cập nhật hai fake workflows, rồi export kiểm tra. `cvflowLocalFakeInvitation` (3 nodes) và `cvflowLocalFakeBooking` (5 nodes) đều inactive; export xác nhận recipient payload, slot UTC ở booking, không có HTTP node hoặc environment reference, callback preview không có signature. Chỉ kiểm tra import/export, không chạy lại workflow trong n8n UI ở lượt này. Workflow durable synthetic active tiếp tục giới hạn vào fixture; dispatcher production, Gmail/Calendar thật và OAuth vẫn tắt.

Files cập nhật trong lượt này: `tools/n8n/build-workflows.cjs`, `tools/n8n/verify-workflows.test.cjs`, `tools/n8n/synthetic-ledger.test.cjs`, `tools/n8n/showcase.cjs`, `tools/n8n/showcase.test.cjs`, ba artifact dưới `integrations/n8n/` (`01-approved-invitation.fake.json`, `02-booking-confirmation.fake.json`, `synthetic-events.json`) và báo cáo này. Import/export state được ghi trong profile isolated `D:\CVFlow\.local\n8n-profile-existing-2.22.6`.

Giới hạn tiếp theo: test ledger xác minh dữ liệu bền vững trong SQLite fixture, nhưng không chứng minh n8n không lưu execution data trên mọi phiên bản/cấu hình. Hai workflow fake đã import inactive, song cần chạy lại từng flow thủ công trong UI nếu muốn xác nhận runtime Code-node sau cập nhật. Chưa có email thật/OAuth cần đến; integration thật vẫn bị chặn bởi HMAC secret custody, execution-data retention/PII handling, durable production deduplication và approval riêng cho provider effects.

## Operator-confirmed runtime for updated fake invitation and booking — 2026-10-30

Người vận hành cung cấp output từ giao diện n8n cho hai workflow fake hiện tại. Invitation: node cuối trả `fakeGmail.sent=false`, recipient thuộc domain `.invalid`, và không có callback `InvitationSent` trong contract. Booking: node cuối trả `fakeCalendar.created=false`, `fakeGmail.sent=false`, recipient `.invalid`; thời gian bắt đầu/kết thúc khớp UTC `Z`; callback preview tới đúng route/body contract, `hmacRequired=true`, `signatureIncluded=false`, `sent=false`.

Đây là bằng chứng runtime do người vận hành cung cấp, không phải lần chạy lại độc lập từ harness. Chỉ ghi trạng thái tổng hợp; không lưu lại URL mời hoặc token. Kết quả xác nhận hai workflow giả đã hoàn tất node cuối và không thực hiện email, tạo lịch hay callback thật. Hai workflow vẫn inactive.

Kế tiếp: chuẩn bị thiết kế production ingress/inbox và xử lý unknown outcome. Chưa bật dispatcher; SQLite fixture ledger không đủ cho production hoặc nhiều instance. Chưa cần OAuth cho thiết kế này.

## Strict acknowledgement contract for outbound adapter — 2026-10-30

`N8nAdapter` trước đây coi mọi HTTP 200 là xác nhận thành công, kể cả body HTML/lỗi hoặc body không khớp event được gửi. Adapter nay chỉ chấp nhận phản hồi `application/json`, tối đa 16 KiB, có `accepted: true` và `eventId` khớp chính xác event gửi đi. Body thiếu/sai/malformed/quá cỡ không được coi là thành công; payload phản hồi không được ghi log. Synthetic fixture service nay trả eventId sau khi ledger chấp nhận, và n8n durable synthetic workflow chuyển tiếp trường này.

Kiểm thử: `dotnet test tests/CVFlow.Api.Tests/CVFlow.Api.Tests.csproj --no-restore --filter "FullyQualifiedName~N8nAdapterSecurityTests|FullyQualifiedName~InterviewDispatcherWorkerUnitTests" --configuration Debug` — **25 PASS, 0 FAIL, 0 SKIP**. Node offline tests `fixture-service`, `verify-workflows`, `synthetic-ledger` — **35 PASS, 0 FAIL**. Runtime `node tools/n8n/runtime-csharp-adapter-acceptance.cjs` — **2 PASS, 0 FAIL, 0 BLOCKED**, `realEffects=false`, `mainCvflowIntegrated=false`, `databaseUsed=false`; kiểm tra này gửi request qua adapter thật tới n8n loopback và SQLite fixture ledger.

Không sửa DDL/schema hay kết nối database. Production dispatcher vẫn tắt. ACK hợp đồng mới yêu cầu endpoint production trả đúng JSON eventId trước khi được bật; workflow production ingress hiện vẫn cố ý bị chặn. ACK chỉ chứng minh receiver đã nhận event bền vững; nó không chứng minh Gmail/Calendar đã hoàn tất.

Files cập nhật trong tranche ACK: `src/CVFlow.Infrastructure/Automation/N8nAdapter.cs`, `tests/CVFlow.Api.Tests/Integration/Automation/N8nAdapterSecurityTests.cs`, `tests/CVFlow.Api.Tests/Integration/Automation/AutomationPostgresTest.cs`, `tools/n8n/fixture-service.cjs`, `tools/n8n/fixture-service.test.cjs` và báo cáo này.

## Remaining production automation gate

Dispatcher không được bật cho tới khi có receiver/shared ledger production hỗ trợ HMAC raw-body validation, dedup atomic theo `eventId`, phát hiện cùng eventId với nội dung khác, khôi phục sau crash và trạng thái effect riêng cho invitation/calendar/confirmation. Cần chốt rõ cách khôi phục payload sau crash mà không lưu PII/token dạng rõ, cùng xử lý provider outcome không chắc chắn. SQLite sidecar hiện tại là fixture đơn máy và không chứng minh an toàn khi nhiều instance.

Việc thêm trạng thái outbox hoặc bảng effect ledger sẽ thay đổi DDL/Architecture và cần migration được kiểm thử trên PostgreSQL trước khi áp dụng; lượt này chỉ xác nhận source/test/runtime local và không áp dụng schema. Sau khi receiver đạt, cần chạy PostgreSQL integration tests về claim/recovery/uncertain-state, rồi mới chuẩn bị pilot provider. Gmail/Calendar OAuth và side effects thật vẫn cần duyệt riêng.

## Outbox unknown-outcome hardening — 2026-10-30

Đã bổ sung trạng thái terminal `Uncertain` cho trường hợp request có thể đã tới receiver nhưng CVFlow không xác nhận được ACK chính xác. Adapter chỉ coi HTTP 200 là thành công khi body JSON nhỏ hơn hoặc bằng 16 KiB có `accepted: true` và `eventId` khớp chính xác. 408/409/425/429, 5xx, 2xx khác, transport/timeout/response-stream failure và ACK sai định dạng đều được cách ly thành `Uncertain`, không tự gửi lại. Worker cũng coi kết quả `false` từ interface automation là outcome không chắc chắn thay vì retry.

Lease hết hạn sau crash được chuyển sang `Uncertain` thay vì tự phát lại; trạng thái này bị loại khỏi dispatch queue. Cập nhật được làm trong source, DDL chuẩn và migration đề xuất `docs/source-of-truth/migrations/v3.6_interview_outbox_uncertain.sql`. Migration chưa chạy và database/schema hiện tại không bị thay đổi. Không có thao tác reconcile/resend cho operator; event `Uncertain` cần quy trình đối chiếu thủ công trước khi có thể xử lý tiếp.

Kiểm tra mới nhất sau thay đổi:

| Kiểm tra | Kết quả | Ranh giới |
|---|---|---|
| API worker + adapter security | 28 PASS, 0 FAIL | `dotnet test ... --filter "FullyQualifiedName~InterviewDispatcherWorkerUnitTests|FullyQualifiedName~N8nAdapterSecurityTests"`; không chạy PostgreSQL tests |
| Domain outbox transition | 6 PASS, 0 FAIL | unit tests, không DB |
| n8n workflow + SQLite fixture tests | 35 PASS, 0 FAIL | Node synthetic-only, không provider thật |
| C# dispatcher/adapter runtime harness | 2 PASS, 0 FAIL, 0 BLOCKED | HMAC loopback + SQLite test ledger; `realEffects=false`, `mainCvflowIntegrated=false`, `databaseUsed=false` |
| Fake workflow metadata | 2 inactive | static JSON inspection; invitation 3 nodes, booking 5 nodes |

Có thêm worker regression test cho `SendEventAsync == false`: worker gọi mark-uncertain đúng một lần, không gọi retry/failure scheduling. Thời điểm test chạy không thay đổi; không dùng email, Google Calendar, OAuth, CVFlow PostgreSQL hoặc migration.

**Còn thiếu trước live automation:** production ingress/shared durable ledger chưa được hoàn thành hoặc tích hợp; ledger SQLite chỉ là test fixture đơn host. Chưa có payload recovery design được kiểm chứng, provider idempotency/reconciliation, operator UI/command cho `Uncertain`, OAuth/secret custody, execution-data retention acceptance, hay PostgreSQL integration run/migration approval. Dispatcher và fake workflows vẫn inactive. Kết quả này làm giảm duplicate-send risk trong CVFlow retry path, nhưng không đủ để bật effect thật hoặc tuyên bố production-ready.

Các file source/schema-contract liên quan đến hardening này: `src/CVFlow.Api/Workers/InterviewOutboxDispatcherWorker.cs`, `src/CVFlow.Application/Interfaces/IInterviewPersistence.cs`, `src/CVFlow.Domain/Entities/InterviewOutbox.cs`, `src/CVFlow.Domain/Enums/InterviewOutboxStatus.cs`, `src/CVFlow.Infrastructure/Automation/AutomationOutcomeUncertainException.cs`, `src/CVFlow.Infrastructure/Automation/N8nAdapter.cs`, `src/CVFlow.Infrastructure/Persistence/Repositories/InterviewPersistence.cs`, `src/CVFlow.Infrastructure/DependencyInjection.cs`, `docs/source-of-truth/DDL.sql`, `docs/source-of-truth/ARCHITECTURE.md`, `docs/source-of-truth/migrations/v3.6_interview_outbox_uncertain.sql`, cùng automation unit/runtime tests và fixture service. Chỉ source/DDL/migration file được cập nhật; migration không được thực thi.

## Giảm dữ liệu callback trong idempotency log — 2026-10-30

`N8nWebhooksController` trước đây giữ nguyên JSON callback trong `processed_webhook_events.payload` 24 giờ, sao chép cả CalendarEventId và MeetingUrl. Bản ghi mới nay lưu fingerprint SHA-256 có version của các trường contract chuẩn hóa; duplicate cùng payload vẫn được ACK, cùng event ID nhưng payload đổi vẫn bị 409. Bản ghi legacy chứa JSON gốc vẫn được đọc để rollout không làm mất khả năng dedup. Schema không đổi. Hash giảm bản sao dữ liệu rõ trong bảng idempotency, nhưng không được coi là mã hóa hoặc bảo đảm chống suy đoán nếu attacker đã biết giá trị ứng viên.

Regression coverage đã được bổ sung cho fingerprint/no-URL-copy và tương thích bản ghi cũ trong `N8nWebhooksControllerTests`. `dotnet build tests/CVFlow.Api.Tests/CVFlow.Api.Tests.csproj --no-restore --configuration Debug` — **build PASS, 0 warning / 0 error**. Bộ worker/adapter độc lập chạy lại **28 PASS, 0 FAIL**. PostgreSQL-backed callback tests **không chạy**; vì vậy hai assertion mới về database chưa được runtime verified. Một build chạy song song khác từng đụng cùng API output DLL và nhận CS2012; build tuần tự sau đó thành công. Đây là va chạm output khi build đồng thời, không được tính là source test PASS/FAIL.

Helper fingerprint được tách thành logic nội bộ và kiểm tra offline độc lập: `dotnet test ... --filter FullyQualifiedName~N8nWebhookPayloadFingerprintTests` — **11 PASS, 0 FAIL**. Kết hợp worker/adapter/fingerprint filter chạy lại sau đó đạt **39 PASS, 0 FAIL**. Các test này xác minh cùng payload, từng trường thay đổi, legacy JSON, fingerprint hỏng/không hỗ trợ version, và không giữ MeetingUrl/CalendarEventId trong chuỗi fingerprint. Không test nào trong các filter này mở kết nối database.

File ứng dụng mới đổi thêm: `src/CVFlow.Api/Controllers/N8nWebhooksController.cs`; regression test được bổ sung tại `tests/CVFlow.Api.Tests/Integration/Automation/N8nWebhooksControllerTests.cs`. Cần chạy callback/idempotency suite trên database test đã xác nhận trước khi dựa vào hành vi này trong rollout.

## Số task còn lại để hoàn thiện automation

Ước lượng theo các điều kiện còn thiếu trong source, không tính lại workflow FAKE đã tạo/chạy. Còn **5 task lớn** cho một luồng automation production có kiểm soát:

1. **Schema và PostgreSQL acceptance:** xác nhận đúng database test riêng, duyệt/apply migration `Uncertain`, chạy dispatcher/callback concurrency, crash/lease và fingerprint regression. Đây là cổng hạ tầng riêng; chưa được thực hiện ở đây.
2. **Production durable receiver:** thay ingress fixture-only bằng inbox dùng store bền vững nhiều instance; atomic dedup theo event ID + content conflict; per-effect states, fencing, crash recovery, payload retrieval tối thiểu và quản lý execution-data/PII. Chỉ dùng fake effects trong task này.
3. **Luồng sản phẩm end-to-end:** nối Recruiter create/approve → outbox → n8n ingress, hoàn thiện Candidate booking UI qua public-slot contract, và xử lý trạng thái chưa rõ sau reload bằng API/policy đã được duyệt. Không thêm quyền/operator policy tự suy đoán.
4. **Provider pilot:** sau khi task 1–3 đạt, cấu hình OAuth trong máy/credential store do operator kiểm soát, triển khai Gmail/Calendar cho tài khoản thử nghiệm; kiểm idempotency, timeout/unknown outcome và callback ký HMAC. Mỗi side effect thật cần operator duyệt riêng.
5. **Release/operations acceptance:** secret custody/rotation, n8n execution/log retention, monitoring và cảnh báo `Uncertain`, backup/restore, rollback, giới hạn quyền runtime, staging rehearsal và tiêu chí dừng. Chỉ sau đây mới có thể đánh giá public readiness.

Task 1 cần target DB và quyền ghi test rõ; task 4 cần OAuth/provider approval; task 5 cần runtime/deployment decisions. Task 2–3 có thể tiếp tục chuẩn bị source/design bằng fake services nhưng không thể tuyên bố live-ready trước các cổng đó. Nếu mục tiêu chỉ là demo synthetic cho báo cáo, không cần hoàn thành cả 5: hiện đã có workflow fake và evidence phù hợp với nhãn demo, còn production automation vẫn chưa xong.

## Candidate booking UI — fragment token and no-retry browser acceptance — 2026-10-30

Đã thêm Candidate booking screen vào React main app. Link mời mới đặt token bearer trong URL fragment; app xóa fragment bằng `history.replaceState` trước khi gọi API. Tra cứu slot dùng POST `/api/interviews/public/slots` với token trong JSON body; endpoint GET cũ giữ lại để tương thích. Chọn slot dùng endpoint atomic hiện có với `ExpectedVersion`. Thành công chỉ được hiện khi ACK trả đúng slot ID; lỗi có thể đã xảy ra sau commit thì UI khóa thao tác và không tự gửi lại. Token không đi vào query, localStorage hay sessionStorage. `React.StrictMode` initial effect được chặn không tạo hai lượt tra cứu.

Browser acceptance tổng hợp dùng build cục bộ và HTTP interception, không API host/database/provider. Hai đường đều đạt: acknowledged booking và HTTP 503/unknown outcome không retry. Acceptance bắt được UUID validator sai số nhóm; validator đã được sửa thành dạng chuẩn 8-4-4-4-12 và test chạy lại đạt. Nút tìm slot chỉ có một request dưới React StrictMode; fragment không còn trên address bar; body có token, URL không có token.

Kiểm tra mới thực hiện:

| Kiểm tra | Kết quả | Giới hạn |
|---|---|---|
| Frontend Node tests | 41 PASS, 0 FAIL | Unit/synthetic HTTP stubs |
| Frontend production build | PASS | Vite local dependencies; không deploy |
| Candidate booking browser acceptance | 2 PASS, 0 FAIL | Microsoft Edge + local bundle + intercepted synthetic API; không Postgres |
| API controller/worker/adapter/fingerprint tests | 46 PASS, 0 FAIL | Filtered .NET tests; không bao gồm PostgreSQL-backed cases |
| n8n generator/workflow/SQLite fixture suites | 42 PASS, 0 FAIL | `node --test tools/n8n/*.test.cjs`; fixture-only; workflow artifacts inactive |
| C# dispatcher→adapter→local n8n→SQLite fixture | 2 PASS, 0 FAIL, 0 BLOCKED | `realEffects=false`, `mainCvflowIntegrated=false`, `databaseUsed=false` |

Lượt browser đầu bị timeout vì UUID validator từ chối ID chuẩn; không dùng lỗi đó làm PASS. Sau sửa, toàn bộ frontend unit suite, build và browser acceptance chạy lại sạch. Workflow artifacts đã được tạo lại, nhưng không được import/activate trong lượt này. Không gọi PostgreSQL/CVFlow API, Gmail, Calendar, OAuth, migrations hay real provider. Git metadata không có tại workspace root, nên không báo cáo diff từ Git.

**Task map:** candidate UI và synthetic n8n roundtrip đã tiến rõ trong task 3, nhưng task 3 chưa đóng: không có E2E trên DB/API, invitation reconciliation endpoint/policy còn thiếu, và callback route chưa được chạy trên database đã xác nhận. Tổng số task production lớn vẫn **5**; task 1 PostgreSQL/migration, task 2 multi-instance durable receiver/effect recovery, task 4 provider pilot, và task 5 operations acceptance vẫn cần các cổng riêng. Không có cơ sở để tuyên bố automation production-complete.
