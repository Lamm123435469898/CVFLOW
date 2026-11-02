# Bàn giao UI CVFlow — 02/11/2026

Đã hoàn thành lượt chỉnh giao diện local để chuẩn bị demo. Chưa commit, push hoặc deploy Render. Không gọi database, Gemini, Gmail, Calendar hay n8n trong đợt này.

## Thiết kế

Áp dụng `design-taste-frontend`, quy trình app screens. Tiếp tục direction đã có: Accent ladder, seed `201575871` trong `.taste-skill/recruiter-workspace/direction.json`; không redraw. Giữ DM Sans tự host và màu xanh CVFlow để đồng bộ với trang khám phá đã có. Thay màu accent hồng của thư viện bằng màu thương hiệu hiện hữu, giữ nguyên cách dùng màu: nền nhạt, trạng thái và hành động chính.

Câu hỏi mỗi màn: khám phá — JD nào đáng xem; chi tiết — yêu cầu gì và kiểm tra CV ở đâu; kết quả — minh chứng nào và có chủ động chia sẻ không; lịch sử — hồ sơ nào đã kiểm tra/nộp; recruiter — đang làm trên Job nào và bước xử lý tiếp theo; đăng nhập — truy cập đúng tài khoản.

Đặc trưng sản phẩm là bản tiêu chí có phiên bản nằm cạnh bằng chứng CV và quyền đồng ý chia sẻ riêng biệt. Không thêm số liệu, đánh giá khách hàng hay trạng thái gửi email giả. Các ảnh dùng dữ liệu Demo hiện có, không phải bằng chứng chạy staging.

## Đã đổi

- Recruiter: danh sách Job ở cột trái; Job đang chọn và bộ tiêu chí ở cột phải. Form tạo Job thu gọn, mở sẵn nếu danh sách rỗng. Màn hình nhỏ chuyển danh sách Job sang dải cuộn trong khung.
- Tiêu chí: mở rộng ô nội dung, tách quy tắc đánh giá thành dòng riêng; sửa checkbox/nút xóa chồng nhau ở bố cục đầu.
- Candidate: tăng cỡ chữ nội dung, độ tương phản, khoảng cách form, bằng chứng và vùng đồng ý chia sẻ; bố cục một cột trên điện thoại.
- Header: đánh dấu đúng màn hiện tại, bỏ nhãn sai `API LOCAL` khi dùng live trên staging.
- Đăng nhập và đặt lịch: đồng bộ chữ, khoảng cách, control và focus bàn phím.
- Copy: bỏ câu yêu cầu cấu hình backend/worker và mô tả localStorage khỏi giao diện người dùng; vẫn giữ trạng thái xếp hàng khác với gửi mail thành công.
- Không thay đổi API contract, quyền truy cập, logic đồng ý, AI, tuyển chọn hoặc automation.

File chính: `frontend/src/workspace.css`, `frontend/src/main.jsx`, `frontend/src/RecruiterWorkspace.jsx`. File CSS mới được import sau các stylesheet hiện hữu, không xóa phần thiết kế có sẵn. `frontend/tests/browser.mjs` cập nhật selector tiêu đề cũ và mở disclosure trước khi nhập Job.

## Kết quả kiểm chứng

- Production build Vite: PASS; lần build cuối sau thay đổi copy/contrast.
- Kiểm thử frontend `tests/*.test.mjs`: 41 passed, 0 failed, 0 skipped.
- Browser suite `tests/browser.mjs`: 4 passed, 0 failed, 0 skipped; kiểm tra consent, lịch sử, tạo Job, tiêu chí, CV, screening, cách ly phiên, hết hạn và điện thoại.
- `tests/interview-planning.mjs dist`: 4 passed; điều kiện Shortlist, mất ACK khi tạo/phê duyệt, phản hồi sai; fake HTTP local, không ghi DB.
- `tests/interview-booking-browser.mjs`: 2 passed; đặt lịch thành công và kết quả bất định không tự gửi lại.
- `tests/ui-visual-review.mjs`: 6 màn × 3 chiều rộng (1440/768/390) = 18 lượt chụp/đo; không tràn ngang, font tải được, không lỗi JS. Xác minh riêng hai bước consent, nộp hồ sơ, tạo bản nháp. 0 API requests, 0 external requests. Ảnh/receipt tại `output/ui-refresh/`.
- Taste lint stylesheet mới: 0 FAIL, 1 WARN về selector eyebrow đang định dạng label hiện hữu; giữ vì nhãn ngữ cảnh nhỏ được phép cho app screens.
- `inspect.mjs` đã thử nhưng gặp CDP timeout/hang, không được coi là PASS. Dùng chính các probe/rules của skill qua Playwright trên snapshot DOM/CSS local để hoàn tất kiểm tra 2 màn × 3 chiều rộng; `output/ui-refresh/taste-audit.json`: 0 FAIL, không còn cảnh báo contrast sau sửa.
- WARN còn lại: small-title do bộ đo layout trang đọc đối với app title 25–30px (đúng quy tắc app); ragged-row ở directory/JD và vùng hành động độc lập (không kéo cao khối ngắn để tạo khoảng trắng giả); off-centre ở màn recruiter (biên khung đối xứng trong ảnh, đo biên chữ cho giá trị lệch). Đã xem ảnh desktop/tablet/mobile. Không tuyên bố toàn website đạt chuẩn WCAG từ các phép đo này.
- `git diff --check`: không có lỗi whitespace.

