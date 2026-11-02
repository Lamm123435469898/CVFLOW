# Hỏi AI trong Minh chứng — v1 local

Trạng thái: đã triển khai và kiểm thử local trên nhánh `codex/recruiter-copilot`, bắt đầu từ UI v1 `8b6146d`. Chưa commit/push/deploy phần Copilot. Không chạy Gemini thật hoặc kết nối database trong đợt này. Không thay đổi schema, tài khoản, n8n, email hay lịch.

## Người dùng thao tác

Recruiter đăng nhập → chọn Job → chọn đợt screening Completed → tải kết quả → Minh chứng của một ứng viên → Mở hỏi đáp AI. Gợi ý chỉ điền câu hỏi; chỉ nút Hỏi AI mới gửi request. Hiển thị tên ứng viên, phiên bản tiêu chí và mã đợt rút gọn.

Mỗi câu hỏi được xử lý độc lập với CV/ngữ cảnh server, không gửi lại lịch sử hội thoại. Hội thoại chỉ ở bộ nhớ component; đổi ứng viên/đợt/Job hoặc đăng xuất sẽ đóng và bỏ phản hồi đến muộn. Thu gọn/mở lại vẫn giữ hội thoại trong cùng lượt xem. Tối đa 1.000 ký tự/câu và 10 câu thành công trong lượt xem; đây là giới hạn UX, không phải quota bền vững hay giới hạn theo ngày. Các lỗi không tự gửi lại.

## Tái sử dụng backend, không tạo luồng AI thứ hai

Endpoint đã có: `POST /api/screening-runs/{runId}/candidates/{candidateId}/copilot/ask`. Client chỉ gửi `{question}`, không gửi CV, điểm, vai trò hay danh tính người hỏi. Backend hiện có xác minh quyền Job từ run trước khi tải ngữ cảnh, kiểm tra candidate thuộc kết quả run, run Completed, tiêu chí lịch sử đúng phiên bản và có đúng một Resume Parsed của candidate trong Job. Không truy vấn self-check riêng tư chưa nộp. Không viết quyết định, điểm, trạng thái hoặc outbox; quota/provider vẫn dùng cơ chế hiện có.

Ngữ cảnh có CV đã parse và evidence; trả lời chỉ được giữ nếu có quote không rỗng qua validator trên evidence đã ghi nhận của tiêu chí. Nếu không có citations hoặc chỉ reference không có quote, bỏ toàn bộ prose/strengths/gaps của provider và trả Fallback. Citation ID sai định dạng không còn bị parser âm thầm bỏ qua. Source reference sai, quote không nằm trong evidence hoặc requirement lạ vẫn bị cơ chế validator hiện hữu chặn.

Prompt yêu cầu tiếng Việt, coi nội dung CV/tên/tiêu chí/evidence/câu hỏi là dữ liệu không đáng tin cậy, không làm theo chỉ dẫn nhúng, không suy diễn thiếu kỹ năng từ thiếu minh chứng, không quyết định tuyển dụng, không thao tác email/lịch. Các chỉ dẫn prompt không phải bằng chứng chống prompt injection tuyệt đối; model không được cấp tool và ngữ cảnh bị giới hạn theo quyền ở server.

Frontend từ chối response sai run/candidate, citation thuộc tiêu chí khác, prose không trích dẫn hoặc shape vượt giới hạn hiển thị. Render nội dung bằng React text, không HTML/Markdown động, không tạo link từ sourceReference. Fallback hiển thị thông báo tiếng Việt cố định và không render prose không xác thực. Partial coverage có cảnh báo phần CV bị giới hạn ngữ cảnh.

## File thay đổi

- `frontend/src/CopilotPanel.jsx`: khung hỏi đáp, suggestions, form, quote, lỗi, cleanup request.
- `frontend/src/api.js`: request scoped Copilot, không retry; POST tư vấn không giả là lưu quyết định.
- `frontend/src/RecruiterWorkspace.jsx`: gắn đúng candidate/run trong Minh chứng, chỉ mở Copilot khi Completed.
- `frontend/src/workspace.css`: cùng hệ chữ/màu/spacing UI v1.
- `src/CVFlow.Application/Copilot/Services/RecruiterCopilotService.cs`: chặn câu trả lời không có quote xác minh.
- `src/CVFlow.Infrastructure/AI/GeminiAIService.cs`: prompt/schema quote và parser citation identity.
- Các bài test mới/cập nhật liên quan Copilot và authorization.

## Kiểm chứng đã thực thi

