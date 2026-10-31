# CVFlow — backlog chi tiết để hoàn thiện hai luồng cốt lõi
Ngày: 2026-10-28 (Asia/Bangkok). **Tài liệu lập task, không phải bằng chứng các task đã hoàn thành.**
Nguồn: readiness_reaudit_2026-10-28.md, source hiện tại, PRD/Architecture và marketplace implementation report.

## Mới nhất30/10 — upload và parser

Xem [kết quả upload/parser](cv_parser_hardening_2026-10-30.md): mandatory input guard tại extractor, bounded ZIP/CRC, XML preflight trước DOM, PDF lỗi422, storage key/extension validation và cancellation sau copy. Fresh:Application270,Infrastructure150,API296,Core25 PASS cuối; có các lượt red và fixture fault được ghi riêng. Đây là validation trong process, chưa OS sandbox/public acceptance. [Điều kiện triển khai isolation](parser_isolation_acceptance_plan_2026-10-30.md) cần host/identity/enforcement contract rõ, không tự cài hoặc đổi hạ tầng.

## Tiếp tục30/10 — cancellation và deadline

Xem [báo cáo sửa cancellation](cancellation_hardening_2026-10-30.md): đã tái hiện request tài khoản tiếp tục sau hủy và quota handler chấp nhận success sau acquisition deadline; sửa ranh giới side effect và bổ sung regression. Kết quả từng lượt red/green và giới hạn cooperative được ghi riêng, không dùng thay public acceptance.

## Cập nhật mới nhất — SCRAM 30/10/2026

Xem [SCRAM và hồi quy mới](scram_execution_2026-10-30.md). Sau phê duyệt riêng, đã thay đúng hai trust methods, reload và xác minh fresh TCP/socket;47test hồi quy PASS. Những đoạn trust còn mở bên dưới là lịch sử; credential đúng của test role cũ vẫn UNVERIFIED, không rotate. Chưa public-ready; các gate parser/mail/quota vận hành/quality/DR/deployment vẫn còn.

## Cập nhật mới nhất — thực thi schema tổng hợp và khảo sát trust 2026-10-29

Xem [kết quả thực thi tiếng Việt](reliability_execution_2026-10-29.md). Đã backup schema-only và cài ba bảng account/quota + SELECT/INSERT/UPDATE chỉ trên owned verification DB. PostgreSQL AccountSchema6, AccountRuntime14, Core25 PASS; repeatable schema5 là rerun không cộng thêm. Application261, API offline subset292, Infrastructure subset126, frontend contracts29, browser account3/candidate8/rendering1 PASS cuối; có các lượt lỗi/timeout được ghi rõ. Có React + HTTP + JWT + PostgreSQL với mail fake. Trust đã khảo sát: SCRAM riêng cho Development, trust chung còn trong HBA view; chưa edit/reload/negative auth tests. Flags account/quota vẫn OFF, mail production unavailable; chưa rollout Development/public. Gate tiếp theo cần approval riêng cho HBA change; parser sandbox, backpressure, AI quality và backup/restore/deployment vẫn mở. Không xóa CV, không provider/mail/n8n thật.

## Lịch sử — account và public gate 2026-10-29

Xem [báo cáo tiếng Việt](account_release_hardening_2026-10-29.md). Source verify/reset + React mail giả lập đã có; mặc định tắt, schema mới chưa cài. Fresh: Application 260; API subset 40; Infrastructure subset 110; PostgreSQL Core 20; frontend contracts 28; browser account 3 và candidate races 8 PASS. Không cộng rerun/subtest. Sáu test schema mới chỉ biên dịch, chưa chạy. PostgreSQL trust, parser sandbox, quota PostgreSQL mới, AI quality, secret custody, restore và deployment vẫn là gate mở. SQL/grants và khảo sát HBA cần phê duyệt riêng; không có mail/provider thật hoặc CV deletion.

## Lịch sử — nghiệm thu PostgreSQL và hai vai trò 2026-10-29

Xem `core_database_acceptance_2026-10-29.md` (tiếng Việt). Fresh: **19/19 PostgreSQL/API PASS**, trong đó một ca chạy React/Edge thật với **71 phản hồi API thành công**; frontend contracts/budget **19/19 PASS**, Vite build PASS. Đã kiểm tra enqueue JD trên 8 connection thật, active/terminal queues, hủy khi chờ khóa, publication không ghi đè snapshot khi dữ liệu lỗi, persisted logout-all/old JWT/new login/không ảnh hưởng người khác và rollback sau UPDATE thật. Hai phiên HTTP recruiter/candidate độc lập hoàn tất; phiên thứ hai có thêm luồng browser xuyên suốt. Không cộng rerun hoặc browser lồng vào test thành tổng mới.

Target là database tổng hợp sở hữu đã có; không reset, không sửa Development/test lịch sử, HBA/credential/schema hoặc gọi provider thật. Worker tick giới hạn vào đúng Job của fixture; không nghiệm thu broad recovery trên queue cũ. Dữ liệu/file tổng hợp được giữ lại. Có các lần build/bootstrap browser lỗi trong report; lượt cuối không có FAIL/SKIP. Application source không đổi trong đợt này. Email verification/recovery, PostgreSQL trust containment và các gate public vẫn mở. Retention chưa chốt: không có xóa CV tự động. Các đoạn bên dưới là bằng chứng/định hướng lịch sử.

## Lịch sử — hardening 2026-10-29

