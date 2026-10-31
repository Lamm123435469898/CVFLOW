# Kết quả task dài: recovery và rollout — 30/10/2026

Trạng thái: đã sửa source và có kiểm thử mới; **chưa đủ điều kiện public**. Đây là execution của `next_long_task_2026-10-30.md`, không phải xác nhận các phase B5/C/D/E cũ. Không tuyên bố đã làm đủ 6–8 giờ.

## Những gì đã sửa

- AuthService, AccountSessions và AccountBearerValidation kiểm tra lại cancellation sau các await/khâu kiểm tra mật khẩu. Kết quả đến muộn không được cấp JWT hoặc chấp nhận bearer sau deadline.
- AccountActions kiểm tra cancellation sau mail/consume. Không tự gửi lại mail, hoàn tác token đã consume hoặc coi cancellation là bằng chứng chưa commit.
- AuthController: logout-all hết deadline trả 503 với thông báo kết quả chưa chắc chắn; không trả 204 từ acknowledgement muộn. Token có thể đã bị thu hồi; không tự gọi lại.
- UploadResumeService: nếu storage trả acknowledgement sau cancellation nhưng persistence chưa bắt đầu, chỉ dọn key vừa tạo. Nếu persistence có thể đã commit thì giữ file, không xóa mù. UploadResumeResult thêm `outcomeUnconfirmed`; ResumesController trả 503 nếu không có file accepted và có kết quả không chắc chắn; partial accepted vẫn 202, từng receipt giữ trạng thái riêng.
- AIProcessingWorker, ResumeProcessingWorker, ScreeningProcessingWorker: kiểm tra shutdown sau các boundary và trước completion/failure tiếp theo; lỗi đến sau shutdown không tự ghi retry/failure. Lease recovery vẫn dùng cơ chế hiện có.
- ProcessingFailure phân biệt `AI_BUDGET_EXHAUSTED` và `AI_BUDGET_UNCONFIRMED`. Đây chỉ là phân loại; **không triển khai queue pause/resume** và không bỏ startup guard budget+workers.
- LiveApi phân biệt mutation mất response/JSON lỗi/5xx với lỗi chắc chắn, hướng dẫn tải lại trước khi thử thủ công; không tự resend. Response 401 cũ không được làm hết phiên mới. Recruiter hiển thị rõ receipt upload không chắc chắn.

## Bằng chứng mới

| Bộ kiểm thử | Kết quả quan sát | Giới hạn |
|---|---|---|
| Application | 283 PASS, 0 FAIL, 0 SKIP | `scratch/account-release-acceptance/evidence/application-20261030T030729567.trx` |
| API offline | 315 PASS, 0 FAIL, 0 SKIP | `api-20261030T025500402.trx` trong cùng thư mục; không phải toàn bộ API integration |
| Node contracts | 34 PASS, 0 FAIL | `frontend-recovery-green-2026-10-30.txt`; red trước sửa:29 PASS/5 FAIL |
| Browser race/rendering | 8 PASS, 0 FAIL | Chạy trên bundle mới, fake HTTP; không chứng minh transaction DB |
| Core PostgreSQL | 27 PASS, 1 FAIL, 0 SKIP /28 | `scratch/core-db-acceptance-evidence/core-db-20261030T030150425.trx`; một browser timeout ở login-switch-live |
| Infrastructure selected | 150 PASS, 0 FAIL, 0 SKIP | `scratch/account-release-acceptance/evidence/infrastructure-20261030T030852958.trx` |
| AccountRuntimeIndependent | 16 PASS, 0 FAIL, 0 SKIP | `scratch/core-db-acceptance-evidence/core-db-20261030T030808664.trx`; counter case được in EXCLUDED_NOT_EXECUTED, không tính PASS/SKIP |
| AccountRuntime đầy đủ | BLOCKED prerequisite | Counter theo ngày UTC chưa đủ điều kiện; không seed/reset để làm xanh |

Các lượt rerun không cộng thành tổng test mới. Các tiến trình kiểm thử trên đã hoàn tất; không còn runner của lần này đang chờ kết quả.

Ba case PostgreSQL mới đều PASS: (1) actual commit rồi interceptor báo mất acknowledgement, (2) actual commit rồi cancellation, (3) Job đóng trước persistence nên cleanup chỉ file chưa được tham chiếu. Fresh context xác nhận Resume/queue/file và sentinel độc lập; không claim đã mô phỏng mất gói mạng, crash PostgreSQL hoặc process crash.

