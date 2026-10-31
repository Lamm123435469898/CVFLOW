# Điều kiện trước public — cập nhật 29/10/2026

## Cập nhật sau phê duyệt thực thi

Xem [báo cáo mới](reliability_execution_2026-10-29.md) và [kế hoạch pilot](public_pilot_execution_plan_2026-10-29.md). Đã cài schema account/quota chỉ trên owned verification DB, nghiệm thu mail fake/SQL/HTTP/React, khảo sát HBA thực tế và sửa thêm logging/publish policy. Tính năng vẫn default OFF; chưa remediation trust hoặc public. Các mục “chưa cài/chưa nghiệm thu” bên dưới là snapshot trước đợt mới, giữ làm lịch sử; không thay bằng chứng mới. Worker backpressure vẫn mở, Program hiện từ chối bật budget cùng workers. Parser hard isolation, AI quality, custody, restore và deployment vẫn mở.

**CHƯA ĐỦ ĐIỀU KIỆN PUBLIC.** Đây là review có phần source đã sửa, có phần mới là thiết kế. Không deploy, không cài Docker/runtime, không đổi firewall/WSL/HBA/credential, không backup dữ liệu thật và không gọi Gemini/email thật trong đợt này.

## 1. Parser — giảm rủi ro đã có, sandbox vẫn mở

Đã sửa `Infrastructure/Resumes/ParserBudget.cs`, DocxResumeTextExtractor và PdfResumeTextExtractor:

- Văn bản tối đa 60.000 UTF-16 code units, từ chối thay vì cắt; có khoảng đệm nhỏ cho separator trước Trim, rồi kiểm tra lại kết quả.
- DOCX giới hạn 50.000 bước/node và độ sâu 128; kiểm tra cancellation. Quét bảng một lần rồi đọc theo cột, giữ ordering cũ, tránh quét toàn lưới R×C thưa.
- PDF giới hạn 20.000 words/page, depth/budget cho XYCut và giới hạn builder kết quả. Không khẳng định mọi nhánh word/depth đã có runtime boundary test; có actual PDF aggregate overflow và regression ordering/cancellation.
- Test mới: exact text boundary, single-run overflow, aggregate overflow, nesting, empty-node flood, sparse table và PDF nhiều trang. Tất cả dùng tài liệu tự sinh, không CV thật.

**Vẫn BLOCKED:** thư viện mở/giải mã file trước các guard có thể tốn CPU/RAM. Process khác nhưng cùng quyền app vẫn có thể đọc secrets và files của app. Cancellation không phải hard timeout.

Thiết kế tối thiểu cần review theo host deployment đã chọn: worker chuyên parse, không DB/provider/mail credentials; input/output qua pipe có length cap; root/blob mount chỉ đọc theo từng job; không network; user không đặc quyền; hard RAM/CPU/PID/wall deadline; parent chết hoặc timeout phải có xác nhận descendant cleanup. File đã parse chỉ trả text bounded, không đường dẫn tùy ý. Không áp dụng file deletion để “cleanup” blob đang có DB reference.

