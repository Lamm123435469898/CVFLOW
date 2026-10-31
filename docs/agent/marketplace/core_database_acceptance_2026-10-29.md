# Nghiệm thu 3 mục cốt lõi — 29/10/2026

## Kết luận dễ đọc

**Đã hoàn thành đợt nghiệm thu có giới hạn cho cả 3 mục.** PostgreSQL/API: **19 PASS, 0 FAIL, 0 SKIP** ở lượt cuối; hợp đồng frontend: **19 PASS, 0 FAIL**. Một ca PostgreSQL còn chạy xuyên suốt giao diện React thật trên Edge, hoàn tất với **71 phản hồi API thành công**. Không cộng lượt chạy lại hoặc lượt browser nằm trong ca kiểm thử vào tổng số test mới.

Đây là bằng chứng tích hợp local với dữ liệu và AI giả lập, **chưa phải chứng nhận an toàn để mở Internet hoặc chất lượng AI tuyển dụng**. Không cần n8n/OAuth/Gmail/Calendar cho ba mục này.

## Mục 1 — Chống phân tích JD trùng

Đã chạy repository thật trên PostgreSQL 16:

- 8 kết nối đồng thời, có hàng rào đồng bộ trước enqueue và xác nhận 8 PostgreSQL backend PID khác nhau. Cùng một Job chỉ tạo 1 hàng queue; mọi lời gọi nhận cùng ID.
- Queue Pending/Processing được tái sử dụng. Completed/Failed/DLQ tạo công việc mới, không sửa trạng thái hàng cũ.
- JD không còn khớp mô tả dự kiến: báo xung đột, không ghi queue.
- Khi Job bị khóa bởi transaction khác: hủy enqueue không để lại queue; sau khi thả khóa có thể enqueue thành công.
- Bốn ca dữ liệu lịch sử không hợp lệ: quá số tiêu chí, quá chiều dài một tiêu chí, quá tổng dung lượng và JD quá dài. Publish bị từ chối 409; snapshot, revision và trạng thái public trước đó vẫn nguyên vẹn trong context mới.

Giới hạn: đây là coalescing của đường enqueue được hỗ trợ, không phải unique constraint cho mọi người ghi SQL. Không chứng minh mọi tình huống crash, mất kết nối hay commit không rõ kết quả.

## Mục 2 — Đăng xuất mọi thiết bị

Đã dùng AccountSessionStore/AccountSessionValidator và JWT gate thật:

- Bốn lời gọi thu hồi chạy đồng thời bằng context độc lập. Dấu phiên sau cùng tăng; dấu cũ bị từ chối, dấu mới được chấp nhận; tài khoản khác không đổi.
- Chờ khóa tài khoản rồi hủy: không báo thành công, dấu phiên không thay đổi.
- Tài khoản không tồn tại hoặc ngừng hoạt động: không xác nhận thu hồi và không chấp nhận phiên.
- Tiêm lỗi có kiểm soát: provider giả báo UPDATE thành công nhưng không đổi dữ liệu; kiểm tra hậu điều kiện từ chối báo thành công.
- Tiêm lỗi sau UPDATE thật nhưng trước xác nhận: transaction rollback; đọc từ context khác thấy dấu phiên ban đầu. Đây là fault injection trong test, không tạo trigger hay đổi schema.
- Hai lượt HTTP: anonymous bị 401; gửi ID của tài khoản recruiter khác trong body không đổi đối tượng cần thu hồi; hai JWT đã cấp cho chính tài khoản gọi đều bị 401 sau logout-all. Candidate và recruiter khác vẫn hoạt động; đăng nhập mới thành công.

Các test đọc metadata phiên từ PostgreSQL, không dùng validator luôn trả true. Lỗi provider/transaction trong test không được đổi thành thông báo logout thành công.

## Mục 3 — Hai vai trò và giao diện thật

Hai phiên tài khoản độc lập chạy trọn luồng HTTP; phiên thứ hai tiếp tục một luồng React/Edge thật:

1. Recruiter tạo Job, phân tích JD, xác nhận tiêu chí, chuyển Published và công khai snapshot.
2. Candidate xem JD, upload DOCX tổng hợp, xem kết quả riêng tư. Recruiter chưa thấy hồ sơ khi chưa đồng ý nộp.
3. Candidate khác không lấy hoặc nộp thay private check; thiếu consent bị từ chối; nộp lặp trả cùng application.
4. Recruiter tải lại đúng từng byte của CV được chia sẻ; recruiter khác nhận 404 và Candidate không dùng được endpoint recruiter.
5. Worker parse/screening thật ghi kết quả, thứ hạng và minh chứng; AI không tự tạo quyết định. Recruiter chủ động chọn OnHold.
6. Đóng Job làm tin biến mất khỏi endpoint công khai; lịch sử tự check vẫn thuộc Candidate.
7. Browser còn sửa tiêu chí/rule bắt buộc, sửa JD riêng mà không đổi snapshot công khai, thử DOCX lỗi để xác nhận kết quả cũ bị xóa, đăng nhập lại xem lịch sử và kiểm tra localStorage không lưu phiên.