Đợt tiếp theo theo re-audit mục 1–3: xem `input_account_hardening_2026-10-29.md`. Thêm budget JD/tiêu chí/publication, quota chung trigger AI recruiter, coalescing JD có Job-row lock trong source, screening tối đa 100 và lựa chọn theo trang CV. Thêm mandatory account metadata/session-version gate, logout-all và sửa phản hồi logout cũ xóa phiên mới. Fresh: API 222, Application 224, Infrastructure AI/auth/storage 87, frontend contracts/budget 19, browser 8 + 4 PASS; có các lần bootstrap timeout được ghi rõ, chưa chứng minh nguyên nhân được sửa. Không chạy PostgreSQL/provider thật. Hai nhánh SQL mới còn cần nghiệm thu; email verification/recovery chưa triển khai. User chọn chưa chốt retention: CV deletion chỉ thiết kế, không có thao tác xóa. Không xem mục 3 hoặc public gate đã hoàn tất.

Xem `security_logic_continuation_2026-10-29.md` cho phạm vi, lỗi đã tái hiện và bằng chứng mới. Các bảng mốc 05 và lịch sử bên dưới được giữ nguyên làm hồ sơ, không được hiểu là đã chạy lại trong đợt này.

- MP-02: chặn response danh sách cũ ghi đè tìm kiếm mới, thao tác trùng và điều hướng xung đột; đổi CV xóa ngay kết quả/consent nộp cũ, kể cả lỗi kích thước tại client. Browser tổng hợp mới 5/5; browser cũ 4/4 trên build hiện tại.
- MP-05/16: đăng nhập có body cap 16 KiB và throttle 5/phút/IP từ đợt trước; đợt này sửa bypass đổi JWT subject. Vẫn thiếu verification/recovery/revocation và thiết kế proxy/shared quota cho deployment.
- MP-08/09/16: giữ đuôi PDF/DOCX khi rút gọn tên file; Unicode không bị cắt đôi, đường dẫn/ký tự điều khiển bị loại. Storage quan sát token hủy trước I/O. Chưa sửa tên lỗi đã lưu hoặc triển khai retention/xóa CV.
- MP-15/16: ngân sách Copilot 25.000 ký tự giờ bao gồm toàn bộ prompt, giữ câu hỏi và báo partial khi rút gọn CV; context bắt buộc quá lớn bị từ chối trước HTTP. Header no-store bổ sung cho hai controller phỏng vấn; không bật automation.
- MP-17: sửa test JWT chỉ kiểm tra có response thành kiểm tra 401/403/404 thực; endpoint anonymity/role có inventory rõ. Final API 161 PASS, Application 206 PASS, Infrastructure AI/storage 73 PASS, frontend contracts 14 PASS. Không cộng subset/rerun thành test mới; không phải toàn solution hoặc PostgreSQL acceptance.
- Việc nguồn tiếp theo: giới hạn dung lượng JD/tiêu chí và throttling các trigger AI recruiter. Hiện nguồn chưa có budget rõ cho JD, chưa có rate policy riêng cho Analyze/screening/Copilot; publication >20 tiêu chí còn lệch với capacity self-check 20. Cần chốt contract trước thay eligibility hoặc tự cắt nội dung.
- MP-19/20 vẫn chưa đóng: DB authentication containment, parser hard isolation, lifecycle dữ liệu/tài khoản, AI quality và deployment; n8n durable dedupe/OAuth/live integrations là gate riêng. Không kết nối DB/provider, reset, đổi schema/HBA/credential hoặc deploy trong đợt này.

## Trạng thái hiện tại — mốc 05 (ưu tiên hơn các đoạn lịch sử bên dưới)

Bằng chứng mới: `milestone05_hour_2026-10-28.md`; kế hoạch AI thật: `live_ai_readiness_2026-10-28.md`. Backend/frontend đã chạy đủ hai luồng từ browser qua HTTP thật và PostgreSQL riêng; AI/embedding synthetic. Không gọi MVP với AI thật/public đã hoàn tất. Phạm vi và phê duyệt mới của người dùng được áp dụng; các ranh giới ghi trong baseline audit phía dưới là lịch sử, không thay thế authorization hiện tại.

| Task | Trạng thái hiện tại và giới hạn |
|---|---|
| MP-01 | Contract /100 có; chất lượng/calibration/human review còn thiếu |
| MP-02 | Session/mode isolation có browser evidence; thêm 401/idle expiry và chống old401 làm mất phiên mới |
| MP-03/04 | Development tuple/auth/schema có bằng chứng sprint2; mốc05 chạy HTTP/browser smoke9/9, không migrate/reset hoặc retest password authentication |
| MP-05 | Candidate actual JWT/login đã pass; tài khoản recruiter thật còn chờ thông tin nhập riêng; account verification/recovery chưa xong |
| MP-06/07 | Thêm stale Resume retry không reset generation mới; JD completion kiểm tra description mới dưới lock. Crash/uncertain commit chưa đầy đủ |
| MP-08/09 | Upload/private download có HTTP/PG/browser evidence synthetic; parser cooperative cancellation có, process isolation chưa có |
| MP-10/11/12 | Thêm editor JD riêng, public snapshot không đổi ngầm, phân trang CV/runs20 mỗi trang và trạng thái chờ/lỗi. Offset pagination không phải cross-request snapshot |
| MP-13 | Private check qua browser/PG thật + parser/provider fake có oracle; provider thật/cost/quality chưa nghiệm thu |
| MP-14 | Consent riêng + concurrent apply/idempotent retry/current eligibility/rollback/lock cancellation có PG evidence; browser tải đúng file đã chia sẻ |
| MP-15 | Browser evidence/rank/human OnHold pass; score-quality/calibration chưa xong |
| MP-16 | Partial: bounded provider body/time, finite worker diagnostics, no-store, Retry-After có test; retention/withdrawal/delete/orphan reconciliation/hard resource isolation còn thiếu |
| MP-17 | Partial overall: các matrix/race cases đã liệt kê được kiểm thử thực, không suy ra coverage toàn bộ API/crash |
| MP-18 | Hai golden paths browser thật với AI synthetic đã pass; chưa provider acceptance hoặc mọi restart scenario |
| MP-19 | BLOCKED public: auth containment, secret/account/data lifecycle/resource/deployment gates |
| MP-20 | Deferred; không chạy n8n/live integrations |

