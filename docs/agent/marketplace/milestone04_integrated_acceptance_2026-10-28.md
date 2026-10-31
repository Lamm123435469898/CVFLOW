# Mốc 04 — Hai luồng trên browser thật, concurrency và cancellation

Ngày: 2026-10-28. Phạm vi: một đợt triển khai/kiểm thử local theo yêu cầu làm mốc dài; không triển khai public, không gọi AI thật. Báo cáo này cập nhật bằng chứng của sprint 3, không thay thế các yêu cầu nghiệm thu còn thiếu.

## Kết quả sản phẩm

Đã chạy xuyên suốt frontend build hiện tại → HTTP Kestrel loopback → JWT/MVC/application services → PostgreSQL thật → storage/DOCX/worker/scoring thật. **Chỉ provider phân tích và embedding là synthetic**. Browser không mock API để trả kết quả thành công.

1. Recruiter đăng nhập, tạo Job riêng tư, phân tích JD, sửa và lưu tiêu chí, cấu hình kỹ năng bắt buộc, xác nhận, đặt Published rồi chủ động công khai snapshot.
2. Candidate đăng nhập, thấy JD công khai, chọn DOCX tổng hợp, đồng ý xử lý AI rồi nhận kết quả riêng tư. Chưa đồng ý nộp thì recruiter chưa có CV.
3. Thử DOCX hỏng qua HTTP thật: API trả 400; UI xóa kết quả cũ và không còn nút nộp từ kết quả cũ. Kiểm tra lại bằng file hợp lệ thành công.
4. Candidate đồng ý chia sẻ riêng rồi nộp. Recruiter nhận CV, tải đúng từng byte file gốc qua bearer header, theo dõi Parsed, chạy screening, mở minh chứng và chủ động chọn OnHold.
5. Recruiter đóng Job; Candidate vẫn mở được kết quả riêng tư đã lưu. Refresh làm mất phiên trong bộ nhớ đúng thiết kế; đăng nhập mới vẫn đọc được lịch sử/hồ sơ đã lưu. Candidate B không thấy lịch sử hay hồ sơ Candidate A và không có UI recruiter.

Điểm 100 trong fixture là oracle của vector giả đã biết, **không phải bằng chứng chất lượng Gemini** hoặc tỷ lệ tiêu chí đáp ứng. Không có quyết định tuyển dụng tự động.

## Sửa source

- `frontend/src/RecruiterWorkspace.jsx`: thêm editor cho đúng rule engine đã hỗ trợ: required_skill / equals_normalized. Không thêm rule năm kinh nghiệm, threshold hay công thức mới. Thiếu rule vẫn Unknown; rule có giá trị rỗng không lưu được. Trường nhóm giới hạn 100 ký tự theo domain. Khóa fieldset khi tải/lưu/xác nhận để tránh nhập trong lúc dữ liệu đang được thay thế; label/select dùng liên kết htmlFor/id rõ ràng.
  Sau khi rà screenshot, sửa thêm nhãn Job trong danh sách để cập nhật cùng thao tác Published/Closed; tải kết quả đồng thời tải lại trạng thái run; hiển thị hạng và phân biệt tiêu chí ưu tiên với hard-filter Unknown. Browser có assertions cho danh sách Published/Closed, run Completed và Hạng 1.
- `frontend/src/main.jsx`: lịch sử mở kết quả đã lưu độc lập với public JD hiện tại; JD đóng/404 không làm mất khả năng đọc kết quả riêng. Mỗi lần bắt đầu recheck xóa kết quả và consent nộp cũ; lỗi lần mới không để lại nút nộp với đánh giá cũ. Server vẫn kiểm tra quyền và eligibility khi apply.
- `src/CVFlow.Infrastructure/Marketplace/MarketplaceStore.cs`: chuẩn hóa ConsentedAt tới microsecond trước khi lưu/trả receipt. PostgreSQL không lưu tick 100ns của .NET; receipt lần đầu và retry qua context mới hiện bằng nhau, không đổi thời điểm đồng ý theo nghĩa nghiệp vụ.
- `src/CVFlow.Infrastructure/Resumes/PdfResumeTextExtractor.cs` và `DocxResumeTextExtractor.cs`: kiểm tra cancellation trước mở file, sau mở và trong các vòng/đệ quy do ứng dụng kiểm soát. Không trả kết quả thành công sau cancellation đã quan sát.

Cancellation là **cooperative**, không phải process isolation: PdfPig/OpenXml có đoạn synchronous không nhận token, kể cả mở/trích xuất/lazy parsing hoặc LINQ sorting. Chưa chứng minh hard deadline, giới hạn CPU/RAM hoặc chống mọi file gây treo/stack exhaustion. Không tạo Task.Run rồi bỏ task đang chạy để giả lập hủy thành công.

## Test harness và ranh giới an toàn