Core browser FAIL: TimeoutError khi click Chuyển Live; locator đã resolve, chưa có successful API response. Screenshot/diagnostic được giữ tại `scratch/core-db-acceptance-evidence/browser-b98500a73ae54dd6ab9ff509c782b7e5/artifacts/`. Chưa xác định nguyên nhân; không coi bộ Core hoàn toàn PASS hay dùng việc fake-browser PASS để phủ nhận failure này.

Build Vite PASS: output mới `scratch/release-account-frontend-recovery-2026-10-30`, giữ bundle cũ. Một lệnh có empty-output trước đó bị tool policy chặn trước thực thi; thay bằng build vào thư mục mới, không dùng thao tác xóa. Hai fixture AccountRuntime/Core trỏ tới bundle mới. Không deploy.

Một số lượt red có lỗi fixture: Moq sai kiểu Task<ReadOnlyMemory<float>> và payload Screening dùng CandidateIds thay vì candidateIds. Đã sửa fixture rồi chạy lại; không tính chúng là lỗ hổng production. Queue oracle trong test upload dùng ResumeId thực tế, không dùng nhầm JobId.

## Phạm vi file

Production: `src/CVFlow.Application/Auth/{AuthService.cs,AccountSessions.cs,AccountActions.cs}`, `Resumes/UploadResumeService.cs`, `Resumes/Models/UploadResumeResult.cs`; `src/CVFlow.Api/Auth/AccountBearerValidation.cs`, `Controllers/{AuthController.cs,ResumesController.cs}`, `Workers/{AIProcessingWorker.cs,ResumeProcessingWorker.cs,ScreeningProcessingWorker.cs,ProcessingFailure.cs}`; `frontend/src/{api.js,RecruiterWorkspace.jsx}`.

Tests: Application `AuthenticationCancellationTests.cs`, `AccountActionsTests.cs`, `RecruiterUploadSafetyTests.cs`; API `AccountSessionPipelineTests.cs`, `WorkerCancellationBoundaryTests.cs`, `ResumesControllerTests.cs`, mới `CoreDatabaseUploadCommitTests.cs`; bundle fixture paths trong `AccountRuntimePostgresTests.cs`, `CoreDatabaseAcceptanceGoldenPathTests.cs`; `frontend/tests/contracts.test.mjs`; runner `scratch/run-core-db-acceptance.ps1` tách rõ Independent và counter prerequisite. Không sửa hai wrapper credential lịch sử.

## Những gì còn yếu / cần quyết định

1. **Mixed rollout account — BLOCKED:** hai host fake cùng state tái hiện pending user bị chặn ở enabled host nhưng có thể vào disabled host. Test characterization PASS xác nhận rủi ro, không phải security acceptance. Cần duyệt rollout đồng nhất/schema readiness và quy tắc backward compatibility trước thay đổi behavior; không tự auto-verify legacy.
2. **Worker quota recovery — BLOCKED:** cần duyệt chính sách pause/resume, exhausted-vs-uncertain, partial multi-send và ai reconcile. Giữ startup refusal, không phát minh queue states.
3. **Browser PostgreSQL — chưa xanh:** điều tra timeout vừa ghi; chỉ rerun khi có giả thuyết/diagnostic bổ sung. Không reset DB hoặc khởi động lại host5090.
4. **Parser isolation — chưa có OS boundary:** các giới hạn input/ZIP/XML hiện hữu không phải sandbox. Cần host/identity/resource enforcement được duyệt riêng.
5. AI quality/calibration, mail delivery thật, secret custody, backup/restore và deployment/security review còn là public gates; fake provider/mail tests không đóng chúng.
6. Retention/xóa CV chưa được chốt; không bật tự xóa. Crash/uncertain commit rộng hơn và logout/update mất kết nối chưa được chứng minh đầy đủ bằng các interceptor case ở đây.

## Ranh giới thực thi

DB chỉ dùng owned synthetic target `cvflow_verify_mp_cae2e0a47aa84e918782a13037d73883`, marker session đã biết, app principal, IPv4:55432. Có tạo synthetic test rows/files; giữ lại evidence và dữ liệu test. Không reset, không schema/HBA/role/grant/password change, không fallback5432, không WSL/service/relay repair, không real CV, không provider/mail/n8n/OAuth thật. Không thể lấy diff Git chuẩn vì workspace hiện không được Git nhận là repository; không tự init Git.

Việc tiếp theo nhỏ nhất: điều tra browser failure trên fixture cô lập; chốt rollout account và worker quota bằng contract trước khi sửa tiếp hai nhánh đó. Public vẫn BLOCKED.
