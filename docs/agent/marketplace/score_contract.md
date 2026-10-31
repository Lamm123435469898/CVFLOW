# MP-01 — Hợp đồng điểm phù hợp hiện có

Ngày 2026-10-28. Mô tả source hiện tại, không thay công thức hay khẳng định chất lượng AI đã được người dùng nghiệm thu.

## Hai luồng và quyền riêng tư

- Recruiter quản lý Job được phép truy cập, review/xác nhận tiêu chí rồi chủ động công khai snapshot JD. AI hỗ trợ phân tích và screening; con người quyết định Shortlist/OnHold/Reject.
- Candidate xem JD công khai, tự kiểm tra CV riêng tư sau consent gửi nội dung cho AI. Xem JD hoặc tự check không tự nộp hồ sơ. Apply là bước consent chia sẻ CV riêng biệt; lịch sử self-check không tự chuyển sang recruiter.
- Upload recruiter đưa parsing vào queue; screening bắt đầu bằng thao tác recruiter. Không tự quyết định tuyển dụng hoặc tự Reject.

## Ý nghĩa và công thức

Nguồn: `src/CVFlow.Application/Screening/CandidateScoringEngine.cs`, `CandidateRankingEngine.cs`, `HardFilterEngine.cs`; `src/CVFlow.Application/Marketplace/PrivateCvEvaluator.cs`.

Mỗi tiêu chí lấy đoạn CV tương đồng nhất. Điểm evidence = round(clamp(cosine, 0, 1) × 100, 2), AwayFromZero. Overall là trung bình đều các điểm evidence, làm tròn 2 chữ số. Không có trọng số hoặc threshold tuyển dụng mới.

Nhãn UI: **Điểm phù hợp /100**. Đây là tương đồng nội dung, không phải % tiêu chí thực sự đạt, xác suất được tuyển, hay kết luận xác thực năng lực. Điểm cao vẫn cần người đọc minh chứng.

Hard-filter có Pass/Fail/Unknown. Fail: overall và rank null, không dựng điểm 0 thay thế. Unknown vẫn có thể chấm semantic và xếp hạng; phải giữ nhãn Unknown. Hard requirement thiếu rule không được tự xem là Pass. Soft requirement có thể trả NotApplicable trong feedback.

Ranking chỉ trong một run; Pass/Unknown có overall được xếp giảm dần, hòa điểm theo CandidateId, rank tuần tự. Không so rank giữa JD/run khác nhau.

## Golden cases tổng hợp

| Đầu vào | Kết quả theo source |
|---|---|
| Một evidence cosine 1, hard Pass | 100/100; không khẳng định đạt toàn bộ yêu cầu |
| Cosine 0 hoặc âm, hard Pass | 0/100; không suy ra ứng viên chắc chắn không có kỹ năng |
| Hai evidence 1 và 0.4 | 70/100, trung bình đều |
| Hard Unknown, evidence như trên | 70/100 và giữ Unknown |
| Hard Fail | Không chấm overall/rank; không gọi embedding trong private evaluator |
| Thiếu evidence so với số tiêu chí hoặc evidence trùng tiêu chí | Lỗi validation; không dựng kết quả thành công |
| CV không trích xuất được text/chunk | Từ chối kiểm tra; không trả điểm giả, chưa hỗ trợ OCR |

`ScoreContractTests` kiểm tra công thức bằng dữ liệu tổng hợp. Marketplace evaluator tests kiểm tra quote và hard-fail bằng fake provider. Đây không phải calibration với CV thật. Human review các golden cases và đánh giá chất lượng/provider thực vẫn PENDING. Nếu muốn “% tiêu chí đạt”, cần duyệt định nghĩa đạt, evidence và công thức riêng trước khi sửa.
