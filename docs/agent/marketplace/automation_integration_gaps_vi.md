# Những phần cần nối để automation chạy từ CVFlow thật

Đây là bản đối chiếu source ngày 30/10/2026, không phải xác nhận các bước đã chạy end-to-end.

| Phần | Source hiện có | Phần còn thiếu |
|---|---|---|
| Tạo/phê duyệt phỏng vấn | `InterviewsController`: POST `/api/interviews`, POST `/api/interviews/{interviewId}/approve`; service kiểm Job/interview access, tạo từ ứng viên Shortlist | Đã thêm LiveApi methods và InterviewPanel trong task này, kiểm thử bằng HTTP giả lập. Chưa chứng minh React → DB → outbox → n8n trên target thật |
| Chọn lịch | Candidate booking page có browser acceptance tổng hợp: token từ URL fragment được xóa khỏi address bar rồi gửi trong POST body tới `/api/interviews/public/slots`; chọn giờ qua POST `/api/interviews/public/select-slot` với Token/SlotId/ExpectedVersion | Browser acceptance dùng mock HTTP; chưa chạy API→PostgreSQL integration; link mời production chưa được operator nghiệm thu trong trình duyệt. Kết quả select bị mất acknowledgement bị khóa, không tự gửi lại; status/reconciliation endpoint chưa có |
| Outbound | Dispatcher tạo InterviewApproved/InterviewConfirmed; N8nAdapter ký timestamp + raw bytes | Runtime n8n và durable production acceptance chưa được xác minh; workflow03 chỉ nhận fixture IDs và fake effect records |
| Email người nhận | Payload approval có InterviewId/Action/CandidateId/JobId/InvitationUrl | Payload này không chứa email người nhận. FAKE workflow đang dùng candidate@example.invalid. Chưa thể chỉ bật OAuth là gửi đúng người |
| Calendar | Payload confirmation có InterviewId/SlotId/Action | Không có thời gian bắt đầu/kết thúc trong payload này; cần nguồn dữ liệu đã được phép cho slot và người tham dự |
| Metadata callback | Chỉ InterviewCalendarCreated; HMAC và callback idempotency theo contract | Chưa gửi callback thật trong task; fake meeting URL không được post vào API thông thường |

Các nhận xét về thiếu email/slot metadata chỉ nói về outbound payload đã kiểm source; không khẳng định toàn hệ thống không có bất kỳ query API nào. Việc n8n dùng API hiện hữu còn cần authentication, resource authorization và contract cụ thể.

## Trình tự tiếp tục nhỏ nhất

1. Xác minh n8n version/import/publish và luồng synthetic HTTP/SQLite. Giữ dispatcher chính tắt.
2. Chốt nguồn dữ liệu gửi mail/lịch. Hai phương án cần review: bổ sung payload tại dispatch từ dữ liệu được phép (không ghi bearer token vào outbox), hoặc lookup qua API riêng có authorization. Không thêm endpoint hay gửi PII rộng chỉ để chạy demo nhanh.
3. Nghiệm thu phần React tạo/phê duyệt mới với API và database synthetic; thêm màn hình booking xử lý token riêng tư. Xác định cơ chế theo dõi/reconcile khi create/approve mất acknowledgement. UI hiện chặn gửi lại trong view khi kết quả chưa rõ, không có durable reconciliation sau reload. Không tự invent list/status endpoint nếu backend chưa có.
4. Thiết kế per-effect state, unknown provider outcome và quy tắc current eligibility/revocation trước gửi thật. Unique event ID không giải quyết cửa sổ Gmail đã gửi nhưng chưa ghi acknowledgement.
5. Sau synthetic integration, operator cấu hình OAuth và hộp thư/lịch kiểm soát; thử giới hạn request được duyệt. Không cần gửi password/key vào chat.

Đây là backlog cho tính năng thật. Không quy các mục này thành C/D/E1–E3 của TASK023F.3. Mốc báo cáo có thể trình bày local pipeline có nhãn rõ; không tuyên bố core UI đã tự gửi thư hay đã có Google integration khi chưa có evidence.
