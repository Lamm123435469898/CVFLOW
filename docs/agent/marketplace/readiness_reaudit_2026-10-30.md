# Audit lại CVFlow — trạng thái và ưu tiên tiếp theo

Ngày30/10/2026. Scope: read-only source/evidence audit, chỉ tạo báo cáo/kế hoạch. Không sửa application/test/config; không build/test, database/SQL, WSL, port probe, n8n/provider/mail, install hoặc deploy. Không đọc appsettings/secret stores/environment values. Đây là audit có trọng tâm theo các gate mới nhất, không phải pentest đầy đủ hoặc chứng nhận an toàn.

## 1. Dự án đang ở đâu

**Có nền tảng MVP local hai vai trò, có bằng chứng end-to-end synthetic; chưa sẵn sàng public dữ liệu thật.** Không quy đổi số test hoặc số màn hình thành phần trăm hoàn thành.

| Phần | Trạng thái có thể bảo vệ bằng chứng | Còn thiếu |
|---|---|---|
| Recruiter tạo/sửa JD, analyze, review/confirm requirements | Source có và historical Core/browser acceptance | Live-AI quality, vận hành worker có quota an toàn |
| Công khai JD, candidate xem danh sách/chi tiết | Public snapshot/route và React Live có source; historical E2E | Host/domain/deployment thật; tải đồng thời |
| Upload CV, đọc PDF/DOCX | Guard/CRC/XML/input/storage được gia cố, historical tests mới | Hard parser isolation, resource/concurrency containment |
| Candidate tự check riêng tư | Identity/consent/public Job checks trước evaluator; historical E2E | Model calibration; không được gọi điểm/100 là % đáp ứng |
| Candidate nộp CV cho recruiter | Consent chia sẻ riêng; CheckId gắn UserId trước apply | Retention/withdrawal/erasure policy và vận hành recovery |
| Recruiter xem CV/screening/review | Creator-only + Admin exception trong authorizer; JobId/ResumeId SQL scope | Không coi lần audit này là full BOLA/pentest; failure matrix còn mở |
| JWT/logout/session invalidation | Source metadata/version gate, historical PostgreSQL/HTTP evidence | Rollout account verification đồng nhất và recovery sau restore |
| Verify email/reset password | Source + SQL/HTTP/React với mail fake đã nghiệm thu | Production mail unavailable, defaultOFF, schema chưa rollout Development |
| PostgreSQL SCRAM | Historical auth matrix fresh tại lúc remediation có positive/negative TCP/socket | Audit này không xác nhận cluster đang chạy hay HBA chưa drift; test-role credential đúng còn UNVERIFIED |
| n8n/Gmail/Calendar | Dispatcher/adapter/contracts và FAKE workflow exports có | Durable runtime dedupe/unknown effects, import/runtime evidence mới, OAuth/live acceptance |
| Public operations | Có guard/defaults/design một phần | Parser, distributed admission, mail, AI quality, custody, DR, deployment gate chưa đóng |

Các PRD/FeatureMap gốc recruiter-facing được đối chiếu với extension marketplace đã được user duyệt và `api_contract.md`; không coi candidate/public marketplace là phạm vi tự thêm mới trong audit. Nguyên tắc giữ nguyên: AI hỗ trợ, recruiter quyết định; recruiter khác xem JD công khai không có nghĩa được xem CV riêng của Job khác.

## 2. Evidence kiểm tra lại hôm nay

Đọc actual TRX counters, không chạy lại tests:

| Receipt | PASS / FAIL / notExecuted | Loại bằng chứng |
|---|---|---|
| `scratch/account-release-acceptance/evidence/application-20261030T020035069.trx` |270/0/0|Historical Application run|
| `scratch/account-release-acceptance/evidence/infrastructure-20261030T021736062.trx` |150/0/0|Historical selected Infrastructure, không phải toàn suite DB|
| `scratch/account-release-acceptance/evidence/api-20261030T020915874.trx` |296/0/0|Historical API subset, fake providers/metadata ở các ca offline|
| `scratch/core-db-acceptance-evidence/core-db-20261030T021953199.trx` |25/0/0|Historical owned PostgreSQL/HTTP/browser synthetic run|

API296 chạy trước correction cancellation storage cuối; Infrastructure150 và Core25 cuối bao phủ correction đó theo report parser. Không cộng rerun/nested browser thành tổng mới. Không suy ra full solution build, Linux runtime, load test, model quality hoặc public PASS.