AI và embedding đều giả lập. Điểm 100 trong test là oracle từ vector giả giống nhau; không phải bằng chứng mô hình chính xác hoặc CV đạt 100% yêu cầu.

## Cô lập và bảo vệ dữ liệu cũ

- Target đã kiểm tra thực: `127.0.0.1:55432`, PostgreSQL 16, database `cvflow_verify_mp_cae2e0a47aa84e918782a13037d73883`, role `cvflow_dev_app`.
- Receipt schema-ready và database comment `cvflow-verify-session:cae2e0a47aa84e918782a13037d73883` phải khớp; metadata owner là postgres. Không fallback 5432, không tự dựng lại database.
- Preflight chạy transaction read-only với statement timeout 5 giây/lock timeout 2 giây, kiểm tra quyền cần thiết và không có custom trigger trên users.
- Mỗi lượt tạo GUID/email tổng hợp mới. Không gọi ResetAsync, không DELETE/TRUNCATE hay migration. Hàng/file tổng hợp mới được giữ lại, kể cả fixture lỗi và dữ liệu cố ý vượt budget.
- Worker chỉ được tick thủ công; không khởi chạy vòng hosted worker của ứng dụng. Adapter test giới hạn claim vào đúng Job mới và Resume/ScreeningRun thuộc Job đó. Một queue tổng hợp ngoài phạm vi được giữ Pending, không claim/retry qua cả luồng.
- Adapter claim là chốt an toàn của fixture, **không phải nghiệm thu mới cho toàn bộ thuật toán claim/recovery không giới hạn của production**. Repository enqueue, persistence, parser, evaluator và worker xử lý còn lại là code thật.
- Dùng handoff cấu hình riêng có sẵn, kiểm tra tuple nguồn trước khi đổi sang database sở hữu. Credential chỉ chuyển qua môi trường child test đã lọc; không in, ghi vào report, args hay sửa giá trị. Không tuyên bố zero exposure: tiến trình con và người có quyền đọc bộ nhớ/môi trường của nó vẫn thuộc ranh giới tin cậy.
- Fake AI/embedding thay provider thật; HttpClient qua factory bị chặn outbound; browser chặn request trang ra ngoài origin local. Không có Live AI, email, calendar hoặc n8n. Không thực hiện đo packet để tuyên bố toàn máy không có lưu lượng nền.
- Không khởi động WSL/PostgreSQL/relay; dùng endpoint đang sẵn có. Không đổi HBA, role database, mật khẩu, quyền hay database Development/lịch sử.

Kết nối thành công **không chứng minh password authentication**. Quan sát trust exposure từ trước chưa được đóng bởi đợt này.

## Bằng chứng mới và các lần chưa đạt

| Lần kiểm tra | Kết quả thực |
|---|---|
| Build đầu bằng child environment quá tối giản | NETSDK1060: assets resolution thiếu đường dẫn profile; chưa chạy test |
| Sau bổ sung metadata profile/AppData và vị trí NuGet cache có sẵn | 13/13 PostgreSQL/API PASS, chưa thêm browser |
| Thêm browser lần đầu | 12 PASS / 1 FAIL, timeout ở recruiter-login |
| Thêm phân đoạn chẩn đoán và ca âm | 17 PASS / 1 FAIL, timeout ở login-switch-live; 0 API response thành công trong browser |
| Thêm chờ React hiển thị đầy đủ trước thao tác | 18/18 PASS, browser receipt 71 response |
| Lượt cuối, thêm rollback sau UPDATE thật và body ID người khác | **19/19 PASS**, browser receipt 71 response |
| Node syntax check fixture mới | Exit 0 |
| Frontend contracts + recruitment limits | **19/19 PASS** |
| Vite build mới, output riêng | Exit 0; 19 modules |

Không sửa ứng dụng để che timeout. Screenshot lần lỗi cho thấy landing page đã hiển thị khi chụp sau lỗi; fixture nay chờ ba thẻ demo xuất hiện trước click. Hai lượt sau thành công; chưa đủ để khẳng định mọi vấn đề cold start đã được xử lý tận gốc.

Bằng chứng lượt cuối:

- `scratch/core-db-acceptance-evidence/core-db-20261029T114324060.trx` — counters được đọc lại: total/executed/passed 19, failed/notExecuted 0.
- `scratch/core-db-acceptance-evidence/browser-0e2d33f321af449789332e385aec6634/artifacts/core-db-browser-receipt.json`.
- Cùng thư mục có ảnh `fake-postgres-private-check.png`, `fake-postgres-recruiter-review.png`; ảnh recruiter được mở kiểm tra.
- Các TRX và ảnh lỗi trước đó vẫn giữ, không gộp với lượt cuối.
- Build .NET riêng: `scratch/core-db-acceptance-output`. Build frontend mới: `scratch/core-db-acceptance-frontend`.
- Browser dùng `scratch/input-account-hardening-frontend`; sau đó build lại source hiện tại và so SHA-256 của index.html, JS và CSS được index tham chiếu: cả ba giống từng byte. Không suy ra từ tên bundle đơn thuần.

