# CVFlow — Sprint 1: MP-01 / MP-02 / MP-06 / MP-07

Ngày 2026-10-28. Phạm vi: source implementation và offline verification. Không tuyên bố MVP hoặc PostgreSQL acceptance hoàn tất.

## Kết quả

- MP-01: tạo `score_contract.md`, mô tả công thức hiện có, hard-filter, ranking và consent; UI nêu rõ /100 không phải % tiêu chí đạt hay xác suất được tuyển. Chưa có human calibration approval.
- MP-02: SessionRoot remount toàn bộ App khi đổi mode, login hoặc logout. Token chỉ memory; state/ref/demo adapter mới theo phiên. Response của App cũ không cập nhật App mới. Đổi Job xóa requirements/results/detail/run trước khi tải; chỉ gán Job khi cả ba request thành công. Tạo/clone Job và đổi Run ID xóa trạng thái review cũ.
- MP-06: stale snapshot giữ token và claimed_at. Sau khi khóa AI job, recheck Processing/token/claimed_at/cutoff trước khi retry/reset; job và dependent entity chuyển trạng thái cùng transaction. Claim vẫn filter đúng job_type/entity_type và dùng SKIP LOCKED; thêm Pending→Processing cho dependent Resume/ScreeningRun trong cùng transaction. Không giữ transaction qua HTTP AI.
- MP-07: worker chuẩn bị toàn bộ result/evaluation/evidence/rank trong memory. CompleteScreeningBatchAsync khóa AI job và xác nhận claim/type/entity cùng candidate set trước ghi. Các save và completion enlist cùng transaction; lỗi giữa chừng rollback toàn batch. API persistence cũ được giữ cho compatibility, worker không dùng đường save/rank cũ. Cancellation khi shutdown không đánh dấu job failed.

## File nguồn/test thay đổi trong sprint

1. `frontend/src/main.jsx`
2. `frontend/tests/browser.mjs`
3. `src/CVFlow.Application/Interfaces/IScreeningRunPersistence.cs` — thêm batch contract/record.
4. `src/CVFlow.Api/Workers/ScreeningProcessingWorker.cs`
5. `src/CVFlow.Infrastructure/Persistence/Repositories/AIProcessingJobRepository.cs`
6. `src/CVFlow.Infrastructure/Persistence/Repositories/ScreeningRunPersistence.cs`
7. `src/CVFlow.Infrastructure/Persistence/Repositories/CandidateScreeningResultPersistence.cs` — chỉ commit/rollback transaction do chính method sở hữu.
8. `tests/CVFlow.Api.Tests/Workers/ScreeningProcessingWorkerTests.cs`
9. `tests/CVFlow.Infrastructure.Tests/Persistence/ScreeningFinalizationIntegrationTests.cs`
10. `tests/CVFlow.Application.Tests/Marketplace/ScoreContractTests.cs` — mới.

Tài liệu: `score_contract.md`, report này, status update trong `completion_backlog_2026-10-28.md`. Frontend build tái sinh dist và browser test làm mới bốn screenshot tổng hợp trong frontend/artifacts; .NET build tái sinh bin/obj thông thường. Không sửa project/package/config/schema. Không có Git diff baseline khả dụng từ lệnh diff tại workspace này; không khẳng định mọi thay đổi sẵn có trong workspace thuộc sprint này.

## Bằng chứng fresh

| Kiểm chứng thực chạy | PASS | FAIL | Giới hạn |
|---|---:|---:|---|
| Application.Tests, filter Auth/Marketplace | 150 | 0 | Pure/mocks; gồm 7 score contract cases mới |
| Api.Tests, filter Auth/Marketplace/ScreeningProcessingWorkerTests | 58 | 0 | Gồm 11 worker cases; không start API/hosted worker |
| Infrastructure.Tests, filter Storage.LocalFileStorageTests | 6 | 0 | Filesystem disposable, không database |
| frontend npm test | 5 | 0 | Adapter contracts |
| frontend browser.mjs, Edge headless | 2 | 0 | Static dist server; API synthetic intercepted, không backend |

Tổng unique final selected tests: **214 .NET + 7 frontend = 221 PASS, 0 FAIL**. Không cộng các lần rerun. Không phải toàn bộ suite của project.

