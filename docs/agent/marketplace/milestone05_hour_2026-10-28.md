# Mốc 05 — Đợt hoàn thiện local khoảng một giờ

Ngày 2026-10-28, bắt đầu 13:27:04 UTC / 20:27:04 Asia/Bangkok. User cho phép làm một task dài và báo nhu cầu n8n/OAuth/Gmail/Calendar/deployment sau đợt. Đây là nghiệm thu local với dữ liệu/provider synthetic, không phải public release hoặc nghiệm thu Gemini thật.

Rà soát bằng chứng cuối lúc 2026-10-28 14:26:50 UTC. Đợt làm việc kéo dài xấp xỉ một giờ; thời điểm browser/HTTP cụ thể nằm trong receipts, không suy ra từ lịch sử.

## Thay đổi người dùng nhìn thấy

- CV, screening runs, lịch sử check và hồ sơ đã nộp có phân trang 20 mục. Không còn chỉ tiếp cận 200 CV / 50 runs / 100 lịch sử qua giao diện. Các API array cũ được giữ để tương thích.
- CV và runs mới nhất theo created_at/id; history/applications có tie-breaker ID. Khi chuyển trang CV/run, nội dung trang cũ được xóa và request/poll cũ bị hủy; đổi trang run cũng xóa selection/results/evidence. Upload đưa về trang CV đầu, run mới đưa về trang runs đầu.
- Recruiter chỉnh JD riêng tư bằng API PUT hiện có. Lưu không tự chạy AI, không tự sửa criteria hoặc public snapshot. UI nhắc review/phân tích lại và chủ động publish. Demo cũng giữ snapshot tách biệt, tăng revision khi republish và từ chối apply mới từ check cũ.
- UI hiển thị rõ Pending/Processing/Failed/Completed, 429 và Retry-After, 502/503/504. Không tự gửi lại POST upload/check/apply.
- 401 đóng toàn bộ phiên/private UI; 401 trả chậm từ phiên cũ không đăng xuất phiên mới. expiresAt hợp lệ từ server cũng đóng phiên đang idle; focus/visibility kiểm tra lại. Đây là privacy UX; server JWT middleware vẫn là authorization boundary, không tin đồng hồ client để cấp quyền.

Offset pagination không phải snapshot isolation xuyên nhiều HTTP requests. Khi có insert/delete giữa các trang, vị trí có thể dịch; refresh trang đầu để thấy dữ liệu mới. Chưa có cursor pagination/search/filter sâu.

## Sửa lỗi backend và bảo vệ dữ liệu

### Job update và JD analysis

JobRepository trước đây gọi Jobs.Update(trackedJob), đánh dấu toàn bộ cột modified. Bản đọc cũ của editor có thể ghi đè trạng thái Closed hoặc chi tiết mới của writer khác. Repository hiện chỉ lưu các trường EF thực sự thấy thay đổi và reload row sau lưu; detached full-row replacement bị từ chối. API/ownership policy giữ nguyên. Hai người cùng sửa một trường vẫn chưa có optimistic version token — không gọi đây là chống mọi lost update.

JD-analysis completion nhận description đã được worker quan sát như input bắt buộc, so sánh với description mới đọc từ row bị khóa và AsNoTracking. Nếu JD đổi trong lúc provider chạy: conflict, không chèn criteria cũ, transaction rollback; retry theo policy queue hiện có sẽ đọc JD hiện tại. Completion còn kiểm tra chính xác job_type, clear claim token/time và truyền cancellation tới SQL. Không đổi schema/payload hay thêm business rule tự tuyển dụng.

### Resume retry và diagnostic sanitation

Nhánh retry ResumeProcessingWorker còn một lần reset ParsingStatus sau FailJobAsync. Lần reset ngoài transaction này có thể ghi đè generation mới sau khi repository đã từ chối claim cũ. Đã bỏ; repository là nơi duy nhất chuyển claim/dependent state có fence trong transaction.

Hai ca PostgreSQL mới thực thi worker thật: lỗi generation hiện tại trở về Pending/retry một lần; hoặc pause extractor → stale recovery → claim mới → completion thật → thả worker cũ gây lỗi. Kết quả Parsed/Candidate/text mới được giữ; không có reset Pending từ scope cũ.