Fresh selected evidence mốc05: Infrastructure All66 PASS (59 PG + 7 guard); API GoldenPath7 PASS; API selected96 PASS; Application167 PASS; AI offline60 PASS; frontend contracts14 PASS, offline browser4 PASS; Development HTTP/browser smoke9 PASS và cleanup đúng một Candidate tổng hợp. Parser19 ở mốc04 là lịch sử, không rerun. Không cộng reruns thành full-suite total.

Mốc kế tiếp: giải quyết authentication containment theo kế hoạch cụ thể, chuẩn bị AI thật với synthetic samples/request-cost cap; song song lifecycle/quota/account release gates. Không bật worker trên queue Development chưa rà. Chưa cần n8n/OAuth/Gmail/Calendar cho core; deployment sau public gates.

## Lịch sử sprint 1–3 — 2026-10-28

**Trạng thái mới nhất:** xem `sprint03_result_2026-10-28.md`. Isolated PostgreSQL: 43 PASS; API full-flow/terminal: 4 PASS; AI/storage/guard offline: 40 PASS. Các test dùng AI giả. Password sai vẫn được chấp nhận trên database kiểm thử mới: public release còn bị chặn bởi authentication containment. Không reset Development/test lịch sử. MP-06/07 đã có bằng chứng PostgreSQL cho các race được liệt kê; crash/uncertain-commit chưa hoàn tất.

**Cập nhật mới hơn:** `sprint02_result_2026-10-28.md`: Development IPv4 probes đã pass, schema marketplace đã áp dụng có backup; API local và Candidate Live smoke/browser đã chạy. Recruiter workspace/download/upload hardening đã có source và test; worker/AI thật vẫn tắt. Các trạng thái lịch sử bên dưới không được xem là trạng thái mới nhất.

Chi tiết: `sprint01_result_2026-10-28.md`. Không thay thế acceptance criteria bên dưới.

| Task | Trạng thái mới |
|---|---|
| MP-01 | Contract và golden-case tests đã có; human review/calibration còn pending |
| MP-02 | Sửa source và browser offline pass cho mode/session/late response/failed Job switch; chưa có live API acceptance |
| MP-06 | Source đã sửa generation/age recheck dưới row lock và reset cùng transaction; race test PostgreSQL bắt buộc chưa thực hiện, task PARTIAL |
| MP-07 | Worker ghi batch trong transaction có claim fence; 11 worker mock tests pass, 3 PostgreSQL batch cases đã compile nhưng chưa chạy; task PARTIAL |

Chưa áp dụng schema, bật worker, gọi provider hoặc kết nối database trong sprint này. MP-03/04 và PostgreSQL acceptance vẫn cần phạm vi thực thi riêng.

## Mục tiêu nghiệm thu
1. Nhà tuyển dụng: có tài khoản Recruiter tin cậy → quản lý Job của mình → tạo/phân tích/duyệt JD → công khai → upload hoặc nhận CV có đồng ý → xem CV gốc → AI screening/ranking/evidence → người tuyển dụng quyết định.
2. Người dùng thường: xem JD công khai → đăng ký/đăng nhập Candidate → upload CV để tự kiểm tra → xem điểm phù hợp và minh chứng riêng tư; nộp hồ sơ là hành động riêng có consent.
3. AI hỗ trợ, không tự quyết định tuyển dụng. /100 là điểm phù hợp hiện có, chưa phải % tiêu chí thực sự đạt.

## Quy tắc thực hiện
- Các mã MP-01..MP-20 là backlog MỚI được đề xuất từ audit, không ánh xạ task B5/B6/C/D/E cũ.
- Source hiện có được hoàn thiện và kiểm thử, không làm lại toàn bộ hệ thống.
- Từng task kết thúc bằng files changed, tests thực chạy, giới hạn và blocker; không lấy pass count lịch sử làm nghiệm thu.
- Task source/unit có thể chuẩn bị offline; DB/schema/provider/deployment chỉ khi có phạm vi cụ thể được duyệt.
- Không mặc định giữ toàn bộ test cũ trên database Development; chưa có quyền reset bất kỳ DB nào trong audit này.

## Thứ tự và dependency
Đường đi quan trọng:
MP-01 → MP-02; MP-03 → MP-04 → MP-05.
MP-06 → MP-07 trước mọi worker screening acceptance.
MP-08 → MP-09; MP-05 → MP-10 → MP-12 → MP-11.
MP-13 dựa MP-01/04/05/08; MP-14 nối MP-13 với MP-07/09; MP-15 hoàn chỉnh review.
MP-16 + MP-17 → MP-18 → MP-19.
MP-20 để sau, không chặn core.

Các việc có thể song song về kỹ thuật (không phải lệnh tạo agent): UI Demo/Live, source queue fix, contract score và thiết kế protected CV APIs. Không chạy nhiều tác vụ DB-mutating nếu chưa có isolation.

