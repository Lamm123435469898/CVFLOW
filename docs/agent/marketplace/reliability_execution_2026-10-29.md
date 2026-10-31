# Kết quả đợt thực thi được duyệt: tài khoản, đồng thời và trust

**Có bằng chứng mới 30/10:** [SCRAM execution](scram_execution_2026-10-30.md). Trust đã được xử lý sau approval riêng; nội dung bên dưới giữ nguyên snapshot29/10, không dùng làm trạng thái hiện tại của HBA.

Ngày 29/10/2026. Người dùng duyệt mục 1 (ba bảng + quyền giới hạn trên DB tổng hợp + tests) và mục 2 (khảo sát trust/peer-admin, chưa sửa HBA). Bằng chứng bắt đầu lúc 15:19 UTC; các receipt ghi thời điểm từng thao tác. Đây là phần công việc đã thực thi trong kế hoạch dài, không quy đổi usage thành thời gian hoặc tỷ lệ hoàn thành sản phẩm.

## Kết quả quan trọng

- **Verify/reset đã được nghiệm thu với PostgreSQL thật, HTTP/JWT thật và React thật; mail vẫn giả lập.** Chính sách 24h/30 phút/3 yêu cầu mỗi giờ được giữ; pending không login, reset vô hiệu phiên cũ, suspension không bị mở lại, tài khoản khác không bị ảnh hưởng.
- **Đã cài đúng ba bảng trên DB verification**, sau backup schema-only; không cài Development hoặc historical cvflow_test. Quota cap7 được kiểm tra đồng thời, rồi được đọc lại/từ chối từ một process nghiệm thu khác.
- **Đã sửa lỗi đã tái hiện:** lookup reset gặp legacy email trùng sau normalize ném exception. Giờ từ chối danh tính mơ hồ, không chọn tài khoản tùy ý.
- **Đã sửa đường log Copilot có thể echo source reference/exception material**, bổ sung response lỗi chung và kiểm thử privacy. Không đồng nghĩa toàn bộ telemetry đã được audit sạch.
- **Đã chặn publish Development/local config patterns**, kiểm chứng bằng MSBuild metadata trước/sau; chưa publish hoặc scan toàn artifact.
- **Trust chưa đóng:** đã thấy ngoại lệ SCRAM riêng cho Development và trust chung trên socket/TCP loopback trong file view. Không thay HBA, reload hoặc rotate; kết nối verification không được gọi là SCRAM PASS.

## Thao tác DB/hạ tầng thực tế

Target duy nhất có schema/test writes: `127.0.0.1:55432 / cvflow_verify_mp_cae2e0a47aa84e918782a13037d73883 / public`. Kiểm tra owner postgres, marker phiên, PG major16 và system identifier `7686188509103464071` trước cài. Runtime role `cvflow_dev_app` không superuser/CREATEROLE/CREATEDB/BYPASSRLS.

Peer-admin dùng distro Ubuntu-24.04 **đã Running**, OS postgres, Unix socket và `/usr/bin/psql -X -w`; không start WSL/PostgreSQL. Windows ADMIN SID1002, PowerShell7.6.5 x64; explicit WSL executable. Đây không phải B5 transport/offline-signature acceptance.

Backup: `scratch/account-release-acceptance/evidence/owned-schema-before-20261029T152048816.sql`, schema-only/no-owner/no-privileges; không export CV/application rows. Cài hai SQL đã review với SHA-256 pinned, gộp vào **một transaction** kèm đúng GRANT. Không sửa nội dung SQL proposal hoặc canonical DDL.

| Relation mới | Owner | Runtime quyền mới |
|---|---|---|
| public.account_verification | postgres | SELECT, INSERT, UPDATE |
| public.account_action_tokens | postgres | SELECT, INSERT, UPDATE |
| public.provider_request_budgets | postgres | SELECT, INSERT, UPDATE |

Phiên độc lập sau COMMIT xác nhận ba bảng/quyền, runtime không owner/DELETE. ACL catalog mới nhất chỉ có owner postgres và ba quyền trên cho cvflow_dev_app, không có PUBLIC grant/grant option mới. Quyền users.password_hash/updated_at đã tồn tại trước cài; không cấp thêm quyền trên users.

Receipt: `scratch/account-release-acceptance/evidence/schema-install-receipt.json`; metadata cuối `infrastructure-20261029T154958323.json`. Không reset, DROP, backfill, xóa CV, sửa dữ liệu cũ hoặc start broad workers. Test chỉ tạo/sửa tài khoản và tài nguyên tổng hợp của chính fixture; rows/queues/files tổng hợp giữ lại. Fixtures transaction-only có storage key sentinel không trỏ file thật; không được dùng chúng để mở broad worker sau này.

