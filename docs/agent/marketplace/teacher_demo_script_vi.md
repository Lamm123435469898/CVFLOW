# Kịch bản báo cáo CVFlow — 8–12 phút

Tài liệu chuẩn bị, chưa phải biên bản rehearsal hoàn tất. Dùng dữ liệu hư cấu; khi demo nói rõ provider FAKE hay LIVE. Không đưa mật khẩu/key lên slide hoặc terminal trình chiếu.

## 1. Bài toán — 1 phút

“CVFlow hỗ trợ hai nhóm: nhà tuyển dụng quản lý JD và review hồ sơ; ứng viên xem JD công khai và tự đối chiếu CV riêng tư. AI hỗ trợ phân tích, nhà tuyển dụng giữ quyền quyết định. Kết quả tự kiểm tra chỉ được chia sẻ khi ứng viên đồng ý nộp hồ sơ.”

## 2. Nhà tuyển dụng — 3 phút

1. Đăng nhập bằng tài khoản tổng hợp của phiên demo đã chuẩn bị.
2. Tạo JD ngắn, nội dung hư cấu: kinh nghiệm phát triển API C# ASP.NET.
3. Phân tích JD; kiểm tra tiêu chí AI trích xuất. Cho thấy recruiter có thể sửa thay vì tin AI tuyệt đối.
4. Lưu phiên bản, xác nhận bản đã lưu, đưa Job tới trạng thái phù hợp và công khai snapshot.
5. Giải thích bản public là snapshot đã duyệt; sửa riêng tư chưa republish không được lộ sang candidate.

Nếu xử lý còn Pending: xem trạng thái, không spam nút phân tích hay tự restart workers.

## 3. Ứng viên — 3 phút

1. Dùng phiên trình duyệt riêng hoặc đăng xuất rồi đăng nhập candidate; không tái sử dụng nhầm phiên recruiter.
2. Tìm JD vừa công khai, mở mô tả và tiêu chí.
3. Tải CV tổng hợp phù hợp với launcher/fixture; nếu launcher yêu cầu file chính xác, dùng đúng file tải từ nó.
4. Chỉ kiểm tra sau khi đồng ý phạm vi xử lý. Cho thấy điểm và minh chứng.
5. Nói rõ: “Điểm /100 phản ánh tương đồng nội dung theo cách chấm hiện tại, không phải phần trăm tiêu chí đạt hoặc xác suất được tuyển; chất lượng còn cần calibration.”
6. Cho thấy kết quả hiện riêng tư. Sau khi tích đồng ý chia sẻ, chủ động nộp hồ sơ.

## 4. Review và ranh giới riêng tư — 2 phút

1. Quay lại recruiter, tải danh sách ứng tuyển/CV theo giao diện hiện có.
2. Chỉ hồ sơ đã nộp được chia sẻ; không nói recruiter thấy toàn bộ lịch sử self-check.
3. Review kết quả có minh chứng; không tuyên bố AI tự ra quyết định tuyển.
4. Chỉ trình diễn phần nào đã rehearsal thành công. Nếu scheduling chưa nối UI/runtime thì dùng sơ đồ và nói rõ trạng thái, không giả một flow đã tích hợp.

## 5. Kỹ thuật và hướng phát triển — 1–2 phút

Phần bổ sung có thể trình diễn riêng: mở `D:\CVFlow\scratch\automation-showcase\index.html`, bấm lời mời FAKE rồi xác nhận FAKE. Giải thích dữ liệu do Code node của workflow tạo offline, chưa nối từ phiên recruiter; không gửi email/tạo lịch hay post callback. Hướng dẫn/bằng chứng: `automation_showcase_2026-10-30.md`.

Cập nhật: source React đã có form tạo/phê duyệt phỏng vấn, được kiểm thử bằng HTTP giả lập trong bundle riêng. Chưa tự đưa bundle vào host chính, chưa có chứng minh PostgreSQL/outbox/n8n cho UI này. Có thể dùng ảnh `scratch/interview-planning-frontend-2026-10-30/interview-eligibility.png` với nhãn mock HTTP. Không nói n8n đang chạy: bản cài còn BLOCKED, chi tiết ở `n8n_automation_execution_2026-10-30.md`.

- React giao tiếp API .NET; PostgreSQL lưu trạng thái. Các thao tác tài nguyên phải kiểm cả danh tính và quyền trên đối tượng.
- Luồng xử lý có trạng thái, retry và ownership. File với DB có compensation, không phải một transaction ACID chung.
- Automation dự kiến: recruiter duyệt → outbox → n8n → thư mời/đặt lịch → callback. Hai workflow FAKE có sẵn; chưa gọi đó là Gmail/Calendar end-to-end bền vững.
- Trước public còn phải đóng parser isolation, rollout tài khoản, quota recovery, AI calibration, secrets, backup/restore và deployment review.

## Câu hỏi cô có thể hỏi

**AI chấm76điểm nghĩa là đạt76%yêu cầu?** Không. Cần phân biệt semantic score, hard filter và độ đáp ứng từng tiêu chí; chưa có ground-truth calibration đủ để suy ra xác suất tuyển.

**Người tuyển dụng khác có xem CV không?** Thiết kế truy cập theo tài nguyên và luồng chia sẻ; dùng bằng chứng kiểm thử quyền hiện có, không tuyên bố bao phủ mọi lỗ hổng.

**Nếu AI trả lỗi hoặc mất mạng?** Báo lỗi/trạng thái chưa chắc chắn; không tự coi thao tác thất bại hoàn toàn rồi gửi lại mù. Có recovery tests nhưng chưa chứng minh mọi dạng server crash/network partition.

**Đã dùng thật được chưa?** MVP local có bằng chứng synthetic. Chưa đủ để public nhận CV thật; demo readiness khác production readiness.

## Checklist trước buổi báo cáo

- [ ] Chốt giờ và yêu cầu demo local/URL.
- [ ] Rehearsal đủ hai vai trò trên cùng bundle/launcher được chọn.
- [ ] Xác định provider FAKE/LIVE và ghi nhãn; ưu tiên FAKE để tránh phụ thuộc quota.
- [ ] Không mở secret/config logs trong màn hình trình chiếu.
- [ ] Chuẩn bị screenshots thực tế với nguồn/ngày và ghi rõ nếu là lịch sử.
- [ ] Chỉ dùng thao tác khởi chạy đã rà; không reset DB hay tự bật n8n/dispatcher.
- [ ] Có bản báo cáo và hạn chế kỹ thuật để trả lời trung thực nếu demo gặp sự cố.