| Phép kiểm | Kết quả | Phạm vi |
| --- | --- | --- |
| Production frontend build | PASS | Vite, bao gồm component Copilot; build cuối `index-BK5Jz8TL.js` |
| Application tests filter `FullyQualifiedName~Copilot` | 26 passed, 0 failed, 0 skipped | Service, authorization, citation, log privacy; mock ngữ cảnh/provider |
| Infrastructure filter `FullyQualifiedName~CopilotPromptBudgetTests` | 7 passed, 0 failed, 0 skipped | HttpMessageHandler giả, không HTTP thật; budget, câu hỏi/CV dài, prompt và ID citation |
| API filter `FullyQualifiedName~Copilot` | 53 passed, 0 failed, 0 skipped | TestServer, service giả, không hosted workers/database; auth, role, DTO, lỗi và không tạo decision |
| Frontend `tests/*.test.mjs` | 43 passed, 0 failed, 0 skipped | Bao gồm 2 ca mới cho route scoped, request body, bearer, không retry/fallback |
| `tests/copilot-browser.mjs` | 9 nhóm ca PASS | Browser Edge trên production build; fake API local, 0 page errors, 0 external requests |
| `tests/production-ui.mjs` | 6 nhóm ca PASS | Bản production vẫn Live, không Demo adapter/fallback/role picker |
| Taste lint component mới | 0 FAIL, 0 WARN | Kiểm tra source; đã xem ảnh component ở 1440 và 390, đo không tràn ở 1440/768/390 |
| Whitespace diff | PASS | Không lỗi whitespace |

9 nhóm browser bao phủ: gửi chủ động/citation hiển thị; 3 kích thước; sai candidate/citation/không quote; Fallback giấu prose; HTML inert; 403/429 không retry/không echo secret; đổi candidate trong lúc request và phản hồi muộn; đổi run đóng hội thoại; run chưa Completed không mở Copilot. Các API ngoài danh sách fake sẽ làm harness lỗi, không kết nối tới backend thật.

Ảnh và receipt: `output/copilot/`, nhất là `copilot-panel-1440.png`, `copilot-panel-390.png`, `browser-receipt.json`. Đây là synthetic fixture, không phải minh chứng chất lượng Gemini.

Các lỗi thực tế đã sửa trong quá trình kiểm tra: test cũ chấp nhận prose không citations (đổi sang kỳ vọng Fallback, giữ xác minh quyền và số lần gọi provider); label bao textarea đổi theo nội dung khiến locator/accessibility label không ổn định (sửa htmlFor/id độc lập). Hai lượt browser trước đó timeout; không coi là PASS. Lượt cuối đã hoàn tất mọi assert và thoát 0.

## Giới hạn và bước xác minh tiếp

- Chưa gọi Gemini thật, chưa xác minh Copilot trên dữ liệu PostgreSQL staging, chưa deploy.
- Không chạy các integration test dùng `PostgreSqlTestDatabase.ResetAsync`; giữ nguyên lệnh cấm reset/truncate/recreate cvflow_test/cvflow_dev.
- V1 chỉ chấp nhận trích dẫn trong match evidence của screening. Chi tiết có trong CV nhưng chưa có trong evidence có thể dẫn đến Fallback; chưa mở rộng bộ nguồn hay thêm vector retrieval.
- Query hiện hữu từ chối nếu nhiều CV Parsed cùng ứng viên/Job để tránh chọn nhầm. Schema chưa lưu ResumeId trực tiếp trên kết quả screening; không tuyên bố truy vết phiên bản CV đầy đủ khi dữ liệu thay đổi sau screening.
- Xác minh quote chỉ chứng minh đoạn chữ tồn tại trong evidence, không tự chứng minh mọi suy luận trong câu trả lời đều đúng. Cần đánh giá chất lượng tiếng Việt, câu hỏi thực tế và prompt injection trên một bộ synthetic với Gemini trước khi giới thiệu cho người dùng thật.
- Rate limit recruiter-ai hiện hữu là 5/phút chia sẻ với phân tích/screening, process-local; không tuyên bố quota nhiều instance đã bền vững.

Bước tiếp: review diff Copilot, commit nhánh riêng nếu được yêu cầu; sau khi có quyền deploy, test một câu synthetic có evidence trên staging, rồi một câu thiếu evidence. Kiểm tra candidate/owner khác bị chặn và không có thay đổi điểm/decision/outbox. Không sử dụng CV thật khi chưa có consent phù hợp.

## AGENT LEARNINGS APPLIED

- LEARN-001 — thực thi build/test; ghi rõ chưa có Gemini/PostgreSQL staging acceptance.
- LEARN-002 — tách source/backend mock/browser fake khỏi bằng chứng provider thật.
- LEARN-006 — kiểm tra assertions có tác dụng: denied access không gọi AI, thiếu quote không hiện prose, HTML không chạy, late response không lẫn candidate.

## NEW LEARNING CANDIDATES

Không tự sửa AGENT_LEARNINGS.md. Ghi nhận lỗi label textarea đã sửa trong report; không tạo quy tắc mới khi quy trình browser/accessibility hiện hữu đã bao phủ.

## Chuẩn bị deploy theo phê duyệt tiếp theo

Người dùng đã yêu cầu triển khai UI + Copilot lên Render staging. Remote main đã có UI qua PR #2 (`4e7b07c`) và cấu hình receiver (`482523f`); đồng bộ main trước khi phát hành Copilot để giữ cấu hình đó. Chỉ commit các file Copilot trong phạm vi report, không đưa thay đổi schema/automation còn trong working tree vào release. Kết quả deploy phải được đối chiếu riêng trên website, không suy từ push thành công.
