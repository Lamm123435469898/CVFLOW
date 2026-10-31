# Chuẩn bị nghiệm thu AI thật — chưa gọi provider

Ngày kiểm tra tài liệu: 2026-10-28. Đây là kế hoạch thao tác tiếp theo, không phải bằng chứng Gemini đã chạy hoặc có quyền sử dụng một model cụ thể.

## Đã có trong source và test offline

- Generation dùng cấu hình `Gemini:ApiKey` và `Gemini:Model`; model phải là bare ID, không chứa đường dẫn/query. Không có model generation mặc định hoặc tự fallback. Chuỗi model trong mock tests không chứng minh cấu hình runtime hiện tại.
- Embedding giữ nguyên `gemini-embedding-2`, yêu cầu 768 chiều; adapter từ chối sai chiều, số không hữu hạn, dữ liệu không phải số và zero vector. Không đổi embedding model hoặc vector schema trong mốc này.
- API key chỉ nằm trong header x-goog-api-key, không trong URL. Cả hai named HttpClient tắt redirect/cookies và redact key/Authorization trong standard header logging. Không tuyên bố zero exposure: key/request/response vẫn tồn tại trong bộ nhớ và instrumentation ngoài phạm vi có thể quan sát chúng.
- ResponseHeadersRead + reader có byte cap: generation 1 MiB, embedding 128 KiB. Body read có token budget 30 giây, kết hợp cancellation của caller; private-check tổng có budget 60 giây. HTTP-header wait còn chịu timeout HttpClient hiện có. Đây không phải chứng minh mọi thư viện/disposal có hard process deadline.
- HTTP/IO/JSON errors không mang nguyên response body hoặc inner exception vào lỗi adapter. Worker dùng finite failure codes, không lưu/log nguyên exception; các logging sink/framework bên ngoài vẫn cần release review.
- Rate-limit hiện có giữ nguyên 30 marketplace requests/phút và 3 CV checks/phút theo identity/IP. Rejection trả JSON, no-store và Retry-After khi có metadata. Không tự retry POST; UI giải thích 429/502/503/504 và đóng phiên riêng khi 401 hoặc expiresAt hợp lệ đã hết hạn.

## Tài liệu provider được đối chiếu