## Bảng điều hành
| Task | Ưu tiên | Đầu ra |
|---|---|---|
| MP-01 | P0 | Chốt hợp đồng sản phẩm và ý nghĩa điểm số |
| MP-02 | P0 | Sửa tách biệt Demo/Live và state theo tài khoản/Job |
| MP-03 | P0 | Nghiệm thu lại kết nối Development bằng role hiện có |
| MP-04 | P0 | Review và cài schema Marketplace có kiểm soát |
| MP-05 | P0 | Hoàn thiện đăng nhập hai vai trò và cấp tài khoản recruiter |
| MP-06 | P0 | Sửa stale recovery và reset entity phụ thuộc |
| MP-07 | P0 | Fence mọi ghi kết quả screening và rank |
| MP-08 | P0 | Hợp nhất an toàn upload recruiter và Candidate |
| MP-09 | P0 — yêu cầu cốt lõi | Xem/tải CV gốc có phân quyền |
| MP-10 | P1 | Dashboard Job riêng của recruiter |
| MP-11 | P1 | Hoàn chỉnh JD → tiêu chí → publication |
| MP-12 | P1 | Theo dõi processing/run và trạng thái lỗi |
| MP-13 | P0 cho user-facing flow | Nghiệm thu private self-check thật |
| MP-14 | P1 — cầu nối hai luồng | Nghiệm thu nộp hồ sơ và phía recruiter nhận CV |
| MP-15 | P1 | Review AI rõ ràng cho recruiter và kiểm định score |
| MP-16 | P0 trước public | Vòng đời CV riêng tư, logging và tài nguyên |
| MP-17 | P0 gate | Kiểm thử authorization và PostgreSQL integration độc lập |
| MP-18 | P0 gate trước gọi MVP hoàn chỉnh | Hai golden paths end-to-end từ browser thật |
| MP-19 | P0 trước Internet | Release gate cho public portfolio/pilot |
| MP-20 | P2, không chặn2luồng hiện tại | Automation phỏng vấn/n8n — backlog sau core |

## MP-01 — Chốt hợp đồng sản phẩm và ý nghĩa điểm số
- **Ưu tiên:** P0.
- **Hiện trạng:** Cần chốt phần điểm số; hai vai trò đã được duyệt.
- **Phụ thuộc:** Không có.
- **Việc cần làm:** Phân biệt điểm tương đồng /100 với % tiêu chí đạt; thống nhất Pass/Fail/Unknown, cách trình bày khi thiếu minh chứng và khi hard-filter Fail. Xác định trigger AI: sau upload/submit thì parsing tự chạy; screening theo thao tác recruiter trước, không tự Reject/Shortlist.
- **Phạm vi chính:** docs/source-of-truth/PRD.MD; ARCHITECTURE.md; CandidateScoringEngine; HardFilterEngine; Contracts.cs; frontend ResultPanel.
- **Hoàn tất khi:** Có ví dụ đầu vào/đầu ra cho phù hợp cao, thiếu bằng chứng, hard-fail và CV không có text. Không đổi công thức/weights/threshold ngầm. Xác nhận rõ chỉ xem JD không chia sẻ CV; chỉ apply mới chia sẻ.
- **Kiểm thử bắt buộc:** Golden cases được reviewer người đánh giá; kiểm tra nhãn /100 không bị gọi là xác suất trúng tuyển. Nếu muốn % tiêu chí thật, phê duyệt công thức + định nghĩa evidence trước khi sửa.
- **Ranh giới phê duyệt:** Chốt quyết định sản phẩm; chưa sửa schema hay gọi provider.

## MP-02 — Sửa tách biệt Demo/Live và state theo tài khoản/Job
- **Ưu tiên:** P0.
- **Hiện trạng:** Lỗi đã tái hiện trong audit.
- **Phụ thuộc:** MP-01.
- **Việc cần làm:** Xóa dataset demo ngay khi sang Live, hiển thị loading/error thay vì giữ thẻ cũ. Reset hoặc gắn state vào mode/user/job; hủy/bỏ response cũ. Xóa dữ liệu ứng viên demo khi đổi phiên/mode, không dùng kết quả recruiter Job trước cho Job sau.
- **Phạm vi chính:** frontend/src/main.jsx; demo.js; api.js; tests/browser.mjs; contracts.test.mjs.
- **Hoàn tất khi:** API503 khi Live => không còn Job demo dưới nhãn Live; không tự fallback. Không có history cross-account/mode; chuyển Job không mang requirements/results cũ.
- **Kiểm thử bắt buộc:** Browser intercept503:3 demo cards → Live0 cards + lỗi. Rapid mode switch/logout/in-flight response; đổi recruiter Job A→B. Không cần database thật.
- **Ranh giới phê duyệt:** Sửa source/UI và test local; không thay DB.

## MP-03 — Nghiệm thu lại kết nối Development bằng role hiện có
- **Ưu tiên:** P0.
- **Hiện trạng:** M19 Status B; hiện trạng runtime chưa được audit.
- **Phụ thuộc:** MP-01; có thể song song MP-02.
- **Việc cần làm:** Xác nhận target cvflow_dev/public/cvflow_dev_app và đường IPv4 đã được chứng minh trước. Kiểm tra password sai bị từ chối, mật khẩu hiện có kết nối thành công2 lần; xác nhận DB/current_user/server major. Giữ SCRAM, không tái tạo role/rotate password.
- **Phạm vi chính:** M18/M19 cumulative report; private config mechanism; bounded Npgsql probe.
- **Hoàn tất khi:** Có bằng chứng Windows→đúng DB/role; không dùng postgres runtime, cvflow_test_user hay port5432 fallback. Nếu source policy/transport khác, ghi blocker thực tế.
- **Kiểm thử bắt buộc:** Negative28P01 và2 fresh correct-secret connections; không dữ liệu ứng viên. Nếu thất bại, không thay firewall/HBA/relay theo suy đoán.
- **Ranh giới phê duyệt:** Cần phê duyệt riêng kết nối/probe và mọi host-only private config update; không đổi credentials.