Browser tests chạy trên production build trước thay đổi copy/contrast cuối cùng; lượt visual trên dev server và build cuối xác minh phần thay đổi cuối. Không đồng nhất kiểm chứng local với deploy.

## Đưa lên staging

Preview local: `http://127.0.0.1:5175/` (Vite đã mở). Mặc định Demo; không nhập mật khẩu thật ở Demo.

Workspace có nhiều thay đổi automation/schema và tài liệu từ trước. Không `git add .`, không reset/clean. Khi được yêu cầu deploy, kiểm tra riêng diff UI và đầy đủ dependency hiện hữu như `design.css`, font trong `assets/`; commit phạm vi đã review rồi mới push/deploy. Sau deploy cần kiểm tra một lượt candidate/recruiter trên staging; đợt này chưa làm bước đó.

## AGENT LEARNINGS APPLIED

- LEARN-001 — chỉ ghi build/test đã thực thi; không dùng source để tuyên bố đã deploy.
- LEARN-002 — tách browser fake/local và bằng chứng staging; không gán kết quả automation cũ cho code UI mới.

## NEW LEARNING CANDIDATES

Không thêm vào AGENT_LEARNINGS.md. Lỗi bố cục checkbox trong lần chỉnh đầu đã được phát hiện bằng ảnh trình duyệt và sửa trong đợt này; không đề xuất quy tắc mới khi quy trình nhìn ảnh/kiểm tra đã bao phủ.

## Cập nhật: bản Render không có chế độ Demo

Theo yêu cầu tiếp theo của người dùng, bản build mặc định `npm run build` khởi động thẳng Live. Không render nút chuyển chế độ, nhãn Demo hay ô chọn vai trò. DemoApi chỉ được khởi tạo trong dev hoặc mode `test-ui`; Vite loại adapter và dữ liệu mẫu khỏi bundle production. Không xóa dữ liệu test đã được lưu thật trên staging.

Build phục vụ kiểm thử riêng: `npm run build:test-ui` → `dist-test-ui/`; thư mục này được ignore bởi Git và Docker. `tests/browser.mjs` cố ý chạy trên thư mục này vì suite kiểm tra cách ly Demo/Live. Docker/Render vẫn chỉ build và copy `dist/`. Các harness acceptance cũ còn cần nút Chuyển Live phải dùng test-ui build theo output path mà harness yêu cầu; chưa tuyên bố đã chạy lại những harness có database/provider.

Recruiter có thanh đi nhanh tới nội dung JD, tiêu chí, CV và screening; các bước có giải thích trạng thái kế tiếp. Phần công khai giải thích rõ phải xác nhận tiêu chí, chuyển trạng thái Published và công khai snapshot. Không thay đổi các điều kiện nghiệp vụ hay tự làm thay recruiter.

Kiểm chứng cập nhật:

- Production build và test-ui build: PASS.
- `tests/production-ui.mjs`: 6 mục PASS trên chính `dist/`: không có fixture Demo trong bundle, khởi động Live, query `demo=true` không bật Demo, API 503 không dựng Job giả, đăng nhập không có chọn vai trò, recruiter mở form tạo Job và đi nhanh tới CV ở 1440/768/390. Fake HTTP local, 0 external requests, 0 page errors.
- Trong khi chuẩn bị harness production, đã sửa guard đường dẫn static server của test để chấp nhận root `/`. Một lượt trình duyệt timeout trước khi thấy alert; lần chạy cuối hoàn tất tất cả assert, không lỗi JS. Không coi các lượt timeout là PASS.
- Browser regression trên `dist-test-ui/`: 4 passed.
- Interview planning trên `dist/` production: 4 passed (helper không còn yêu cầu nút Chuyển Live khi build đã là Live).
- Unit/contract frontend: 41 passed.
- Chưa deploy; báo cáo và screenshot đợt UI đầu có Demo là từ môi trường local, không phải bản production.

## Chốt UI v1 theo yêu cầu người dùng

Người dùng đã yêu cầu chốt bản UI hiện tại. Phạm vi được giữ: giao diện candidate/recruiter theo Taste Skill, recruiter có chỉ dẫn và đi nhanh theo bước, production chỉ Live. Tính năng hỏi đáp AI ở phần Minh chứng chưa nằm trong bản này.

Build production được thực thi lại khi chốt: PASS; CSS `index-DfGYEqYP.css`, JS `index-BU94GFPw.js`, font DM Sans tự host. Kiểm tra whitespace: PASS. Giữ nguyên các bằng chứng kiểm thử cập nhật ở trên; không gọi lại provider hay database. Manifest SHA-256 của source/build nằm tại `output/ui-refresh/ui-v1-manifest.json` để đối chiếu nếu có thay đổi tiếp theo; manifest không thay thế commit Git.

Trạng thái bàn giao: UI v1 chốt ở workspace local, chưa commit/push/deploy. Không trộn các thay đổi schema/automation khác đang có trong workspace khi chuẩn bị release UI. Sau deploy mới kiểm tra lại trên URL staging và ghi nhận kết quả riêng.

Người dùng sau đó đã duyệt commit UI v1. Báo cáo này đi cùng commit UI, chỉ gồm frontend, font/license, kiểm thử và ignore cho test build. Chưa duyệt push trong bước commit; tra mã commit bằng Git log. Các thay đổi automation/schema ngoài phạm vi vẫn giữ trong working tree.