Ba worker JD/Resume/Screening không lưu/log nguyên exception message/inner exception. Dùng finite codes: AI_CONFIGURATION, AI_PROVIDER_TRANSIENT, AI_PROVIDER_FAILURE, PROCESSING_CANCELLED, CV_FILE_MISSING, INVALID_PROCESSING_DATA, PERSISTENCE_FAILURE, PROCESSING_CONFLICT, PROCESSING_FAILURE. Giữ QueueId để correlation. Login log không còn email. Test capture logger và durable ErrorMessage kiểm tra marker riêng tư không xuất hiện. Không coi đây là audit đầy đủ mọi logging sink/framework trong project.

Đây là thay đổi cho các lần xử lý mới; không xóa, đọc lại để in ra hoặc viết lại log/ErrorMessage lịch sử.

### Provider transport

Gemini đọc headers trước, sau đó bounded body: generation 1 MiB / embedding 128 KiB, body budget 30s kết hợp caller cancellation. Error HTTP/IO/JSON được sanitize; malformed JSON không đưa arbitrary JSON paths vào exception chain. Model generation chỉ nhận bare ID. Embedding phải 768 giá trị numeric/finite và nonzero. Cả hai named client tắt redirect/cookies và redact key headers. Không đổi model embedding, không thực hiện re-embedding.

Một ca offline chờ stream không phản hồi trong khoảng 30 giây thật đã pass; đây không phải benchmark provider. Cancellation/disposal vẫn theo thư viện/process hiện tại, không phải process containment hoặc chứng minh mọi hoạt động bị hard-kill đúng hạn.

### HTTP/cache/quota

Private Job/Candidate/Screening/Resume/workspace responses, auth response và các history/check/application actions liên quan có no-store. Public route/cache policy không được dùng để lộ CV hoặc private history.

Rate-limit thresholds giữ nguyên: marketplace30/phút, CV-check3/phút. Program dùng cùng configurator được test để trả JSON/no-store/Retry-After. Tests middleware dùng claims/IP synthetic, không được trình bày là JWT evidence; JWT evidence nằm trong các HTTP suites khác. Không thêm login-specific throttling trong mốc này.

## API mới, không thay shape API cũ

| Method / route | Response | Gate |
|---|---|---|
| GET /api/jobs/{jobId}/resumes/page?page=1 | ManagedResumePage: items/page/hasMore | Recruiter/Admin rồi Job access trước query |
| GET /api/jobs/{jobId}/screening-runs?page=1 | ManagedRunPage | Cùng Job gate; không thay POST start-screening |
| GET /api/candidate/checks/page?page=1 | CvCheckPage | Candidate, userId từ JWT/current actor |
| GET /api/candidate/applications/page?page=1 | ApplicationPage | Candidate, userId từ JWT/current actor |

Page clamp1..10000; page size20 và đọc thêm một sentinel để tính hasMore. SQL bind parameters; metadata resume/run không select parsed text, storage key/hash hoặc provider payload. Private check entities chỉ được map thành view trong application service trước response. Query userId tùy ý không đổi identity.

## Test evidence cuối

| Nhóm | PASS / FAIL / SKIP | Loại bằng chứng |
|---|---|---|
| Application Auth/Marketplace | 167 / 0 / 0 | Unit/mocks, có 4 capacity/cancellation cases mới |
| API Auth/Marketplace/Workers/Resume controller | 96 / 0 / 0 | JWT/MVC/InMemory/mocks và production rate-limit middleware tests, không phải 96 PG cases |
| Infrastructure All | 66 / 0 / 0 | 59 PostgreSQL + 7 target-guard cases |
| API GoldenPath | 7 / 0 / 0 | Hai HTTP/PG golden cases, một có browser; ba terminal và hai retry-generation cases |
| Infrastructure AI | 60 / 0 / 0 | Offline HttpMessageHandler/stream/DI tests; gồm deadline30s thật |
| Frontend contracts | 14 / 0 / 0 | Node, synthetic only |
| Frontend offline browser | 4 / 0 / 0 | Demo/mobile/mode isolation, old401 và idle expiry qua controlled browser clock |
| Frontend build | SUCCESS | Vite/dependencies đã có, không install/restore |
| Development HTTP/browser smoke | 9 / 0 / 0 | Candidate tổng hợp, API thật qua Vite proxy; cleanup đúng một owned Candidate |

