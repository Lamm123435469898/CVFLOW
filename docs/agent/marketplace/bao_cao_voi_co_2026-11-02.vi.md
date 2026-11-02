# CVFlow — chuẩn bị báo cáo và demo ngày 02/11/2026

## Mở đầu trong 45 giây

“CVFlow hỗ trợ tuyển dụng từ mô tả công việc đến đặt lịch phỏng vấn. Recruiter tạo JD, duyệt tiêu chí do AI đề xuất, xem điểm phù hợp và minh chứng từ CV, rồi tự quyết định shortlist. Ứng viên có thể tự kiểm tra hồ sơ riêng tư và chỉ chia sẻ CV khi đồng ý ứng tuyển. Khi recruiter phê duyệt phỏng vấn, hệ thống gửi thư mời, ứng viên chọn giờ, sau đó tự tạo lịch, gửi thư xác nhận và cập nhật kết quả về CVFlow. AI hỗ trợ phân tích; quyết định tuyển dụng vẫn thuộc recruiter.”

## Chuẩn bị trước khi vào lớp — khoảng 10 phút

- Mở https://cvflow-staging.onrender.com/ và đăng nhập trước bằng tài khoản recruiter đang dùng. Không đưa mật khẩu lên slide hoặc ảnh.
- Mở n8n tại https://cvflow-n8n-demo.onrender.com/ và receiver `/healthz/readiness` tại https://cvflow-automation-receiver-staging.onrender.com/healthz/readiness để kiểm tra sẵn sàng trước demo. Gói free đã có các lần gửi 502; một lần health 200 không bảo đảm luôn hoạt động.
- Kiểm tra Render deploy mới hoàn tất; sau deploy xác nhận `Workers__Enabled=true`, `N8n__IsEnabled=true` nếu demo automation được phép chạy. Không sửa secret hoặc import workflow mới sát giờ.
- Giữ workflow 15 Published. Save bản nháp chưa đủ để thay bản lịch tự động đang chạy.
- Dùng CV giả đã kiểm tra, một Job có tiêu chí xác nhận, một screening Completed và một ứng viên Shortlist. Chuẩn bị ca mới với giờ tương lai, tránh sửa ca đã gửi thư.
- Mở sẵn Gmail test và Calendar test riêng. Automation staging hiện giới hạn mailbox và lịch test đã cấu hình; chưa phải gửi tùy ý tới mọi người dùng.
- Nếu có đủ hai tài khoản, dùng cửa sổ trình duyệt khác nhau cho recruiter và candidate để tránh ghi đè phiên đăng nhập.
- Lưu bằng chứng dự phòng: trang kết quả screening, trích dẫn CV, workflow n8n, thư mời, trang chọn giờ, email xác nhận và sự kiện Calendar. Che token/link mời cá nhân, mật khẩu, connection string và secret.
- Nếu có thể, quay một video ngắn luồng đã chạy thành công. Khi demo lỗi mạng, trình bày đúng là bằng chứng lần chạy trước, không nói hệ thống đang xử lý thành công.

## Kịch bản demo 7–10 phút

1. **Giới thiệu bài toán (1 phút):** recruiter cần giảm đọc CV thủ công và thao tác gửi lời mời; người dùng vẫn kiểm soát quyết định và chia sẻ hồ sơ.
2. **JD và tiêu chí (1 phút):** mở Job đã chuẩn bị, cho xem tiêu chí AI đề xuất; giải thích recruiter chỉnh sửa, lưu và xác nhận trước screening. Không cần phân tích lại JD trong lúc chờ cô.
3. **CV và screening (2 phút):** mở đợt Completed, xem điểm /100 và trích dẫn. Nói rõ điểm là tương đồng nội dung, không phải phần trăm đáp ứng hoặc xác suất tuyển dụng. Hard filter Unknown là chưa đủ căn cứ theo rule, không mặc định là không đạt.
4. **Hỏi Copilot (1 phút):** sau khi xác nhận deploy bản mới, hỏi “CV có đề cập C# không? Dẫn nguyên văn đoạn liên quan.” Đọc trích dẫn cùng câu trả lời, không chỉ đọc lời AI. Bản sửa đã qua test local, chất lượng Gemini live cần kiểm tra trước khi demo.
5. **Automation (2–3 phút):** trên một ca test được phép, recruiter phê duyệt → chờ thư mời → chọn giờ qua link → chờ email xác nhận → xem Calendar và thông tin lịch tại CVFlow. Không cần bấm Execute trong n8n. Có thời gian chờ worker, không hứa gửi tức thì.
6. **Quyền riêng tư và tổng kết (1 phút):** nếu có phiên candidate, chỉ ra self-check riêng tư và bước đồng ý nộp CV. Nói rõ hệ thống đang ở staging, chưa khẳng định sẵn sàng public rộng rãi.