SCRAM receipt `scratch/account-release-acceptance/evidence/hba-verify-20261029T171240553.json` được report remediation dẫn:5rules/0trust/4SCRAM/1peer;21auth records gồm precheck. Đây là bằng chứng lúc chạy, không phải đo lại hôm nay. Không reopen hai HBA methods đã sửa hoặc tự rotate historical test role.

## 3. Các gate còn mở, có source evidence

### R1 — Parser vẫn ở process ứng dụng: mức ưu tiên P0 trước public

`src/CVFlow.Infrastructure/DependencyInjection.cs:78` đăng ký extractors trực tiếp; `Resumes/DocxResumeTextExtractor.cs:26–27` validate rồi mở OpenXML ngay trong lời gọi. PDF tương tự. Không có OS CPU/RAM/PID/egress enforcement trong các extractor. Cancellation/text/ZIP/XML limits không bảo đảm chặn parser hang/library faults.

**Đã xác nhận:** thiếu hard boundary ở đường gọi đã đọc. **Chưa chứng minh:** exploit, resource exhaustion hoặc external-file/network access thực tế. Chưa có host/runtime/identity target đủ rõ để triển khai và nghiệm thu sandbox; không gọi process con cùng quyền là sandbox.

### R2 — Bật quota với workers hiện bị chặn: P0 trước automation thật

`Infrastructure/AI/ProviderBudgetHandler.cs:18` startup từ chối EnabledBudget+WorkersEnabled; `Api/Program.cs:28,52` có validation và đăng ký workers mặc định true nếu thiếu cấu hình. Guard này đúng với trạng thái hiện tại, không được xóa để demo chạy.

`Api/Workers/ResumeProcessingWorker.cs:171–176` đưa generic failure về FailJobAsync; chưa có budget pause/resume/fairness contract ở nhánh này. Quota handler giữ charge khi uncertain, kiểm deadline trước send; đó không phải cơ chế worker backpressure. Muốn bật chung phải chốt semantics, không tự tạo queue states/schema hoặc tiêu retry vì hết budget.

### R3 — Admission/rate limit là process-local: P0 trước nhiều instance/public

`Api/Marketplace/MarketplaceRateLimiting.cs:13–22` dùng fixed-window limiter trong process. PostgreSQL daily provider reservation dùng chung DB, nhưng không thay distributed login/registration/upload/parser concurrency admission. Nhiều actor vẫn có thể tạo áp lực parser trước lượt AI; bật daily cap không giải quyết CPU/RAM upload.

Đây là source limitation, chưa đo bypass/load trên deployment thật. Không thêm Redis cluster hay schema chỉ để tiện; cần chọn mô hình deploy và quota/concurrency contract tối thiểu.

### R4 — Email chưa production; mixed rollout có thể bỏ kiểm tra pending: P0 trước account rollout

`Infrastructure/Auth/UnavailableAccountMail.cs:8` IsAvailable=false; DI đăng ký adapter đó tại `Infrastructure/DependencyInjection.cs:41`. Chưa có delivery provider thật.

`Application/Auth/AuthService.cs:53–57` chỉ kiểm MayLogin khi AccountActions.Enabled; `Application/Auth/AccountSessions.cs:36` cũng bỏ qua verification khi option tắt. Vì vậy trong mô hình nhiều instance dùng cùng DB nhưng flags lệch nhau, instance tắt có thể không áp pending rule do instance bật tạo. **Confirmed conditional control-flow risk**, không khẳng định đang có deployment hỗn hợp hoặc đã khai thác. Đây là gate đã biết cần enforce rollout, không phải lý do tự đổi approved legacy policy.

Chưa thể sửa bằng việc luôn query bảng chưa được cài. Cần contract migration/rollout/fail-closed rõ, tests cho login lẫn bearer; không tự coi legacy verified. Synchronous mail request body/status giống nhau chưa chứng minh chống timing enumeration hoặc chống spam mail thật.

### R5 — AI quality chưa được hiệu chuẩn: P0 trước marketing độ chính xác

`docs/agent/marketplace/quality_benchmark_001.json` có8synthetic cases, providerExecuted=false/humanReviewed=false. Smoke200 và một score76.43 chỉ chứng minh adapter/luồng chạy được, không chứng minh matching đúng. Cần negation/missing evidence/injection/contradiction/language/attributes review, exact model/cap được duyệt riêng; không tự gọi API để audit.

### R6 — Storage chỉ lexical containment; deployment controls chưa đủ: P0 trước public