- `MarketplacePostgresGoldenPathTests.cs`: chuyển HTTP fixture từ TestServer sang Kestrel thật ở 127.0.0.1, port ngẫu nhiên; một case API và một case API + browser. Không chạy Program hoặc hosted worker loops của Development.
- `BrowserMarketplaceAcceptance.cs`: helper test-only, child Node/Edge dùng input tổng hợp qua stdin, không qua command arguments. Child environment được xóa rồi chỉ cấp các tên biến hệ điều hành cần thiết; không kế thừa biến DB/provider. stdout/stderr đọc riêng, giới hạn 16 KiB mỗi stream; tổng budget 120 giây. Các worker được gọi từng iteration trong fixture với token và giới hạn iteration, provider fake và HTTP client từ chối provider request. Browser chỉ cho page requests về đúng origin fixture. Đây không phải chứng minh mọi hoạt động nền Windows/Edge đều không có network.
- `frontend/tests/marketplace-golden.mjs`: hai vai trò và Candidate B, consent riêng, validation failure, file bytes, history/relogin/logout; chỉ xuất stage/category/count. Screenshot chỉ chứa dữ liệu fixture tổng hợp, không chụp màn hình mật khẩu. Browser đóng trong finally; timeout có fallback dừng cây process Windows thuộc fixture. Không có WSL/Linux process containment claim.
- `MarketplaceApplicationIntegrationTests.cs`: 11 ca PostgreSQL mới, context độc lập, target guard và marker trước reset. Hai ca 8 submitters đồng thời dùng cùng hoặc khác check của cùng Candidate vẫn trả một application/resume/queue. Ba ca eligibility hiện tại và ba ca thay đổi trong lúc submit chờ Job lock. Việc chờ được xác nhận từ pg_stat_activity của đúng backend PID thuộc fixture/current database/current role, không enumerate backend không liên quan. Một ca hủy trong lúc chờ khóa, một ca lỗi sau insert trước commit, một ca retry qua context mới sau receipt bị bỏ và Job đã đóng.
- `ResumeCancellationTests.cs`: bốn ca mới cho hai parser: precancel không chạm stream; token bị hủy khi đọc/mở tài liệu không được trả thành công. Các parser/layout regression cũ cũng chạy.
- `scratch/marketplace-run-postgres-tests.ps1`: thêm nhóm Applications; All bao gồm cả 11 ca mới. Target guard và nguồn credential hiện có được giữ nguyên.

Test database vẫn là `cvflow_verify_mp_cae2e0a47aa84e918782a13037d73883`, có marker của phiên tạo trước. Chỉ database này được reset. Không reset cvflow_dev/cvflow_test, không tạo database/role mới trong mốc này, không đổi schema, password, HBA, firewall hay relay. Không đọc CV thật.

## Bằng chứng thực chạy

| Nhóm | Kết quả cuối | Ý nghĩa |
|---|---|---|
| Infrastructure All | 54 PASS / 0 FAIL / 0 SKIP | 47 ca PostgreSQL và 7 target-guard synthetic; gồm 11 application cases mới |
| API GoldenPath | 5 PASS / 0 FAIL / 0 SKIP | Hai case HTTP/PG golden (một có browser) và ba resume terminal-state cases |
| API Auth/Marketplace/screening worker/upload controller chọn lọc | 80 PASS / 0 FAIL / 0 SKIP | JWT/MVC/InMemory/mocks theo từng test, không gọi đây là 80 ca PostgreSQL |
| Infrastructure Resumes | 19 PASS / 0 FAIL / 0 SKIP | Parser/layout/cancellation offline, có file tổng hợp thật |
| Frontend contract | 8 PASS / 0 FAIL | Node contract tests |
| Frontend offline browser | 2 PASS / 0 FAIL | Demo, mobile, lỗi 503 và tách phiên; không thay thế browser/API thật |
| Frontend production build | SUCCESS | Vite dùng dependency đã có, không cài/restore |

Không cộng số lần chạy lại thành test mới; không tuyên bố toàn solution đã chạy. AI transport 40 và Application 163 trong báo cáo trước là bằng chứng lịch sử, không ghi thành fresh ở đây.

Receipt browser mới nhất nằm ở `frontend/artifacts/marketplace-golden-receipt.json` (có observedAt, số HTTP thành công, provider SYNTHETIC). Số request thay đổi theo polling, không phải số test. Ảnh kiểm tra: `live-synthetic-private-check.png`, `live-synthetic-recruiter-review.png` trong cùng thư mục artifacts.

### Lỗi đã gặp và sửa, không bỏ qua