## File thực hiện

Tạo mới:

- `scratch/run-core-db-acceptance.ps1` — default Preflight; Test phải chỉ định; chốt target trước test, lọc environment, kết quả TRX có timestamp.
- `tests/CVFlow.Api.Tests/Marketplace/CoreDatabaseAcceptanceTests.cs` — concurrency, trạng thái queue, hủy khóa và metadata phiên.
- `tests/CVFlow.Api.Tests/Marketplace/CoreDatabaseAcceptanceFailureTests.cs` — publication rollback và fault injection logout.
- `tests/CVFlow.Api.Tests/Marketplace/CoreDatabaseAcceptanceGoldenPathTests.cs` — HTTP/JWT/PG hai phiên, consent, resource authorization và logout-all.
- `tests/CVFlow.Api.Tests/Marketplace/CoreDatabaseAcceptanceQueueScope.cs` — giới hạn queue fixture.
- `tests/CVFlow.Api.Tests/Marketplace/CoreDatabaseBrowserAcceptance.cs` — browser/worker pump có deadline, input qua stdin, stream output giới hạn.
- `frontend/tests/core-database-acceptance.mjs` — thao tác React thật; không mock API response.
- Báo cáo này.

Cập nhật: đầu `completion_backlog_2026-10-28.md` để phân biệt bằng chứng mới với lịch sử. Không sửa application source, source test cũ, wrapper test cũ, project hoặc cấu hình.

Chạy lại bằng PowerShell 7 hiện có, chỉ khi cần nghiệm thu lại; mỗi Test tạo thêm dữ liệu tổng hợp, không tự xóa:

```powershell
& 'C:\Users\ADMIN\.cache\codex-runtimes\codex-primary-runtime\dependencies\native\powershell\pwsh.exe' -NoProfile -File 'D:\CVFlow\scratch\run-core-db-acceptance.ps1' -Action Preflight
& 'C:\Users\ADMIN\.cache\codex-runtimes\codex-primary-runtime\dependencies\native\powershell\pwsh.exe' -NoProfile -File 'D:\CVFlow\scratch\run-core-db-acceptance.ps1' -Action Test
```

Runner phụ thuộc runtime pwsh/cache, Npgsql tại output API cũ đã duyệt, .NET SDK/cache hiện có, Node `D:\node.exe`, Edge và frontend build hiện tại. Thiếu prerequisite thì dừng; không tự cài, reset hoặc sửa hạ tầng. .NET dùng --no-restore và output riêng, không ghi đè host người dùng đang mở.

## Việc tiếp theo — chưa thuộc kết quả hoàn tất này

1. Xác minh email/khôi phục tài khoản theo contract đã thiết kế, bắt đầu bằng mail giả lập; chưa gửi email thật.
2. Đóng rủi ro PostgreSQL trust theo phạm vi phê duyệt hạ tầng riêng. Chưa coi kết nối hiện tại là xác minh SCRAM.
3. Trước public: cách ly parser, quota bền vững khi nhiều instance, AI quality/calibration, secret custody, backup/restore và deployment/security review. Crash/uncertain commit và mất kết nối giữa logout/update còn là phạm vi kiểm thử khác.
4. Thời hạn giữ self-check chưa chốt: chỉ thiết kế/kiểm thử chính sách; **không triển khai hay bật xóa CV tự động**.
5. Automation phỏng vấn vẫn là mốc riêng; không bật dispatcher/n8n/OAuth.

Không cần người dùng Ctrl+C host hoặc nhập lại API key cho đợt đã hoàn tất này. Host nghiệm thu dùng cổng loopback ngẫu nhiên và đã dispose khi test kết thúc.

## Quy tắc đã áp dụng

- LEARN-001/002 — tách build, lỗi fixture, API/PG thật và AI giả; giữ các lần FAIL, không dùng test count lịch sử làm evidence mới.
- LEARN-003 — output build riêng; không ghi đè binary host đang chạy.
- LEARN-005 — kiểm tra routing Job/Resume/ScreeningRun và giới hạn claim trước worker tick.
- LEARN-008/009 — context độc lập, có test 8 PostgreSQL connection thật; đọc lại trạng thái sau transaction từ context khác.
- LEARN-010 — rollback qua transaction disposal trên lỗi/return, không thêm rollback chồng.

Ứng viên learning mới, chưa sửa registry: child build environment bỏ cả metadata profile có thể làm assets resolution lỗi dù cache tồn tại; DOMContentLoaded không phải điều kiện sẵn sàng của giao diện React. Chỉ ghi đây là lỗi đã quan sát trong fixture, không suy ra lỗ hổng production.

**Trạng thái cuối: 3 mục nghiệm thu local hoàn tất trong phạm vi nêu trên; public release vẫn CHƯA ĐẠT.**
