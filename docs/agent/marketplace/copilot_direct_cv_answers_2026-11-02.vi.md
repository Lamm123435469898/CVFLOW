# Copilot trả lời theo câu hỏi và CV — 02/11/2026

## Vấn đề và thay đổi

Prompt gửi cả CV cho Gemini nhưng chỉ cho phép trích dẫn Evidence Text của screening; validator cũng chỉ đối chiếu nguồn này. Một kỹ năng có trong CV nhưng không xuất hiện ở đoạn screening có thể dẫn tới fallback. Giao diện trước đây hiển thị cùng một câu cố định cho mọi fallback, che mất sự khác biệt giữa thiếu trích dẫn và trích dẫn không hợp lệ.

Đã cho phép nguồn `candidate-resume` để kiểm chứng trích dẫn nguyên văn (substring không phân biệt hoa thường, tối thiểu 5 ký tự) trong ResumeText của đúng context đã được phân quyền. Citation vẫn phải dùng JobRequirementId thuộc phiên bản tiêu chí lịch sử. Không tải CV khác hoặc tự tạo nguồn theo ID do AI cung cấp. Nguồn này mô tả điều CV khai, không chứng minh năng lực và không thay đổi điểm screening.

Prompt yêu cầu trả lời thẳng câu hỏi bằng tiếng Việt, phân biệt CV đề cập kỹ năng với mức độ thành thạo; không bắt buộc báo cáo điểm mạnh/điểm yếu cho câu hỏi hẹp và chỉ gợi ý câu hỏi phỏng vấn khi được hỏi. Đây là hướng dẫn model, không phải bằng chứng Gemini thực tế luôn làm đúng.

UI đánh dấu trích dẫn CV riêng và hiển thị hai giải thích fallback do backend kiểm soát qua allowlist. Văn bản provider bị bác vẫn không được hiển thị. Câu hỏi vẫn độc lập; không bổ sung bộ nhớ hội thoại.

## Kiểm chứng đã thực thi

- Build frontend production đạt; các project Application, Infrastructure, API và test liên quan đã compile khi chạy dotnet test.
- 93 kiểm thử backend liên quan Copilot đạt: Application 33, Infrastructure prompt 7, API 53; 0 lỗi/0 bỏ qua.
- 43 kiểm thử frontend đạt, 0 lỗi/0 bỏ qua.
- 11 nhóm kiểm tra trình duyệt với HTTP giả lập đạt: nguồn CV, fallback, chống XSS, candidate/run isolation, không retry và desktop/tablet/mobile. Không lỗi JavaScript hay request bên ngoài.
- Kiểm thử service dùng validator thật chứng minh câu hỏi C# giữ câu trả lời từ provider giả lập khi C# chỉ có trong CV và Evidence=null. Các test đối kháng từ chối trích dẫn khác CV, quá ngắn, nguồn giả và requirement lạ.
- git diff --check trên các file sửa đạt.

Không gọi Gemini/Gmail/Calendar thật, không kết nối hoặc thay dữ liệu staging, chưa commit/push/deploy thay đổi này. Cần deploy rồi kiểm tra thủ công một câu hỏi thực tế và trích dẫn để đánh giá chất lượng model. Không bảo đảm chất lượng câu trả lời chỉ bằng mock.

## AGENT LEARNINGS APPLIED

- LEARN-001: tách rõ build/test đã chạy với staging và Gemini thật chưa xác minh.
- LEARN-002: chạy kiểm thử đối kháng trích dẫn và kiểm tra UI không lộ văn bản provider bị bác.
- LEARN-006: thêm kiểm thử service với validator thật cho trường hợp C# trong CV, cùng kiểm thử trình duyệt cho nguồn mới và fallback.

## NEW LEARNING CANDIDATES

Không bổ sung; không sửa AGENT_LEARNINGS.md.