`Infrastructure/Storage/LocalFileStorage.cs:110–127` full-path check rồi FileStream; key validation có nhưng không có độc lập proof chống junction/symlink/root replacement race. Không có direct raw-storage public route được xác nhận trong luồng download đã đọc: JobAccess → SQL JobId+ResumeId → FileStream attachment. Không gán finding IDOR chỉ từ storage limitation.

`Api/Security/ApiSecurityHeaders.cs:7` chỉ áp `/api`. Không chứng minh HTML/CDN/Vite-host CSP/HSTS/proxy headers/known hosts đã đúng; `UseHttpsRedirection` không thay TLS/proxy deployment. Publish exclusions không phải secret/artifact/history scan. Không đọc configuration values để giả định host hiện tại an toàn.

### R7 — Backup/restore, retention và uncertain outcomes chưa đủ: P0 trước dữ liệu thật

Schema-only backup không phải DR. Cần restore DB+blobs synthetic tới target mới được duyệt, proof tham chiếu/file/consent/FK và không làm JWT/reset token cũ sống lại. RPO/RTO/custody/retention chưa chốt.

Không có delete CV tự động: user đã chọn chưa chốt policy. Đừng biến cleanup/orphan design thành quyền xóa dữ liệu thật. Các client-disconnect/precommit/commit-interceptor tests đã có không tương đương crash server hoặc mất COMMIT packet thật; cần bounded owned fault plan riêng.

### R8 — Automation chưa có runtime readiness mới: P1 sau core pilot gates

Fresh file metadata parsing: `integrations/n8n/00-guarded-ingress.json`, `01-approved-invitation.fake.json`, `02-booking-confirmation.fake.json` đềuactive=false. Đây là trạng thái export, **không chứng minh runtime n8n chưa/chưa từng import**. Không gọi editor/API/workflow để kiểm tra.

`Infrastructure/Automation/N8nOptions.cs:7` defaultIsEnabled=false. Dispatcher có current Approved/Scheduled check và latest Shortlist check cho InterviewApproved trước send; không được kết luận “không có eligibility check”. TOCTOU/remote provider unknown outcome/durable per-effect dedupe vẫn cần acceptance riêng.

Historical `task023f3_test_implementation_report.md` dừng trước provisioning vì trust. SCRAM sau đó đã có scope remediation, nhưng **không tự chứng minh automation ledger đã triển khai**, không tự resume provisioning. Không suy ra phase C/D/E1–E3 từ roadmap mới; không sửa B5/A03 evidence.

## 4. Vấn đề tài liệu

Backlog/public gate chứa nhiều snapshot cũ (“chưa sửa trust”, “chưa có schema”) dù có pointer mới. Không dùng một dòng lịch sử làm trạng thái hiện tại. Cần một ma trận source/runtime/target/evidence/next-action thống nhất và link rõ tới lịch sử, giữ nguyên receipts thay vì viết đè evidence.

Không có bằng chứng trong audit này rằng toàn project đã hết lỗi, đã public hoặc đã deploy. Chưa chạy dependency/SAST/real-load/security scan. Các report mới hơn ưu tiên ở đúng phạm vi của chúng; source defaults không phải effective runtime flags.

## 5. Kết luận và bước tiếp theo

Đề xuất task dài6giờ **“Ổn định recovery và rollout trước pilot”**, có thể mở rộng tối đa2giờ chỉ cho các nhánh độc lập còn cần kiểm chứng; xem [kế hoạch chi tiết](next_long_task_2026-10-30.md). Không lặp thêm một đợt chỉ tăng validation/parser test counts rồi gọi public-ready.

Public critical path vẫn là: host/isolation contract → OS-enforced parser acceptance → admission/worker budget recovery → account mail+uniform rollout → AI quality review → custody/DR/deploy/security review. Một task6giờ không cam kết đóng tất cả gate, đặc biệt khi target/provider/policies chưa được chọn.

AGENT LEARNINGS APPLIED: LEARN-001/006 — phân biệt historical/fresh/source/runtime, kiểm TRX thật; LEARN-002 — lexical validation không được coi là filesystem jail; LEARN-005/007 — không claim broad queue hoặc chạy worker ngoài fixture. NEW LEARNING CANDIDATES: none từ audit; một lệnh PowerShell thống kê receipt bị lỗi cú pháp đã được sửa và chạy lại, không phải product failure. Không sửa AGENT_LEARNINGS.md.