1. Bảy ca application lần đầu lỗi fixture FK: Job/Requirement được thêm cùng SaveChanges trong model không khai báo quan hệ EF tương ứng. Đã lưu Job trước requirement trong fixture; giữ nguyên FK thật, không sửa mapping/schema để test pass.
2. Tiếp theo 6/7 pass; equality của receipt qua context mới phát hiện độ chính xác timestamp PostgreSQL. Sửa source normalize microsecond rồi 7/7 pass; bổ sung lock/cancellation đạt 11/11. All cuối đạt 54/54.
3. Browser gốc không có rule editor đã pass. Khi mở rộng rule editor, bốn lần chạy mở rộng trả 4 pass / 1 fail ở phần selector. Chụp ảnh synthetic xác nhận select có mặt; label bao select khiến exact-label locator không có tên đơn giản như dự kiến. Sửa htmlFor/id, giữ assertion rule và giá trị rỗng; không bỏ ca lỗi. Fieldset và chờ aria-busy được bổ sung để không nhập giữa refresh. Sau đó browser mở rộng pass; ca recheck lỗi và relogin cũng pass.
4. Sau lần sửa trạng thái Job/run, chạy đồng thời hai browser suites gặp timeout tại boot/login: offline 0/2, golden 4/5. Không có bằng chứng đủ để kết luận source defect hoặc nguyên nhân hệ điều hành. Probe boot loopback sau đó trả 200 và không báo pageerror; chạy lại suites tuần tự, giữ nguyên assertions/deadlines. Offline cuối 2/2; xem kết quả golden cuối ở bảng trên. Startup flakiness khi chạy nhiều browser cùng lúc còn là giới hạn môi trường, không biến rerun thành bằng chứng đã chữa nguyên nhân.

## Thực thi lại

Không chạy các reset helpers trực tiếp trên Development. Chỉ với receipt/owned test database còn hợp lệ và công cụ hiện có:

```powershell
Set-Location D:\CVFlow\frontend
node node_modules/vite/bin/vite.js build
node --test tests/contracts.test.mjs
node tests/browser.mjs
Set-Location D:\CVFlow
.\scratch\marketplace-run-postgres-tests.ps1 -Group All
.\scratch\marketplace-run-postgres-tests.ps1 -Group GoldenPath
```

GoldenPath cần bản build frontend mới nhất, Node tại D:\node.exe và Edge tại đường dẫn pinned trong harness. Không tự cài công cụ hay chọn DB fallback. Kestrel fixture không dùng cổng Development 5067, không dùng Vite 5173 và đóng sau kiểm thử.

Sau build/test, API Development đã được đưa lên lại tại 127.0.0.1:5067, frontend 5173 đang có sẵn. Quan sát cuối: frontend 200, API public trực tiếp 200, public qua Vite proxy 200, private Job list không JWT 401. Worker, self-check AI và n8n vẫn OFF; không có service/startup task mới được cài. Các GET này không chứng minh mọi chức năng Development hoặc provider đã sẵn sàng.

## Còn thiếu / thứ tự tiếp theo

1. **Authentication containment trước public:** database verification trước đây chấp nhận password sai. Không sửa hoặc retest auth trong mốc này; Development SCRAM success không đóng được rủi ro cluster/TCP/socket. Cần một phương án remediation cụ thể có admin recovery và compatibility trước thay HBA/credential.
2. **AI thật:** consent/data sharing/cost, model compatibility, lỗi/quota và chất lượng cần nghiệm thu bằng dữ liệu tổng hợp có kiểm soát. Worker/self-check Development tiếp tục OFF; không biến provider fake thành kết quả AI thật trong UI Live.
3. **Tài khoản recruiter sử dụng thật:** helper bootstrap còn cần email người vận hành và password nhập riêng trên máy. Không tạo sẵn mật khẩu/tài khoản thật để tiện demo; fixture identities không tồn tại trong Development.
4. **Public gate:** parser process isolation/hard budgets, retention/withdrawal/deletion, verification/recovery account, pagination CV/run lớn, TLS/CSP/secret custody và backup/restore vẫn chưa hoàn tất.
5. **Crash/commit uncertainty:** tests hiện chứng minh transaction rollback và durable retry trong những ca nêu trên; chưa mô phỏng mọi network commit-ack loss, process crash/restart hay khôi phục storage orphan.

Không có n8n/OAuth/Gmail/Calendar/deployment hay thay đổi task mapping A02/A03/B5/C/D/E. A03/B5 runtime vẫn BLOCKED theo hồ sơ riêng.

## Agent learnings applied

- LEARN-001: phân loại build, offline, PostgreSQL và browser thực; không gọi fake AI là provider acceptance.
- LEARN-002/006: assertions không side effects, không rò quyền/file/history và không chỉ đếm PASS.
- LEARN-005: fixture gọi từng worker với routing hiện có và provider synthetic; không bật shared workers trên Development.
- LEARN-008/009: fresh contexts cho durable receipts/counts và backend PID riêng cho lock race.
- LEARN-010: giữ transaction ownership; không reset/xóa Development hay blind compensation khi commit chưa rõ.
- LEARN-011: dùng SharedDataSource, tách DbContext thay vì tạo datasource mới cho mỗi actor.

New learning candidates (không tự sửa AGENT_LEARNINGS.md): precision của receipt cần kiểm thử qua round-trip PostgreSQL; exact accessible labels cần kiểm thử bằng browser; fixture phải tôn trọng FK ordering khi model EF không mô tả quan hệ.

**Verdict: LOCAL SYNTHETIC FULL BROWSER FLOW VERIFIED FOR THE LISTED CASES — LIVE AI / PUBLIC RELEASE NOT READY.**