## Những điểm đã có bằng chứng

- Người vận hành đã chạy các ca staging với Gmail, Google Calendar thật và callback về CVFlow; log từng ghi nhận outbox Succeeded, các effect succeeded và calendar reference khớp.
- Đã kiểm tra luồng candidate và recruiter qua các lần thao tác của người vận hành. Không coi đó là kiểm thử đầy đủ mọi tình huống.
- Bản sửa Copilot lần này: 93 test backend, 43 frontend, 11 nhóm kiểm tra trình duyệt đạt. Các test dùng dữ liệu/provider giả lập, không chứng minh Gemini live luôn trả đúng.
- Hai mẫu email tiếng Việt đã được chuẩn bị; người vận hành đã chỉnh và publish n8n, sau đó báo nhận được thư mời và xác nhận. Cần xem trực tiếp thư mới để xác nhận nội dung trình bày hiện tại.

## Kiến trúc giải thích trong 30 giây

React UI → ASP.NET Core API → PostgreSQL và worker nền. Gemini hỗ trợ phân tích JD/CV, screening và hỏi đáp. Sự kiện phỏng vấn lưu ở outbox, dispatcher gửi tới receiver, receiver ghi inbox/effect vào kho automation riêng. n8n lấy effect để gọi Gmail/Calendar rồi gửi callback có chữ ký HMAC về API. Thư/lịch thành công cần được ghi nhận riêng; API nhận sự kiện không đồng nghĩa email đã đến hộp thư.

## Cô hỏi gì thì trả lời thế nào?

- **AI có quyết định tuyển người không?** Không. AI cung cấp phân tích và trích dẫn; recruiter xác nhận quyết định. Điểm không phải xác suất được tuyển.
- **Tại sao có Unknown?** Rule hoặc dữ liệu chưa đủ để xác định. Không tự chuyển thiếu dữ liệu thành Fail.
- **Copilot có câu trả lời soạn sẵn không?** Câu trả lời chính do Gemini sinh từ context được phân quyền. Các thông báo lỗi/kiểm chứng là câu hệ thống; bản sửa phân biệt rõ lý do và cho trích dẫn trực tiếp CV.
- **Sao chưa gửi mail ngay sau bấm?** Phê duyệt xếp hàng, worker và n8n xử lý nền. Phải xem trạng thái từng bước; free hosting có thể ngủ hoặc bị 502.
- **Chống gửi trùng thế nào?** Có ID sự kiện, ledger trạng thái, lease và kiểm tra chuyển trạng thái. Khi kết quả không chắc chắn thì dừng để đối soát, không tự gửi lại. Chưa khẳng định exactly-once với mọi lỗi mạng/provider.
- **Dữ liệu CV có riêng tư không?** Thiết kế phân quyền theo Job/candidate và sự đồng ý nộp hồ sơ. Không dùng CV thật trong demo. Chưa khẳng định đã kiểm toán bảo mật hay đạt chứng nhận tuân thủ.
- **Đã sẵn sàng thương mại chưa?** Đã có luồng staging chạy được. Còn cần tăng độ ổn định hạ tầng, kiểm thử tải/lỗi, chất lượng AI, lưu trữ bền vững, backup/restore và rà soát bảo mật trước public.

## Các giới hạn cần nói thẳng

- Render free đã phát sinh 502 và yêu cầu phục hồi có đối soát. Không che điều này bằng retry liên tục trước mặt cô.
- Event `816938b6-cbd5-4a3b-a1c7-c4aa9fd8c902` vẫn được giữ Uncertain theo phạm vi đã duyệt; không dùng ca này làm bằng chứng hoàn tất.
- Có một ProcessResume DLQ và 5 AnalyzeJobDescription Failed trong snapshot trước; đó là việc cần điều tra/giải quyết, không nói queue hoàn toàn sạch.
- `render.yaml` trong repo khai báo storage `/tmp/cvflow-storage`; cần kiểm tra cấu hình service thực tế và lưu trữ bền vững trước dùng thật. Không coi file upload đã có backup chỉ vì database còn.
- Chưa có bằng chứng hoàn tất mọi hạng mục production: parser isolation, quota nhiều instance, đánh giá chất lượng AI, quản lý secret, backup/restore và deployment/security review.

## Khi demo lỗi

Giữ nguyên trang, ghi mã lỗi và giờ. Với uncertain/502, không bấm phê duyệt lại, không recovery hoặc Execute workflow ngay tại lớp. Chuyển sang ảnh/video ca thành công trước đó, giải thích chỗ đang dừng và quy trình đối soát. Tuyệt đối không mở trang Environment/credential để trình chiếu secret.