## MP-04 — Review và cài schema Marketplace có kiểm soát
- **Ưu tiên:** P0.
- **Hiện trạng:** Script/mapping đã có, chưa áp dụng.
- **Phụ thuộc:** MP-03.
- **Việc cần làm:** Xác nhận metadata target/constraint users_role_check; review backup và rollback không phá dữ liệu. Áp dụng transactional schema_001.sql nếu đúng điều kiện; kiểm tra Candidate role constraint,3 bảng,FK/unique/index vàCRUD grants đúng runtime role.
- **Phạm vi chính:** docs/agent/marketplace/schema_001.sql; MarketplaceConfiguration; CVFlowDbContext.
- **Hoàn tất khi:** Script không chạy được trên sai DB hoặc cài một phần; job cũ không tự public. Quyền runtime không CREATE/owner/superuser. Không reset/recreate.
- **Kiểm thử bắt buộc:** PostgreSQL thực: đọc catalog sau migration; rollback transaction failure; schema mismatch stop. Xác nhận dữ liệu cũ được bảo toàn, không đọc PII trong báo cáo.
- **Ranh giới phê duyệt:** Cần phê duyệt riêng schema/grant + backup. Không áp dụng trong task audit này.

## MP-05 — Hoàn thiện đăng nhập hai vai trò và cấp tài khoản recruiter
- **Ưu tiên:** P0.
- **Hiện trạng:** Candidate đăng ký có source; login/provisioning live chưa nghiệm thu.
- **Phụ thuộc:** MP-04.
- **Việc cần làm:** Thống nhất normalize email giữa register/login và xử lý collision dữ liệu cũ; không bulk update mù. Chọn quy trình cấp Recruiter qua Admin/trusted operator; không cho request đăng ký tự chọn Admin/Recruiter. Bổ sung quản lý lỗi/phiên hết hạn; xác minh email/recovery theo gate public.
- **Phạm vi chính:** AuthService; UserPersistence; MarketplaceService.RegisterAsync; AuthController; JWT configuration; frontend auth.
- **Hoàn tất khi:** Candidate đăng ký/login được; recruiter được cấp qua đường tin cậy; Candidate bị403 tại recruiter routes; inactive user không được login. Không email enumeration; không log password/token.
- **Kiểm thử bắt buộc:** Actual JWT HTTP tests cho Recruiter A/B, Candidate A/B; email hoa/thường/khoảng trắng, duplicate/race, expired/invalid JWT. Mocks không thay cho HTTP acceptance.
- **Ranh giới phê duyệt:** Tạo tài khoản/credential thật cần phê duyệt riêng; source tests dùng danh tính tổng hợp.

## MP-06 — Sửa stale recovery và reset entity phụ thuộc
- **Ưu tiên:** P0.
- **Hiện trạng:** Khoảng trống source được xác nhận.
- **Phụ thuộc:** MP-01; source có thể song song MP-03/04.
- **Việc cần làm:** Fence bằng generation/token/age đã quan sát ở chính câu mutation; bảo đảm retry increment một lần. Đảm bảo dependent status reset không ghi đè một generation vừa được reclaim hoặc hoàn tất. Giữ filter job_type/entity_type.
- **Phạm vi chính:** AIProcessingJobRepository.RecoverStaleJobsAsync/FailJobAsync và dependent-reset; worker repository tests.
- **Hoàn tất khi:** Worker mới không bị recovery cũ thu hồi; không double retry/DLQ sai; dependent Job/Resume/Run nhất quán. Không giữ transaction qua HTTP AI.
- **Kiểm thử bắt buộc:** Hai recovery actors + một claimant, independent DbContexts, barrier-controlled race; kiểm tra trạng thái durable bằng fresh context. Không chỉ ép token rồi test finalize.
- **Ranh giới phê duyệt:** Source/unit tests được tách khỏi PostgreSQL-writing tests; test DB đích phải được duyệt.

## MP-07 — Fence mọi ghi kết quả screening và rank
- **Ưu tiên:** P0.
- **Hiện trạng:** Finalize có fence; các commit trước còn thiếu.
- **Phụ thuộc:** MP-06.
- **Việc cần làm:** Đưa ownership guard vào transaction chứa business writes, không chỉ final status. Chọn thiết kế commit theo architecture INV-10 và xử lý run lớn có giới hạn; không tự thêm distributed infrastructure. Worker cũ mất quyền phải ngừng writes/rank.
- **Phạm vi chính:** ScreeningProcessingWorker; CandidateScreeningResultPersistence; ScreeningRunPersistence; integration tests.
- **Hoàn tất khi:** Stale worker không thay đổi result/evidence/evaluation/rank của generation mới. Job Completed chỉ khi toàn bộ trạng thái cần thiết nhất quán; retry không để dữ liệu lẫn generation.
- **Kiểm thử bắt buộc:** Reclaim giữa AI processing và save; giữa result saves và ranking; timeout/rollback/restart. Assert business rows chứ không chỉ status cuối.
- **Ranh giới phê duyệt:** Phê duyệt design nếu thay transaction/schema; PostgreSQL test-writing riêng.

## MP-08 — Hợp nhất an toàn upload recruiter và Candidate
- **Ưu tiên:** P0.
- **Hiện trạng:** Guard mới chỉ ở self-check; upload recruiter còn gap.
- **Phụ thuộc:** MP-01; trước mọi enable upload/worker.
- **Việc cần làm:** Chặn Job Closed trước lưu file/enqueue và kiểm soát race với close. Dùng validator bounded cho cả2 đường: size/count/signature/container. Dispose streams. Tách lỗi chắc chắn chưa commit khỏi commit không rõ kết quả; không xóa file đã có record durable.
- **Phạm vi chính:** UploadResumeService; ResumesController; CvUploadGuard; LocalFileStorage; persistence boundary.
- **Hoàn tất khi:** Closed Job không nhận CV; file quá cỡ/sai loại bị từ chối; cancel/copy fail không để partial file; có đường reconciliation nếu DB outcome uncertain. Không phá CV đã submit.
- **Kiểm thử bắt buộc:** Adversarial file/zip, nonseekable stream, canceled token, close/upload race, lost commit acknowledgement và sentinel-file preservation.
- **Ranh giới phê duyệt:** Input giới hạn theo contract MP-01. Không test bằng CV thật.