Các lần rerun không cộng vào tổng. Không chạy toàn solution, không dùng baseline lịch sử làm fresh evidence. Parser19 và các nhóm khác ở mốc04 không được ghi thành rerun ở đây.

PG paging fixtures chứng minh 205 CV, 66 runs, 105 check/applications của một Candidate cùng sentinel của Candidate/Job khác; không trùng/mất giữa các trang trong dataset tĩnh. Browser thật dùng thêm metadata-only paging fixtures ở Job cũ, không giả vờ các row đó có file vật lý đã được xác minh. Byte-for-byte download được kiểm tra riêng trên CV DOCX thật thuộc Job mới trong fixture.

Browser mới nhất: `frontend/artifacts/marketplace-golden-receipt.json`, stage complete, provider SYNTHETIC, observedAt và actualApiResponses. Các requests HTTP thành công không phải số test. Frontend → Kestrel loopback → JWT/MVC → PostgreSQL/storage/parser/workers/scoring/ranking thật; chỉ AI/embedding fake. Kiểm tra public snapshot không chứa PRIVATE_UNPUBLISHED_SENTINEL từ private edit, JD Closed history vẫn đọc được, Candidate B không thấy lịch sử/hồ sơ Candidate A.

## Failed attempts và hạn chế đã thấy

1. Hai lượt browser mới lỗi tại private JD editor (6 pass/1 fail trong golden group). Screenshot synthetic cho thấy textarea tồn tại nhưng wrapped label chứa default text khiến exact accessible name không đúng. Sửa label htmlFor/id, giữ nguyên assertion; golden sau sửa pass.
2. Một lượt chọn nhầm nhóm JobRepositoryTests như offline trả 3 failures vì thiếu password variables. Guard ném lỗi trước tạo datasource/connection; không có DB operation từ lượt đó. Đưa nhóm test vào wrapper disposable chính thức, JobUpdates9/9 rồi All66/66 pass. Không bypass guard hoặc chọn DB fallback.
3. Các worker tests cũ từng assert raw exception fragments được đổi sang finite error codes; giữ các assertions pipeline halt/call count/atomicity còn lại. Những mã tổng quát giảm độ chi tiết của lỗi; không coi số PASS là bằng chứng mọi failure stage đã được phân biệt. Các PG stale-worker/logger cases là evidence bổ sung riêng.

## File inventory

- Application: Jobs/RecruiterWorkspaceService.cs; Jobs/IJobRepository.cs; Interfaces/IJobRequirementPersistence.cs; Marketplace/Contracts.cs, MarketplaceService.cs.
- Infrastructure: Persistence/Queries/RecruiterWorkspaceStore.cs; Marketplace/MarketplaceStore.cs; Jobs/JobRepository.cs; Persistence/Repositories/JobRequirementPersistence.cs; AI/GeminiAIService.cs, GeminiEmbeddingService.cs, **GeminiResponseReader.cs**; DependencyInjection.cs.
- API: Program.cs; **Marketplace/MarketplaceRateLimiting.cs**; **Workers/ProcessingFailure.cs** và ba worker; Auth/Jobs/Candidates/Resumes/ScreeningRuns/RecruiterWorkspace/Marketplace controllers.
- Frontend: src/api.js, demo.js, main.jsx, RecruiterWorkspace.jsx; tests/contracts.test.mjs, browser.mjs, marketplace-golden.mjs.
- Tests mới: **PrivateCheckCapacityTests.cs**, **MarketplacePagingIntegrationTests.cs**, **JobUpdateIsolationIntegrationTests.cs**, **GeminiResponseSafetyTests.cs**, **GeminiClientRegistrationTests.cs**, **MarketplaceRateLimitingTests.cs**, **ResumeRetryIsolationPostgresTests.cs**.
- Tests sửa: PostgreSQLIntegrationTests; GeminiEmbeddingServiceTests; RecruiterWorkspaceHttpTests; MarketplacePostgresGoldenPathTests; BrowserMarketplaceAcceptance; ResumeProcessingWorkerTests; ScreeningProcessingWorkerTests.
- Tool/docs: scratch/marketplace-run-postgres-tests.ps1; frontend/README.md; completion_backlog; báo cáo này và live_ai_readiness_2026-10-28.md. Artifact screenshots/receipt được test cập nhật.