REST generateContent có endpoint theo dạng models/{model}. Điều này chỉ xác nhận dạng request; không chứng minh tài khoản hiện tại có model/quota tương ứng. [Google generateContent reference](https://ai.google.dev/api/generate-content).

Tài liệu hiện tại liệt kê gemini-embedding-2 và output dimensionality tùy chọn, bao gồm 768. Giữ nguyên model đang dùng; không trộn vector từ model khác trong cùng phép so khớp. [Google embeddings guide](https://ai.google.dev/gemini-api/docs/embeddings).

Vòng đời model có thể thay đổi; cần xác nhận model generation được chọn còn phục vụ trước mỗi nghiệm thu provider. Không suy ra từ tên trong unit tests. [Google deprecations](https://ai.google.dev/gemini-api/docs/deprecations).

Chỉ truy cập trang tài liệu công khai. Không gọi generateContent/embedContent/models.list bằng credential thật, không đọc hoặc hiển thị Gemini key trong đợt này.

## Khối lượng gọi và giới hạn hiện tại

PrivateCvEvaluator chấp nhận tối đa 20 tiêu chí và 16 chunks. Trường hợp không hard-fail: 1 profile call + mỗi chunk một embedding + mỗi tiêu chí một embedding, tối đa **37 provider requests**. Test capacity dùng fake provider đã kiểm tra 1 profile + 36 embeddings; vượt shape bị từ chối trước provider. Hard-fail đã có test không gọi embedding.

Các calls hiện tuần tự. Nếu mỗi call giả định mất 2 giây thì 37 calls đã vượt budget 60 giây; đây là phép tính kịch bản, không phải benchmark Gemini. Byte cap không phải billing-token cap. Chưa có bằng chứng SLA thực, cost ledger, token-cost ceiling hoặc end-to-end quality/calibration; không bật toàn bộ worker để thử.

## Prerequisites cho đợt real-AI nhỏ tiếp theo

1. Xác nhận cấu hình key/model qua cơ chế private local được review; không gửi key qua chat, command arguments, source, screenshot hoặc report. Chưa xác nhận key hiện có/khả dụng trong đợt này. Không coi User Secrets/environment là bảo đảm zero exposure.
2. Xác nhận project/quota/billing budget phù hợp. Request-count cap không tự đảm bảo một mức tiền; operator phải chấp nhận giới hạn chi phí trước khi chạy.
3. Giữ Development workers/self-check/n8n OFF và không xử lý queue Development chưa được rà. Dùng fixture/test-owned database có target marker và synthetic input; không dùng cvflow_test hoặc dữ liệu thật.
4. Review log/transcription/debugger/environment của host giữ key; không dùng tài khoản hoặc credential vault thật cho synthetic harness.
5. Chuẩn bị một runner tách biệt có request cap, deadline, output sanitation và receipt. Runner này **chưa được triển khai/thực thi**; không gỡ fake registrations trong golden suite hiện tại để biến nó thành test có phí.

## Phạm vi đề xuất cho nghiệm thu đầu tiên

- Một JD tổng hợp ngắn, một CV tổng hợp không PII, không dùng hồ sơ người dùng.
- Một generation call phân tích JD; reviewer chọn/xác nhận đúng một criterion cho smoke.
- Một private check: một profile + một CV-chunk embedding + một criterion embedding. Mục tiêu tối đa bốn calls cho cả đợt, không auto retry. Dừng nếu chunk/criterion count khác dự kiến; không tự nâng cap.
- Không bật hosted workers hoặc nộp hồ sơ thật. Không email, Calendar, n8n hay OAuth.
- PASS chỉ khi HTTP/schema/finite-768-vector/evidence/privacy đúng trong phạm vi này. Không yêu cầu score=100 như fake oracle; reviewer đọc minh chứng và kiểm tra chất lượng. Mọi provider failure/quota/timeout/uncertain persistence phải được ghi riêng; không báo PASS từ build.
- Không công khai output raw/provider bodies/keys. Receipt chỉ gồm category, counters, thời điểm và kết quả đã sanitize. Sau đó cleanup chỉ dữ liệu/fixtures thuộc phiên được nhận diện chắc chắn; không reset Development.

## Việc chưa được giải quyết bởi kế hoạch này

- Authentication containment: database verification từng chấp nhận password sai; Development success không chứng minh mọi TCP/socket path đều an toàn. Không sửa HBA/role/credential trong giờ này.
- CV process isolation, lifecycle/retention/withdrawal, orphan reconciliation, account recovery/verification và login-abuse throttling còn là public gates. Login vẫn dùng generic response; rate-limit marketplace không thay thế login-specific protection.
- Same-field concurrent JD editing chưa có optimistic version token; sửa repository chỉ ngăn ghi đè các trường không thay đổi. JD-analysis completion đã kiểm tra description hiện tại dưới lock nhưng không phải full document-history/version model.

## Có cần các tích hợp người dùng nhắc tới không?

| Tích hợp | Hai luồng core hiện tại | Khi nào cần |
|---|---|---|
| n8n | Chưa cần | Khi tiếp tục tự động hóa phỏng vấn và hoàn tất dedupe/containment/unknown-outcome gates riêng |
| Google OAuth | Chưa cần cho Gemini API-key adapter hiện có | Khi chọn tích hợp Gmail/Calendar theo credential flow được review |
| Gmail / Calendar | Chưa cần | Khi user chủ động yêu cầu gửi thư/tạo lịch thật; cần approval/credential scope riêng |
| Deployment | Chưa cần để kiểm thử local | Khi public/pilot, sau authentication, secrets, account/data lifecycle, resource và deployment gates |

**Verdict: PROVIDER ADAPTER OFFLINE HARDENED; REAL-AI ACCEPTANCE AND PUBLIC RELEASE STILL PENDING.**