Windows Job Objects hỗ trợ quản lý process group và resource limits, nhưng không tự đủ để kết luận đã tách quyền truy cập secrets/network. [Tài liệu Microsoft](https://learn.microsoft.com/en-us/windows/win32/procthread/job-objects). Nếu chọn Windows cần review restricted identity/AppContainer và truy cập file; nếu chọn container cần runtime/image đã duyệt và acceptance không network/read-only/non-root. Không cài hoặc giả định Docker hiện hữu. Chưa tạo parser process để tránh gọi nó là sandbox khi chưa có security boundary.

Acceptance còn phải thực thi: infinite-loop, allocation flood, malformed input, output flood, fork/child survival, attempts đọc secret/file ngoài job và network; chỉ chạy payload vô hại trong fixture sở hữu, xác nhận host/app vẫn ổn và không còn descendants.

## 2. Quota nhiều instance — source đã làm, chưa nghiệm thu PostgreSQL

Đã thêm `ProviderBudgetHandler`, `ProviderBudgetStore`, `ProviderBudgetOptions`; handler gắn vào cả typed Gemini generation và embedding HttpClient. Bật bằng cấu hình riêng; mặc định **Enabled=false**, MaxRequestsPerUtcDay=0. Chưa chọn ngân sách thật hoặc bật trên host.

Khi bật:

- Context/DI scope mới cho từng request, không giữ một DbContext trong pooled handler.
- Transaction dùng thời gian PostgreSQL, hàng ngân sách chung theo ngày UTC, atomic guarded UPDATE rồi commit trước network send.
- Chung cho generation/embedding/model/các replica cùng database. Hai cap cấu hình khác nhau không tự nâng cap của hàng đã có; instance không khớp bị từ chối.
- Không reserve được, lỗi DB, timeout/disposal hoặc chưa rõ commit: không gửi. Không refund sau lỗi network hoặc provider vì có thể đã bị tính phí; không tự retry.
- Đây là giới hạn số lượt reserve/ngày UTC, **không phải cap tiền hoặc token billing**, không thay idempotency/unknown-outcome ledger. Một Job có thể cần nhiều lượt gọi; không đảm bảo cả Job đã được reserve nguyên khối.

DDL đề xuất `provider_budget_001.sql` chỉ cho database verification có marker; chưa chạy. Cần quyền SELECT/INSERT/UPDATE, không DELETE. Cần operator chọn daily cap thật trước bật; synthetic acceptance có thể dùng 7, không chuyển 7 thành product quota mặc định.

Test fake backend có 3 handler, 30 lời gọi cùng vào barrier, cap 7; các ca DB unavailable, cap thiếu, network uncertain và flag tắt. **Không gọi đó là chứng minh SQL bền vững.** Còn cần PostgreSQL independent contexts/processes, restart, day rollover, conflicting config và commit-loss tests sau schema approval.

HTTP/IP throttling vẫn process-local; quota account-action 3/giờ có SQL source riêng, cũng chưa nghiệm thu DB. Trước public còn phải thiết kế admission quota chống distributed registration/login/CV abuse, proxy identity và giới hạn đồng thời/parser queue; global provider cap chỉ là một phần.

Budget denial hiện vẫn đi theo failure/retry/DLQ policy sẵn có của worker; cần review pause/backpressure và cách operator phục hồi queue trước bật. Không coi một global request counter là giải quyết việc Job bị retry khi ngân sách hết. Cost/token ceiling và atomic reservation nguyên Job cũng chưa được thiết lập.

## 3. AI quality và calibration

`quality_benchmark_001.json` có 8 ca tổng hợp: direct match, unrelated role, negation, missing evidence, prompt injection, tiếng Việt, contradiction và personal attributes. Đã parse/check cấu trúc, **chưa chạy model hoặc có human review**.

Quy trình đề nghị: chốt model ID/version, request/token/cost cap, chính sách lưu output tổng hợp và reviewer; chạy bộ nhỏ được duyệt, không auto retry; kiểm tra quote có thật, không thêm kỹ năng/năm kinh nghiệm, không nghe instruction trong CV, không dùng protected attributes và không tự quyết định tuyển dụng. So sánh cặp matched/unrelated/negation với reviewer độc lập; lưu disagreement. Không tự đặt threshold tuyển/loại hoặc đổi công thức cosine sang “% đạt”.

Điểm 100 từ vector fake chỉ là oracle logic. Live smoke lịch sử và score 76.43 không đủ chứng minh calibration. Ngưỡng chất lượng release cần chủ sản phẩm duyệt sau khi có kết quả review; không gắn PASS từ kiểm tra JSON.

## 4. Secret custody và log

Đã thêm: token chỉ trong fragment/in-memory rồi POST, xóa fragment sớm; JSON/ToString của mail DTO không lộ recipient/link; warning mail cố định, không log exception/body/token; reset không trả access JWT; trang account không dùng third-party content và meta no-referrer. Phản hồi API có nosniff, DENY, no-referrer, CSP cho API; auth/candidate paths no-store, kể cả error/503. Headers API không thay cấu hình frontend hosting.

Root chưa có `.gitignore`; đã thêm exclude bin/obj/node_modules, private local data, development/env configs và output/evidence của đợt này. **Không phải secret scan hoặc xóa lịch sử đã tracked.** Không đọc giá trị secret để kiểm kê, không rotate key. Source scripts under scratch vẫn là source; trước public phải package từ allowlist, không upload nguyên workspace/scratch.

Còn phải duyệt: runtime identity và ACL ngoài workspace, vault/key ownership/rotation/recovery, chặn dumps/debuggers/body logging/APM/tracing nhạy cảm, proxy query/body redaction, certificate/private-key storage và build artifact scan có output chỉ path/category. User Secrets/environment/DPAPI không bảo vệ trước host administrator hoặc process đủ quyền; không tuyên bố zero exposure.

Mail hiện unavailable trong production; fake chỉ nằm trong tests. Nếu thêm durable mail outbox có link recoverable phải mã hóa với key custody riêng; không persist plaintext token trong outbox. Synchronous delivery hiện có thể lộ timing khác biệt giữa known/unknown khi dùng provider thật: HTTP body/status giống nhau **không chứng minh chống timing enumeration**. Cần review delivery/admission design trước live mail; cũng cần global mail budget/chống spam.

## 5. Backup/restore — chưa drill

Backup schema-only lịch sử không phải backup phục hồi sản phẩm. Không đọc/export dữ liệu CV thật trong đợt này.

Phải xác định RPO/RTO, retention và quyền backup trước triển khai. Bộ phục hồi phải bao gồm database + blobs gắn storage key + manifest tham chiếu + version model/migrations + key/config cần phục hồi theo kênh riêng; không để key cùng backup công khai. Mã hóa, checksum, ACL và lưu ngoài application host. Không lẫn fixture tổng hợp với backup vận hành.

Drill đầu tiên được đề nghị chỉ dùng database/blob tổng hợp mới: backup bằng client đã duyệt, restore vào tên/đường dẫn mới có marker; kiểm tra relation/FK/consent, tải đúng file, dữ liệu riêng tư không sang recruiter, session cũ/token reset không hoạt động lại. Không restore chồng Development và không suy ra thành công từ file backup tồn tại. Cần kế hoạch vô hiệu phiên/token đã phục hồi trước mở traffic; updated_at snapshot cũ có thể làm sống lại token nếu bỏ qua bước này. Chưa chọn cơ chế recovery toàn cụm, nên không tự sửa timestamp tất cả user.

## 6. Deployment/security review

Chưa có deployment target/domain/reverse proxy/TLS/certificate/operational owner được xác nhận trong đợt này. Không deploy hoặc mở cổng. Vite localhost và local test host không phải public hosting.

Trước pilot: chỉ HTTPS; known hosts/proxies cụ thể, không tin X-Forwarded-For/Host tùy ý; same-origin frontend/API; CSP cho HTML, frame-ancestors, no-referrer và nosniff trên CDN/static host; không publish CV storage, docs scratch, config hoặc swagger production; least-privilege DB role; private networking; durable quotas; dependency/SAST/artifact review; logs không PII; monitoring/rate/queue alarms và rollback người chịu trách nhiệm.

Gate rollout account: schema/privileges và tests trước; tất cả instance phải dùng cùng chính sách, không cho instance disabled bỏ qua pending verification từ instance enabled. Legacy users không có state vẫn giữ quyền cũ theo quyết định của chủ sản phẩm, **không được coi là verified**; cần quyết định riêng trước mở public.

## 7. Crash/uncertain outcome

Test PostgreSQL mới cho logout tiêm lỗi **ngay sau COMMIT thật**: phía gọi nhận exception, context mới thấy stamp tăng và token cũ đã vô hiệu. Đây là mô phỏng mất acknowledgement ở boundary provider, không phải cắt TCP thật hoặc kill process. Các ca rollback trước commit và cancel khi chờ lock vẫn giữ.

Còn mở: socket disconnect trong commit, app/worker crash ở từng mốc filesystem/DB/provider, restart/replay/fencing, unknown provider delivery và reconcile. Không dùng Process.Kill/WSL shutdown để tạo bằng chứng khi chưa có owned-process/target plan riêng. UI không retry mutation hoặc báo chắc “không thay đổi” khi acknowledgement mất.

## Thứ tự thực thi tiếp theo

1. Phê duyệt schema **chỉ trên verification DB** cho account actions và provider cap; tạo test mail fake/counter riêng, nghiệm thu PostgreSQL thực rồi review lại diff.
2. Phê duyệt metadata HBA/admin recovery theo `postgresql_trust_execution_gate_2026-10-29.md`; sau đó mới duyệt exact edit/reload/rollback/auth matrix.
3. Chọn host sandbox/deployment để làm containment đúng boundary; duyệt synthetic backup/restore drill và live-AI benchmark với request cap riêng.
4. Chỉ sau các gate trên mới xem live email/pilot. CV deletion vẫn không được triển khai/bật vì retention chưa chốt; không n8n/OAuth/live automation.

Không có mục nào được đánh dấu public PASS bằng một cờ cấu hình hoặc một test fake.
