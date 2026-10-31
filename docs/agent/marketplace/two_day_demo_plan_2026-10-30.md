# Kế hoạch 2 ngày chuẩn bị báo cáo cho cô

Mốc lập kế hoạch:30/10/2026; người dùng cho biết còn2ngày, chưa xác nhận giờ báo cáo. Mục tiêu là MVP local trình diễn được và giải thích trung thực kiến trúc/kết quả/giới hạn, không chuyển thành cam kết public production.

## Ước tính có thể hoàn thiện

**Mục tiêu chính, độ tin cậy cao nếu môi trường local hiện tại tiếp tục hoạt động:** chuẩn bị kịch bản hai vai trò, bộ dữ liệu hư cấu, bằng chứng kiểm thử chọn lọc, checklist thao tác, nội dung trình bày và phương án dự phòng. Luồng tạo JD/phân tích/review/public/self-check đã có bằng chứng lịch sử; phải diễn tập lại trước ngày báo cáo.

**Mục tiêu có điều kiện:** đóng lỗi browser hiện tại; diễn tập toàn bộ candidate consent/apply → recruiter nhận CV/review bằng provider giả. Không cam kết chỉ một lần rerun đủ xác định lỗi.

**Mục tiêu mở rộng:** rà và kiểm thử offline hai workflow FAKE sẵn có, trình bày sơ đồ automation tương lai. JSON hợp lệ không chứng minh đã import n8n, có durable dedupe hoặc gửi thư/lịch thành công.

**Không cam kết trong2ngày:** public rộng, n8n end-to-end bền vững, OAuth/Gmail/Calendar thật, parser OS sandbox, production backup/restore, AI quality calibration đầy đủ. Không dùng mốc báo cáo để bỏ security gates.

## Gói thực thi theo ưu tiên

| Thứ tự | Dự kiến công việc chủ động | Đầu ra và tiêu chí |
|---|---|---|
| A — ổn định demo |60–120phút|Bổ sung diagnostic đúng browser context, điều tra Core28 có1FAIL; không force click, không tăng timeout để che lỗi, không reset DB. Ghi lại fail nếu chưa giải quyết được.|
| B — rehearsal và UX |90–150phút|Một lượt hai vai trò với data giả: JD→criteria→confirm→publish→privatecheck→consentapply→review. Kiểm tra private data không lộ. Chỉ sửa lỗi tái hiện, tránh redesign.|
| C — hồ sơ báo cáo |60–90phút|Tài liệu tiếng Việt: mục tiêu, actor, kiến trúc, flow, test evidence, giới hạn, roadmap; kịch bản demo8–12phút và câu hỏi thường gặp. Không bịa phần trăm hoàn thành.|
| D — automation FAKE |45–90phút nếu A–C đủ|Rà workflows/events/HMAC/callback; kiểm thử code-node offline nếu phù hợp. Tách accepted/delivered/unknown; ghi durable dedupe BLOCKED nếu chưa có runtime proof.|
| E — freeze |30–60phút|Regression phần bị đổi; chốt bundle và hướng dẫn khởi chạy sẵn có. Giữ fallback ảnh/video nếu thực sự ghi được; không gọi screenshot cũ là demo mới.|

Tổng công việc chủ động ước tính4–7giờ, chia trong2ngày, có thể vượt nếu phát hiện lỗi dữ liệu/môi trường. Không phải lời hứa agent chạy liên tục đủ giờ. Ưu tiên A–C; D cắt trước nếu thiếu thời gian/usage. Không rerun mọi suite nhiều lần nếu source không đổi.

## Usage và cách dùng tiết kiệm

27%tuần và46%khung5giờ là số người dùng cung cấp; agent không đọc được quota/reset thực tế và không quy đổi đáng tin thành số giờ hay số task. Quota có thể chặn trước khi hết lịch. Mỗi gói có file/evidence để tiếp tục; dành phần còn lại cho rehearsal và sửa lỗi sát buổi báo cáo, không cố tiêu usage. Không dùng subagent/dependency mới để mở rộng phạm vi.