## MP-09 — Xem/tải CV gốc có phân quyền
- **Ưu tiên:** P0 — yêu cầu cốt lõi.
- **Hiện trạng:** Thiếu HTTP/UI supported path.
- **Phụ thuộc:** MP-05,MP-08.
- **Việc cần làm:** Đề xuất API mới, chưa tồn tại: metadata/list CV theo Job và content theo ResumeId. Resolve Resume→Job từ server rồi RequireJobAccess; chỉ streaming qua IFileStorage. Bổ sung UI upload CV cho recruiter và nút mở/tải CV đã nhận.
- **Phạm vi chính:** ResumesController hoặc controller mới; application read service; metadata reader; IFileStorage; frontend api.js/recruiter view.
- **Hoàn tất khi:** Recruiter xem được CV thuộc Job mình quản lý; không xem private self-check chưa nộp. Không trả StorageKey/path hoặc token trong URL. Content type/filename/size headers an toàn, Cache-Control private/no-store; download an toàn trước nếu preview chưa được duyệt.
- **Kiểm thử bắt buộc:** Owner200, foreign/missing404, Candidate/anonymous403/401, tamperedID/path input, file thiếu, blob URL được revoke, không đưa JWT vào query.
- **Ranh giới phê duyệt:** Phê duyệt contract endpoint mới; preview parser/CSP nếu thêm thư viện phải review trước.

## MP-10 — Dashboard Job riêng của recruiter
- **Ưu tiên:** P1.
- **Hiện trạng:** Chưa có collection API; UI nhập ID thủ công.
- **Phụ thuộc:** MP-05.
- **Việc cần làm:** Đề xuất GET private-job list có paging/filter, chỉ creator hoặc Admin theo policy hiện có. Giao diện danh sách tạo/mở/sửa/đóng/đăng tin và trạng thái publication; không thay bằng danh sách public.
- **Phạm vi chính:** JobService/IJobRepository/queries; JobsController; frontend recruiter dashboard.
- **Hoàn tất khi:** Recruiter thao tác từ danh sách không cần copy GUID. A không thấy Job B; Candidate không dùng được. Empty/loading/error states rõ.
- **Kiểm thử bắt buộc:** Pagination ổn định; owner/Admin scope; legacyNULL-owner behavior; cache/state reset khi logout.
- **Ranh giới phê duyệt:** API source change; runtime test bằng dữ liệu tổng hợp.

## MP-11 — Hoàn chỉnh JD → tiêu chí → publication
- **Ưu tiên:** P1.
- **Hiện trạng:** Backend versioning có; UI/async progress còn thiếu.
- **Phụ thuộc:** MP-10,MP-12.
- **Việc cần làm:** Editor JD và tiêu chí có validation, thêm/bớt, rule cần thiết cho hard-filter trong phạm vi engine hiện có. Save trước confirm, xử lý409 khi baseVersion stale. Publish rõ ràng và snapshot revision; thay đổi JD không tự ghi đè bản công khai chưa được duyệt.
- **Phạm vi chính:** JobsController; AnalyzeJobDescriptionService; JobRequirementService; MarketplaceStore.PublishAsync; frontend requirements editor.
- **Hoàn tất khi:** Không confirm dữ liệu chưa lưu; rule thiếu hiển thịUnknown, không biến thànhFail. JobClosed/unpublish biến mất khỏi public. Recruiter biết public snapshot nào đang được dùng.
- **Kiểm thử bắt buộc:** Two-tab edits, confirm/publish race, clone private/unconfirmed, cancel/unpublish/reopen semantics được chốt; không tự sửa lịch sử screening.
- **Ranh giới phê duyệt:** Không mở rộng loại evaluation rule/weights ngoài contract được duyệt.

## MP-12 — Theo dõi processing/run và trạng thái lỗi
- **Ưu tiên:** P1.
- **Hiện trạng:** UI cần GUID và nút reload thủ công.
- **Phụ thuộc:** MP-06,MP-07,MP-10.
- **Việc cần làm:** Đề xuất status/list APIs theo owning Job cho JD processing, resumes và screening runs; trả trạng thái bounded/sanitized. UI tự polling có backoff/stop, chọn run theo danh sách; không trả worker token/payload/stacktrace.
- **Phạm vi chính:** Controllers/query DTOs; AI job/run stores; frontend progress/loading/retry UX.
- **Hoàn tất khi:** Không cần nhập RunId/ProcessingJobId. Worker tắt thì Pending được giải thích; timeout/DLQ/failed không biến thành spinner vô hạn. Không cho requester claim/reset queue trực tiếp.
- **Kiểm thử bắt buộc:** Unauthorized status query, retry/deadline/cancel/reload, stale response sau đổi Job; HttpPolling dừng ở terminal/unmount.
- **Ranh giới phê duyệt:** Mọi manual retry mutation cần contract riêng; không enable worker trong task UI.