Handoff test dùng connection source riêng đã có, ghim tuple gốc Development rồi chỉ đổi DB sang owned target; secret không vào argv/stdout/report. Child test environment được scrub và chỉ nhận credential runtime cần thiết; Node/Edge không nhận DB/provider credentials. Đây không phải zero-exposure trước host admin/process memory. Hai wrapper credential chuẩn cũ không đổi.

## Kiểm thử thực thi — không cộng rerun

| Nhóm | PASS / FAIL / SKIP cuối | Bằng chứng |
|---|---|---|
| Application đầy đủ | 261 / 0 / 0 | `scratch/account-release-acceptance/evidence/application-20261029T153323068.trx` |
| API offline chọn lọc | 292 / 0 / 0 | `api-20261029T155544827.trx` cùng thư mục; loại PostgreSQL/reset suites |
| Infrastructure parser/auth/AI/storage chọn lọc | 126 / 0 / 0 | `infrastructure-20261029T155919492.trx` cùng thư mục |
| AccountSchema lần đầu | 6 / 0 / 0 | `scratch/core-db-acceptance-evidence/core-db-20261029T152057165.trx` |
| AccountSchemaRepeatable sau sửa lookup | 5 / 0 / 0 | `core-db-20261029T154543878.trx`; loại rõ ca quota first-run, không reset counter |
| AccountRuntime PostgreSQL/HTTP | 14 / 0 / 0 | `core-db-20261029T153800612.trx`; có React browser lồng, không cộng thành test riêng |
| Core PostgreSQL/HTTP/worker scope | 25 / 0 / 0 | `core-db-20261029T155010582.trx`; có golden-path browser trên bundle mới |
| Frontend Node contracts | 29 / 0 / 0 | Output runner `run-offline.ps1 -Suite Frontend` |
| Browser account MOCK_HTTP | 3 / 0 | Output `account-actions-browser.mjs`, exit0 |
| Browser candidate races MOCK_HTTP | 8 / 0 | Lượt tuần tự cuối `candidate-races.mjs`, exit0 |
| Browser rendering bổ sung MOCK_HTTP | 1 / 0 | `security-rendering.mjs`, exit0; JD/evidence/history filename không thực thi payload |
| Vite build | PASS | 21 modules; bundle `scratch/release-account-frontend/assets/index-B0cjeaqy.js` |
| PowerShell parser checks | 5 file, 0 syntax errors | Bốn script mới + runner core |
| Publish metadata | Đã xác nhận policy | Trước/sau: `publish-items-20261029T155333493.json` và `publish-items-20261029T155347370.json` trong thư mục evidence; không publish |

Không phải toàn solution, full penetration test hoặc security acceptance cho public. AccountSchema6 và repeatable5 trùng năm test, không cộng thành11. Những lượt API/Infra/Core/browser trước đó không cộng vào tổng. Receipt browser verify/reset trong thư mục evidence là hai bước lồng của AccountRuntime; các file qua nhiều lần chạy không phải thêm coverage.

Golden-path browser cuối có 70 phản hồi API thành công, provider SYNTHETIC: `scratch/core-db-acceptance-evidence/browser-db6350ce733b4207acbb7f3734e48dc5/artifacts/core-db-browser-receipt.json`. Manifest đếm test đọc trực tiếp TRX: `scratch/account-release-acceptance/evidence/execution-summary.json`. Không dùng số response polling như số test hoặc tỷ lệ hoàn thành.

### Điều đã chứng minh trong phạm vi

