# Tiếp tục hardening: hủy request và kết quả quota đến muộn

Ngày30/10/2026 (local), receipt dùng UTC29/10. Scope: source, synthetic tests, regression trên DB verification đã được duyệt. Không sửa lại HBA, credentials, schema, networking hay khởi động host5090; không mail/AI thật, cài dependency hoặc deploy.

## Lỗi đã tái hiện và sửa

### 1. Account action có thể tiếp tục sau cancellation

`src/CVFlow.Application/Auth/AccountActions.cs` truyền token xuống store/mail nhưng không kiểm tra token tại ranh giới service. Khi adapter bỏ qua cancellation, request đã hủy vẫn có thể lưu token, bắt đầu mail hoặc hash/mutation.

Đã thêm `ThrowIfCancellationRequested` trước công việc, sau issuance, trước mail và sau synchronous hashing trước store. Digest đã commit được giữ nguyên và tính quota; không xóa bù hoặc tự resend. Hash đồng bộ không thể bị ngắt giữa chừng; chỉ chặn bước kế tiếp. Cancellation trước send vẫn có race nhỏ với adapter: adapter phải tôn trọng token, không thể thu hồi một mail đã gửi hoặc chứng minh không commit sau timeout.

Test `tests/CVFlow.Application.Tests/Auth/AccountActionsTests.cs` thêm5ca: đã hủy trước request, hủy sau issuance cho hai purpose, trước redemption, trong hashing. Store/mail/hasher giả lập cố ý không tự tôn trọng token để kiểm tra service gate. Explicit retry sau redemption bị hủy vẫn dùng được token; không retry tự động.

**Trước sửa:**261PASS/4FAIL/0SKIP, `scratch/account-release-acceptance/evidence/application-20261029T193505749.trx`. Bốn lỗi là các regression mới, không coi lượt này PASS.

**Sau sửa, lượt cuối:**266PASS/0FAIL/0SKIP, `scratch/account-release-acceptance/evidence/application-20261029T193546907.trx`. Lượt265PASS trung gian không cộng thêm.

### 2. Reservation thành công sau deadline vẫn có thể gửi provider

`src/CVFlow.Infrastructure/AI/ProviderBudgetHandler.cs` có deadline5s truyền store nhưng trước đây chỉ kiểm tra caller cancellation trước send. Nếu store trả true sau acquisition deadline, hoặc scope disposal hoàn tất muộn, handler có thể coi đó là quyền gửi.

Regression dùng fake store chờ token deadline rồi trả true đã tái hiện **FAIL: không có exception mong đợi**. Không có HTTP mạng thật: sink chỉ đếm lượt gọi. Đã thêm kiểm tra acquisition token sau store và sau scope disposal. Late/uncertain reservation vẫn giữ charge; response là budget unconfirmed, không refund/retry. Caller cancellation vẫn được phân biệt và propagate.

Lượt red:126PASS/1FAIL/0SKIP, `scratch/account-release-acceptance/evidence/infrastructure-20261029T193749785.trx`; chỉ ca store-late-success mới thất bại. Ca disposal-late-success được thêm sau khi xác định và sửa cùng ranh giới deadline, không giả định nó từng được chạy trên bản cũ.

Tests `tests/CVFlow.Infrastructure.Tests/AI/ProviderBudgetHandlerTests.cs` thêm hai ca store-late-success và disposal-late-success. Đây là synthetic evidence cho handler; chưa chứng minh Npgsql thực tế sẽ trả đúng loại race đó.

Deadline vẫn cooperative: store/disposal treo không trả về không bị cắt bằng process kill, không bỏ task đang chạy để bắt đầu cleanup chồng. Không tuyên bố hard5s upper bound hoặc worker backpressure đã xong.

## Kiểm tra hồi quy và giới hạn

- API offline subset cuối sau cả hai production changes:292PASS/0FAIL/0SKIP, `scratch/account-release-acceptance/evidence/api-20261029T194033858.trx`. Fake adapters; không phải292database tests. Lượt trước `api-20261029T193558775.trx` cũng292PASS nhưng không cộng rerun.
- AccountRuntime PostgreSQL/HTTP/JWT/React:17PASS/0FAIL/0SKIP, `scratch/core-db-acceptance-evidence/core-db-20261029T193645161.trx`. Rerun sau account-service change, trước budget-handler change; không nói đã nghiệm thu budget SQL race mới.
- Infrastructure selected suite cuối:128PASS/0FAIL/0SKIP, `scratch/account-release-acceptance/evidence/infrastructure-20261029T193924900.trx`, gồm cả store và disposal late-success. Parser/auth/storage/AI trong filter đã chạy; không gọi toàn bộ Infrastructure database suite.

Kết luận: hai lỗi ranh giới cancellation/deadline đã có regression và bản sửa đã build/chạy các suites nêu trên. Lượt cuối từng suite đều0FAIL/0SKIP; các failure tái hiện trước sửa được giữ nguyên evidence. Không gọi đây là full-project/security/public acceptance. Không có test còn chạy nền khi chốt report.

Files thay đổi: hai production files, hai test files nêu trên; cập nhật `api_contract.md`, pointer backlog và report này. Không đổi options/default flags, route/DTO, TTL/quota policy, SQL hay mail provider. Source review quota không thay thế kiểm thử concurrency PostgreSQL lịch sử; không reset counter.

## Còn mở

AccountActions/ProviderBudget vẫn defaultOFF; mail production unavailable. Parser isolation, worker backpressure, distributed per-actor admission, AI quality/calibration, secret custody, backup/restore và deployment review vẫn là public gates. Các lựa chọn host/provider chưa được xác định; không tự chọn hạ tầng hoặc gửi dữ liệu thật. [SCRAM evidence](scram_execution_2026-10-30.md) giữ nguyên; credential đúng của historical test role vẫn UNVERIFIED.

AGENT LEARNINGS APPLIED: LEARN-001/002 — lưu cả red/green và không claim runtime từ source; LEARN-011 — giữ independent contexts/shared datasource trong owned regression; không đổi scope sang reset/provisioning. NEW LEARNING CANDIDATE: cancellation truyền xuống dependency không đủ để từ chối late success; cần kiểm tra lại tại ranh giới side effect. Không sửa AGENT_LEARNINGS.md.