Không sửa canonical PRD/Architecture/DDL, Handoff/B2/B3/B4/B5, migrations, HBA, roles/password, relay/firewall hay n8n workflows. Không chạy WSL/service startup. Không tạo DB mới trong đợt; chỉ session-owned verification DB được reset. Development/historical test không reset.

## Thực thi lại và runtime boundary

Build frontend mới nhất trước golden fixture. Chỉ wrapper có receipt/marker còn hợp lệ được dùng cho PG:

```powershell
Set-Location D:\CVFlow\frontend
node --test tests/contracts.test.mjs
node node_modules/vite/bin/vite.js build
node tests/browser.mjs
Set-Location D:\CVFlow
.\scratch\marketplace-run-postgres-tests.ps1 -Group All
.\scratch\marketplace-run-postgres-tests.ps1 -Group GoldenPath
```

Chạy browser suites tuần tự để tránh boot contention đã quan sát ở mốc trước. Không gỡ fake providers để biến golden suite thành test có phí. Workers/self-check/n8n ở Development vẫn OFF; test-only worker iterations chỉ chạy trên DB marker. API restart làm hết hạn JWT local cũ theo thiết kế launcher.

Runtime đã đưa lên lại: API127.0.0.1:5067 và frontend127.0.0.1:5173. Development smoke9/9 pass, đúng một Candidate tổng hợp được xóa sau chạy. Quan sát HTTP cuối: frontend200, public qua Vite proxy200, private jobs không JWT401. Không bật provider hoặc xử lý các queue cũ để có các quan sát này. Dữ liệu test-owned database/receipts vẫn giữ phục vụ kiểm tra tiếp; thư mục file tạm của golden fixture được cleanup sau khi host/worker test dừng, không quét/xóa file Development.

## Nhu cầu sau task và phần còn chặn

**Chưa cần n8n/OAuth/Gmail/Calendar cho hai luồng core.** Chúng thuộc automation phỏng vấn và acceptance riêng. Chưa deploy/public trong giờ này.

Mốc kế tiếp hợp lý: xác nhận key/model/quota bằng cơ chế private local và chuẩn bị real-AI runner synthetic có request/cost cap, không bật queue Development. Xem `live_ai_readiness_2026-10-28.md`. Không gửi key/password qua chat.

Public vẫn bị chặn bởi auth containment (verification DB từng chấp nhận password sai, không retest/khắc phục trong đợt này), account verification/recovery/login-abuse protection, retention/withdrawal/delete/orphan reconciliation, parser process isolation/hard resource budgets, secret custody, deployment TLS/CSP/backup/restore và nghiệm thu chất lượng/latency/cost Gemini. Không gọi 100/100 fake oracle là % tiêu chí đạt hoặc AI accuracy. A02/A03/B5 runtime và các mapping lịch sử không được đổi trạng thái bởi mốc này.

## Agent learnings applied

LEARN-001: tách compilation/offline/PG/browser/provider. LEARN-002/006: adversarial guards/side effects/data leakage, không chỉ PASS counts. LEARN-005: job_type/entity_type và claim fences. LEARN-008/009: đọc lock AsNoTracking, assertions/context độc lập, mỗi concurrent actor một scope. LEARN-010: một explicit rollback owner; không thêm reset ngoài transaction. LEARN-011: shared test datasource, context tách biệt.

New learning candidates (không tự sửa AGENT_LEARNINGS.md): test directory không xác định offline/PG fixture; label chứa textarea default text làm tên truy cập sai; kiểm tra claim trong repository không bảo vệ được một reset phụ ngoài transaction; tracked full-row Update có thể ghi đè trường writer không chủ động sửa.

**Verdict: LOCAL FLOWS EXPANDED AND VERIFIED WITH SYNTHETIC AI; LIVE AI / PUBLIC DEPLOYMENT NOT ACCEPTED.**