## Điều kiện demo và phương án dự phòng

- Primary: provider giả được gắn nhãn, dữ liệu hư cấu, local only; không phụ thuộc quota/độ sẵn sàng Gemini khi trình bày.
- Optional live AI: chỉ nếu người dùng duyệt riêng số request và synthetic input; chuẩn bị trước, không tự gọi live trong task này. Điểm /100 là tương đồng, không phải %tiêu chí đạt hay xác suất tuyển.
- Nếu DB/host không sẵn: giữ failure, dùng screenshot/evidence đã có với ngày và nhãn lịch sử; demo frontend giả phải nói rõ giả. Không tự start WSL/repair relay/reset DB để chạy kịp.
- Không nâng demo thành public, không CV thật, không email thật, không automated hiring. AI hỗ trợ, recruiter quyết định.

## Tích hợp automation khi nào?

Ngay gói D có thể làm review/kiểm thử FAKE. File hiện có: `integrations/n8n/00-guarded-ingress.json`, `01-approved-invitation.fake.json`, `02-booking-confirmation.fake.json`. Contract: `docs/integration/n8n-workflow-contract.md`.

Không tạo lại workflows chỉ để có đầu ra. Trước bật thật cần durable acceptance/deduplication, xử lý unknown provider outcome, current approval/eligibility, HMAC raw bytes+timestamp, callback idempotency, secret custody và kill switch. Chỉ nhậnHTTP200 sau durable acceptance; không nói200là Gmail/Calendar đã xong. Import/runtime phải được xác minh riêng. OAuth/live provider/deploy cần boundary riêng; hiện chưa yêu cầu người dùng tạo chúng.

## Người dùng cần chuẩn bị

1. Khi thuận tiện, xác nhận giờ báo cáo và cô yêu cầu demo local hay URL public; chưa có trả lời thì mặc định demo local.
2. Giữ máy/checkout và evidence hiện tại; không chạy reset helpers, không gửi key/password vào chat.
3. Chưa cần thao tác OAuth. Khi tới rehearsal, agent sẽ đưa đúng lệnh từ launcher đã rà; không tự thay command hoặc bật workers.

## Tiến độ khởi động task này

Cập nhật automation: người dùng đã duyệt cài n8n và kho trạng thái riêng, đồng thời dọn C. Phạm vi mới và evidence ở `n8n_automation_execution_2026-10-30.md`. Có adapter HMAC/SQLite và workflow native synthetic mới, nhưng không suy ra n8n runtime đã chạy từ các test adapter. Tiếp tục giữ phương án demo MVP/showcase dự phòng nếu cài đặt còn BLOCKED.

- Đã thêm diagnostic categorical cho failure browser, theo đúng context hiện hành; không dump DOM/field/token. Node syntax check exit0.
- Core chạy lại trên owned synthetic DB: **28 PASS,0 FAIL,0 SKIP**, `scratch/core-db-acceptance-evidence/core-db-20261030T031547327.trx`, duration54giây. Không thay source production, không force-click/reset. Timeout trước chưa tìm ra nguyên nhân; lần xanh mới không chứng minh hết flakiness.
- Đã chuẩn bị `teacher_demo_script_vi.md`; đây là kịch bản, chưa claim rehearsal/operator demo đã hoàn thành.
- Đã rà workflow invitation và contract hiện có; chưa import/execute n8n, chưa kiểm chứng durable dedupe. Không có provider/mail thật trong task này.

## Learnings áp dụng cho lần thực thi

LEARN-001/002: source/JSON không thay runtime evidence. LEARN-006: counts không thay assertions. LEARN-008: quan sát DB bằng context độc lập. LEARN-007 được áp dụng theo boundary hiện tại bằng rows/claims thuộc fixture, **không reset database** vì user không cho phép. Không sửa AGENT_LEARNINGS tự động.

Candidate learning thực tế: failure screenshot trong browser nhiều context trước đây trỏ trang recruiter đầu tiên, có thể không phải trang đang lỗi; sửa diagnostic để theo trang hiện hành, chưa claim đó là nguyên nhân timeout.