- Tám connection PostgreSQL cùng yêu cầu: combined account-action limit3/giờ và provider cap7; cap mismatch bị từ chối. Bộ đếm được đọc lại trong test process mới, không phụ thuộc static/in-memory state.
- Purpose/digest/email/version binding, replay, pending/verify, real password hashing và login; reset không tự xác minh email hoặc kích hoạt account bị khóa.
- Token hết hạn theo **server time**, kể cả caller clock giả và token hết hạn trong lúc chờ account lock; cancel chờ khóa không ghi, explicit retry kiểm soát vẫn hoạt động.
- Tiêm lỗi sau UPDATE thật hoặc sau token write: transaction rollback, không đổi password/stamp/verification/consumption. Tiêm lỗi sau COMMIT thật: caller nhận lỗi nhưng context mới thấy action đã commit và replay bị từ chối. Không phải cắt socket thật hoặc kill backend/process.
- Hai reset ticket khác nhau chạy đua: chỉ một thắng. Logout-all làm ticket outstanding mất hiệu lực. HTTP reset vô hiệu hai JWT cũ, giữ phiên account khác; React submit chủ động, không GET consumption hoặc auto login.
- Tám connection apply cùng một check: chỉ một application/resume/queue; close khi apply đang chờ khóa và publication đổi/ngừng công khai đều chặn submission mới. Lỗi sau INSERT thật rollback cả ba, kiểm tra queue bằng ID đã capture để tránh assertion join-với-resume bị vacuous.
- Quota handler fake: reservation không xác nhận, disposal lỗi, cancellation sau reservation, deadline cooperative và network outcome bất định không dẫn tới send vượt cap hoặc refund sai. Đây không thay fault injection commit PostgreSQL của provider counter.

## Lỗi và giới hạn đã ghi nhận trong lượt chạy

1. HTTP fixture đầu thiếu StorageSettings, registration trả500 trước việc tạo account. Đã cấu hình storage riêng, lượt sau qua. Không gọi đây là lỗi runtime production.
2. Legacy email collision được tái hiện trên PostgreSQL: 12 PASS/1 FAIL (`core-db-20261029T152933526.trx`), `SingleOrDefault` ném exception. Sửa ORDER BY/LIMIT2 và count guard; lượt14/14 sau sửa PASS.
3. Browser rendering fixture đầu locator trùng title/department, đã sửa locator. Lượt cuối PASS; không cần sửa renderer để làm test xanh.
4. Candidate races chạy đồng thời một bộ browser khác: 7 PASS/1 FAIL tại bootstrap chuyển Live. Chạy lại tuần tự:8/8. **Chưa xác định root cause**, không khẳng định concurrency là nguyên nhân hoặc flakes đã được sửa trong sản phẩm. Không force-click hoặc bỏ assertion.
5. Lệnh Vite đầu ghép lặp frontend trong relative path, MODULE_NOT_FOUND; sửa absolute path rồi build PASS, không cài package.

## Thay đổi source chính

- `Infrastructure/Auth/AccountActionStore.cs`: lookup normalize mơ hồ từ chối, kết quả/locks tối đa2 và ordering cố định.
- `Application/Copilot/Services/RecruiterCopilotService.cs`, `Api/Controllers/ScreeningRunsController.cs`: không log source reference/exception payload; status lỗi giữ, body business exception đổi sang thông báo chung. Thêm regression log và response privacy.
- `Application/AI/Exceptions/AIRequestBudgetException.cs`, `Infrastructure/AI/ProviderBudgetHandler.cs`, `Api/Controllers/MarketplaceController.cs`, `Api/Workers/ProcessingFailure.cs`: phân biệt budget unavailable với provider response lỗi; 503 chung, finite failure code, không trả điểm giả; kiểm tra cancellation lần nữa trước send.
- `Api/Program.cs`: validate rollout, từ chối ProviderBudget bật cùng Workers bật; cap phải dương. Không đổi default worker/feature flags, không tạo bypass flag. Đây là chốt chặn cấu hình chưa an toàn, chưa có pause/backpressure/resume cho workers.
- `Infrastructure/Resumes/PdfResumeTextExtractor.cs`: kiểm tra ký tự cuối StringBuilder, tránh tạo bản sao toàn dòng cho mỗi word. Không đổi extraction ordering/giới hạn và chưa có OS sandbox.
- `Api/CVFlow.Api.csproj`: exclude Development/local/env/key/http patterns khỏi publish, giữ local CopyToOutput. SDK8.0.423 có glob JSON mặc định PreserveNewest; evaluation sau sửa trả Never cho Development. `appsettings.json` vẫn publish theo contract cũ và chưa review nội dung/scan; không tuyên bố toàn artifact sạch secret.
- `frontend/src/api.js`: 503 giải thích service/budget unavailable, không gắn mọi lỗi503 với feature disabled, không auto retry.
- `.gitignore`: thêm đúng output/evidence mới, không ignore cả thư mục source harness. Không phải history cleanup/secret scan.