## MP-13 — Nghiệm thu private self-check thật
- **Ưu tiên:** P0 cho user-facing flow.
- **Hiện trạng:** Source/offline tests có; chưa gọi provider/persist thật.
- **Phụ thuộc:** MP-01,MP-04,MP-05,MP-08.
- **Việc cần làm:** Kết nối public snapshot→bounded parser→profile/hard-filter/semantic engine→private store. Benchmark60s với1+chunks+requirements calls, kiểm soát concurrency/quota/cost. Nếu synchronous không đạt, lập thay đổi async riêng thay vì tăng timeout vô hạn.
- **Phạm vi chính:** MarketplaceService.CheckAsync; PrivateCvEvaluator; extractors; embedding service; candidate result/history UI.
- **Hoàn tất khi:** Người dùng nhận score/evidence theo đúng revision; hardFail/Unknown/no-text rõ; không score giả ngoài demo. Recruiter không thấy record/CV này. Failure/timeout có retry an toàn, không nhân bản uncontrolled.
- **Kiểm thử bắt buộc:** Trước dùng fake provider có oracle + PostgreSQL thật; sau đó synthetic-only live samples có phê duyệt. Test malformed/zero/NaN vector,768 dims, provider429/5xx/timeouts, result privacy.
- **Ranh giới phê duyệt:** Provider thật và chi phí/data-sharing phải duyệt riêng. Không dùng CV cá nhân làm fixture.

## MP-14 — Nghiệm thu nộp hồ sơ và phía recruiter nhận CV
- **Ưu tiên:** P1 — cầu nối hai luồng.
- **Hiện trạng:** Store transaction/consent có; live chưa xác minh.
- **Phụ thuộc:** MP-04,MP-07,MP-09,MP-13.
- **Việc cần làm:** HTTP flow có consent riêng, revision stale409, duplicate apply trả application gốc. UI nói rõ1hồ sơ/Job, không âm thầm thay CV. Từ application row recruiter mở CV/profile và theo dõi parsing; không chia sẻ private scores/history.
- **Phạm vi chính:** MarketplaceService.ApplyAsync; MarketplaceStore.ApplyAsync; application/resume queries; frontend consent/applicant UI.
- **Hoàn tất khi:** Self-check chưa apply không tạo Resume recruiter. Apply tạo đúng1 Resume+AI job+application trong cùng transaction; current owner mới xem được; worker xử lý tiếp đúng Job.
- **Kiểm thử bắt buộc:** Concurrent same-check/different-check submit, close/unpublish/republish race, rollback, lost receipt; Candidate B không apply check A; kiểm tra persistence sau restart.
- **Ranh giới phê duyệt:** Test data-writing riêng; không nộp thật/gửi email.

## MP-15 — Review AI rõ ràng cho recruiter và kiểm định score
- **Ưu tiên:** P1.
- **Hiện trạng:** Có review source, UI rawJSON/enum chưa hoàn chỉnh.
- **Phụ thuộc:** MP-01,MP-07,MP-09,MP-12,MP-14.
- **Việc cần làm:** UI candidate list/rank/profile/criterion evidence và gaps có tên người, trạng thái và source CV. Chuẩn hóa enum DTO thực; không sửa global JSON contract tùy tiện. Thử score trên bộ dữ liệu tổng hợp có labels; giải thích uncertainty.
- **Phạm vi chính:** RecruiterReviewQueryService; ScreeningResult DTOs; CandidateScoringEngine; frontend result/evidence views.
- **Hoàn tất khi:** Không rawJSON làm màn hình chính; hard-filter hiển thịPass/Fail/Unknown thay0/1/2. Quyết định Shortlist/OnHold/Reject do recruiter bấm; không auto-hire/reject.
- **Kiểm thử bắt buộc:** HTTP JSON schema tests, same candidate wrong run/Job, evidence traceability, ties/empty rankings, score finite0–100 và expected hardFail behavior.
- **Ranh giới phê duyệt:** Thay score model/threshold phải quaMP-01; không khẳng định AI accuracy từ unit tests.

## MP-16 — Vòng đời CV riêng tư, logging và tài nguyên
- **Ưu tiên:** P0 trước public.
- **Hiện trạng:** Chưa hoàn thiện.
- **Phụ thuộc:** MP-08,MP-09,MP-14; policy có thể thiết kế sớm.
- **Việc cần làm:** Chốt thời hạn lưu/xóa/withdraw với dữ liệu đã nộp; thiết kế storage references để xóa private check không làm mất CV recruiter đã được chia sẻ hợp lệ. Orphan reconciliation dựa committed records; sanitize provider logs/job errors; parser isolation và quota.
- **Phạm vi chính:** PrivateCvCheck/JobApplication/file store; services/workers; cleanup runbook; public launch configuration.
- **Hoàn tất khi:** Có consent/retention/audit tối thiểu không chứa secrets/rawCV; cleanup không quét/xóa thư mục tùy ý; có giới hạn tải và chi phí. Không thay bừa timestamp/role/schema để tiện cleanup.
- **Kiểm thử bắt buộc:** Timeout/cancel/commit-unknown/orphan restart; linked file retained on private deletion; synthetic secret/payload never reaches logs; parser stress within approved fixture size.
- **Ranh giới phê duyệt:** Retention/withdrawal là quyết định sản phẩm cần duyệt; deletion/job scheduling/service setup cần phạm vi riêng.