Build API/test projects qua dotnet test --no-restore thành công; frontend npm run build thành công. Dùng tooling/dependencies sẵn có; không restore/install. Final API rerun 58 pass sau sửa cancellation; thay đổi sau đó ở file test API chỉ tách dấu ngoặc xuống dòng. Application cuối cùng 150 pass sau thêm score cases.

Browser scenario 1 kiểm tra consent tách biệt, history/logout khác tài khoản, recruiter tạo Job, screening/evidence giả, mở Job khác thất bại xóa kết quả cũ và mobile không overflow. Scenario 2 kiểm tra 503 Live xóa 3 cards demo và phản hồi Live đến muộn không ghi đè phiên Demo mới. API traffic đều bị abort hoặc fulfill trong browser harness. Chưa kiểm chứng mọi tổ hợp chuyển Job thành công hoặc rapid concurrent UI actions với backend thật.

Worker tests giữ 9 tình huống trước, cập nhật assertion theo batch: mixed Pass/Unknown/Fail có score/evidence/rank đúng; thiếu resume ở candidate sau không commit candidate trước; multiple resumes; candidate/run missing; requirements missing; semantic count mismatch; ranking failure; candidate failure không finalize. Thêm no-job không đọc/ghi và canceled token không ghi FailJob. Không dùng mock PASS để khẳng định transaction PostgreSQL.

Ba PostgreSQL cases mới (success, stale-token zero business writes, lỗi FK ở candidate sau rollback candidate trước) **COMPILED / NOT EXECUTED**. Class hiện có gọi ResetAsync trong InitializeAsync, vì vậy tuyệt đối không chạy class này trên Development hoặc chưa có authorization cho database test disposable.

## Chưa nghiệm thu / rủi ro

- MP-06 còn thiếu deterministic PostgreSQL race tests: hai recovery actors + claimant bằng independent contexts/barriers; completion xen recovery; stale timestamp generation đổi. Chưa có evidence retry chỉ tăng một lần trong runtime cạnh tranh.
- MP-07 còn thiếu runtime kiểm chứng row locks, rollback, unique constraints, reclaim giữa AI và batch, restart/commit acknowledgement uncertainty. Test source ba cases mới không thay thế race acceptance.
- Ghi một batch tăng memory và transaction duration theo số candidate; chưa benchmark run lớn, chưa tự thêm limit hay đổi business contract.
- Legacy per-result persistence APIs vẫn tồn tại; caller mới phải dùng claim-fenced batch, không coi các API cũ là tự bảo vệ ownership. Worker hiện tại không gọi chúng độc lập.
- Commit acknowledgement bị mất vẫn là outcome uncertain; không kết luận dữ liệu chưa commit. Conditional failure không ghi đè job đã Completed, nhưng chưa có fault-injection runtime proof.
- Không bảo đảm MVP Live hoạt động: Development authentication/transport, marketplace physical schema và provider-quality acceptance vẫn pending.

## Bước tiếp theo theo thứ tự

1. Review source batch/recovery và golden cases; chuẩn bị deterministic race test source trước khi xin chạy DB.
2. MP-03: riêng authorization cho probe đúng Development target/role bằng credential hiện có; không reset/rotate, không tự sửa hạ tầng.
3. MP-04: riêng review/approval schema và grants; chưa apply script.
4. PostgreSQL acceptance chỉ trên database test isolated được operator xác nhận, với quyền ghi/reset rõ ràng; không chạy reset helper trên Development.
5. MP-08/09 hoàn thiện upload và xem CV gốc có authorization; tiếp theo dashboard/JD flow và hai golden paths live.

Không start backend/worker, WSL/PostgreSQL, gọi AI thật/n8n, đọc credential, chạy SQL/migration/reset hay deploy trong sprint này. Browser test có static loopback HTTP server và Edge process cho synthetic UI; không phải live provider execution.

## AGENT LEARNINGS APPLIED

- LEARN-001: tách source/build/mock/browser khỏi PostgreSQL runtime proof.
- LEARN-005: giữ routing job_type/entity_type tại claim và worker validation.
- LEARN-006: assert batch contents và không partial writes, không giữ assertion cũ chỉ để pass count.
- LEARN-009: runtime concurrency acceptance yêu cầu independent DbContexts; chưa được thay bằng mock.

Verdict: **SPRINT 1 SOURCE/OFFLINE VERIFIED — DATABASE ACCEPTANCE PENDING**.