Tests mới: `Auth/AccountRuntimePostgresTests.cs`, `AccountRuntimePostgresFailureTests.cs`, `AccountRuntimeBrowserAcceptance.cs`, `ProviderBudgetStartupTests.cs`; `Controllers/CopilotFailurePrivacyTests.cs`; `Marketplace/ProviderBudgetHttpTests.cs`, `CoreDatabaseAcceptanceApplicationRaces.cs`; Application `Copilot/CopilotLogPrivacyTests.cs`; frontend `account-postgres-acceptance.mjs`, `security-rendering.mjs`. Sửa thêm Infrastructure ProviderBudgetHandlerTests và frontend contracts.test.mjs.

Tooling mới dưới `scratch/account-release-acceptance/`: inspect-infrastructure, install-approved-schema, inspect-publish-items, run-offline. Runner `scratch/run-core-db-acceptance.ps1` thêm suites riêng; Core mặc định giữ nguyên. Không sửa B2/B3/B4/B5 hoặc hai credential wrappers cũ.

## Chạy lại an toàn

Chọn đúng pwsh7.6.5 đã dùng; không chạy bằng Windows PowerShell5.1. Sau khi host đã dừng, không cần Ctrl+C thêm. Port5090 không có Listen record trong OS metadata cuối (ObjectNotFound), không thực hiện connectivity probe.

```powershell
$pwshPath = 'C:\Users\ADMIN\.cache\codex-runtimes\codex-primary-runtime\dependencies\native\powershell\pwsh.exe'
& $pwshPath -NoProfile -File D:\CVFlow\scratch\account-release-acceptance\run-offline.ps1 -Suite Api
& $pwshPath -NoProfile -File D:\CVFlow\scratch\run-core-db-acceptance.ps1 -Action Test -Suite AccountSchemaRepeatable
& $pwshPath -NoProfile -File D:\CVFlow\scratch\run-core-db-acceptance.ps1 -Action Test -Suite AccountRuntime
```

Đây là hướng dẫn cho scope tổng hợp đã duyệt, không phải yêu cầu người dùng chạy ngay. Không chạy lại install script: ba bảng đã có. AccountSchema full first-run cần counter ngày mới/target mới được duyệt; không xóa/reset counter để xanh. Suite AccountRuntime yêu cầu cap7 đã được suite first-run xác minh trong cùng ngày UTC. Không chạy các golden-path/reset suites cũ lên DB giữ dữ liệu. Chạy browser tuần tự khi thu evidence; chưa có root-cause fix cho timeout bootstrap.

## Gate còn mở và approval tiếp theo

**Không public.** AccountActions/ProviderBudget vẫn default OFF và production mail adapter unavailable; chưa rollout Development. Chưa sửa HBA. Parser vẫn cùng process; quota distributed theo actor/admission, worker backpressure, AI quality/human review, secret custody toàn hệ thống, backup/restore drill và deployment còn mở. Xóa CV vẫn chưa được triển khai vì retention chưa chốt. Không gửi mail/Gemini thật, OAuth/n8n, install, deploy, restart hoặc sửa networking.

Đề nghị tiếp: [narrow HBA change/recovery/auth matrix](postgresql_trust_inspection_2026-10-29.md) cần duyệt **riêng**, sau khi client credentials/prerequisites đủ. Không dùng approval khảo sát để edit/reload. [Kế hoạch pilot](public_pilot_execution_plan_2026-10-29.md) chỉ rõ các lựa chọn parser/deployment, backup và AI live cần chốt trước execution.

## AGENT LEARNINGS APPLIED

- LEARN-001/002/006: phân biệt source/build/runtime; tái hiện collision trước sửa; không cộng test lặp hoặc xem mock là PostgreSQL proof.
- LEARN-003/004: dùng SDK/dependency đã có, no-restore, outputs riêng, không cài tiện ích/dependency.
- LEARN-005/007: không broad claim/recovery/reset; worker fixture chỉ claim đúng Job mới, giữ sentinel queues/dữ liệu cũ.
- LEARN-008/009/010: context độc lập cho concurrent actors, reread context mới, một owner transaction cleanup, kiểm tra rollback và commit uncertainty thật tại provider boundary.

NEW LEARNING CANDIDATES: mọi lookup danh tính normalize phải có cùng quy tắc ambiguity với login; collision đã được test tái hiện, không chọn SingleOrDefault trên tập chưa unique sau normalize. Chưa sửa AGENT_LEARNINGS.md. Timeout browser chưa root-cause nên chưa đề xuất quy tắc nguyên nhân chắc chắn.

**Verdict: ACCOUNT SYNTHETIC POSTGRES/HTTP/REACT ACCEPTED WITH STATED LIMITS; TRUST REMEDIATION AND PUBLIC RELEASE BLOCKED BY SEPARATE GATES.**