## MP-17 — Kiểm thử authorization và PostgreSQL integration độc lập
- **Ưu tiên:** P0 gate.
- **Hiện trạng:** Tests offline có; chưa có full live boundary acceptance.
- **Phụ thuộc:** MP-04..MP-16 theo luồng liên quan.
- **Việc cần làm:** Tạo test matrix2 recruiters/2 Candidates/Admin; actual JWT middleware và real DB target isolated. Negative checks cho mọi ID trực tiếp/quan hệ gián tiếp; constraints/locks/rollback/commit uncertainty. Dùng fake provider đầu tiên.
- **Phạm vi chính:** Existing tests + new integration harness; runtime_acceptance.md.
- **Hoàn tất khi:** Kết quả phân biệt unit/InMemory/PostgreSQL/HTTP/provider. Không reset Development hay cvflow_test bằng helper khi chưa được duyệt. Target guard và independent contexts.
- **Kiểm thử bắt buộc:** Seed hữu hạn synthetic; fresh-context durable assertions; race testsbarriers; restart evidence, no arbitraryhistoricalpass reuse.
- **Ranh giới phê duyệt:** Cần exact test DB/data-writing authorization; không tự tạo role/database/reset.

## MP-18 — Hai golden paths end-to-end từ browser thật
- **Ưu tiên:** P0 gate trước gọi MVP hoàn chỉnh.
- **Hiện trạng:** Browser hiện chỉ demo,0API requests.
- **Phụ thuộc:** MP-11,MP-13,MP-14,MP-15,MP-17.
- **Việc cần làm:** Browser dùng Live adapter: Recruiter tạoJD→analyze→review/confirm→publish; Candidatebrowse→login→upload→privatecheck→consentapply; Recruiter nhận/mởCV→screen→review→human decision. Tự kiểm chứng refresh/logout/persistence.
- **Phạm vi chính:** frontend/browser tests + actual approved local API, DB, controlled fake AI then approved real synthetic sample.
- **Hoàn tất khi:** Không GUID nhập tay, không fixed fixture score trong Live, CV mở được, privacy negative cases đạt, data survives refresh/restart. Desktop/mobile keyboard/loading/error behavior đạt.
- **Kiểm thử bắt buộc:** APIrequests thực được assert;2user cross-boundary; providers fake đúngdanhmục; test receipt+storage+DB not just screenshots.
- **Ranh giới phê duyệt:** Cho phép start API/worker cần reviewsyntheticqueue+flags riêng; không email/calendar.

## MP-19 — Release gate cho public portfolio/pilot
- **Ưu tiên:** P0 trước Internet.
- **Hiện trạng:** Chưa đạt.
- **Phụ thuộc:** MP-16,MP-17,MP-18.
- **Việc cần làm:** Review secrets/HTTPS/CSP/storage/private endpoints/account lifecycle/emailverification/recovery/quota/logs/backup/restore. Cài môi trường demo tổng hợp tách khỏi dữ liệu vận hành. Decide scopepilot, rollback và ownership vận hành.
- **Phạm vi chính:** Deployment/runbook/configuration review; full verification report.
- **Hoàn tất khi:** Không exposed CV directory, không tokenquerylog, không DBadminruntime; public UI biểu diễn score trung thực; security/runtime evidence mới đủ; operator duyệt deploy.
- **Kiểm thử bắt buộc:** E2E, targeted security regression, health/readiness without PII, rollback drill và restoreverification theo phạm vi duyệt.
- **Ranh giới phê duyệt:** Deploy/network/DNS/credentials/provider spending/backup restore là approval riêng. Không tự public sau tests.

## MP-20 — Automation phỏng vấn/n8n — backlog sau core
- **Ưu tiên:** P2, không chặn2luồng hiện tại.
- **Hiện trạng:** FAKE/BLOCKED durable dedupe.
- **Phụ thuộc:** Sau integrated core; authorization riêng.
- **Việc cần làm:** Giữ approval human, durable dedupe/unknown-outcome reconciliation trước Gmail/Calendar; kế thừa TASK023F.3 thay vì tạo mapping C/D/E giả.
- **Phạm vi chính:** Existing outbox/n8n contracts and canonical task map.
- **Hoàn tất khi:** Không gọi luồng này hoàn tất chỉ vì fake workflow JSON hợp lệ. OAuth/live side effects được duyệt riêng.
- **Kiểm thử bắt buộc:** Crash/retry/duplicate provider outcome+current approval tests theo task gốc.
- **Ranh giới phê duyệt:** Không cần thực hiện để đạt mục tiêu2vai trò vừa chốt.

## Mốc báo cáo cho người dùng
- **Hiện tại:** xem bảng mốc 05 ở đầu tài liệu: đã integrated browser + API/PG với provider synthetic; AI thật/public chưa sẵn sàng. Các mốc dưới giữ làm tiêu chí, không phải bằng chứng đã đủ mọi acceptance criterion.
- **Mốc 1 — luồng thao tác đủ:** MP-02/05/09/10/11/12/15; không cần nhập GUID, recruiter mở CV được. Có thể fake provider có nhãn trong giai đoạn chuẩn bị.
- **Mốc 2 — MVP tích hợp local:** MP-03..MP-18 liên quan core đạt; HTTP/JWT/DB/AI contract được chứng minh, bộ test synthetic end-to-end thật; phải ghi rõ provider giả hay thật.
- **Mốc 3 — public/pilot:** MP-19 đạt; không suy ra từ việc frontend build thành công.
- Không báo phần trăm hoàn thành project nếu chưa có task baseline/weight được duyệt.

## Bắt đầu ở đâu
**Đoạn dưới là kế hoạch ban đầu của audit; không phải task tiếp theo hiện tại.** Task còn lại và thứ tự mới ở mốc 05 phía trên.
**Sprint đầu đề xuất: MP-01 + MP-02 + source preparation MP-06/07 + design MP-09.**
Song song chuẩn bị quyền thực thi MP-03/04. Không bật worker để thử trước khi hai lỗi fencing được sửa.
Sau đó MP-05/08/10/12/11; nối candidate self-check/consent/application; cuối cùng nghiệm thu cross-role end-to-end và public gate.
Không cần chạy Google OAuth/Gmail/Calendar để hoàn thành mục tiêu cốt lõi này.
