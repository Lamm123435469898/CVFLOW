# Báo cáo tiếp tục: tài khoản và các cổng an toàn trước public

**Hồ sơ trước phê duyệt schema.** Đợt tiếp theo đã được người dùng duyệt và thực hiện trên owned verification DB: xem [kết quả mới](reliability_execution_2026-10-29.md). Những câu “chưa cài/chưa chạy” dưới đây ghi lại trạng thái tại lúc lập báo cáo này, không phải trạng thái nghiệm thu mới nhất. Development rollout, HBA remediation và public vẫn chưa thực hiện.

Ngày 2026-10-29. Phạm vi: source, mail giả lập và kiểm thử tổng hợp; không phải nghiệm thu public. **Chưa cài schema mới, chưa đóng PostgreSQL trust, chưa bật mail thật hoặc quota mới.**

## Kết quả theo ba mục người dùng yêu cầu

1. **Xác minh email/khôi phục tài khoản: đã có source và kiểm thử giả lập.** Chính sách đã được người dùng chọn: link xác minh 24 giờ, reset 30 phút, tổng cộng 3 yêu cầu/giờ/tài khoản; tài khoản mới chưa xác minh không đăng nhập; tài khoản cũ không bị tự đánh dấu đã xác minh. Tính năng mặc định tắt; adapter mail production không khả dụng. Chưa nghiệm thu lưu trữ PostgreSQL của tính năng này.
2. **PostgreSQL trust: chưa xử lý hạ tầng.** Đã chuẩn bị ranh giới khảo sát, recovery và phê duyệt thay đổi riêng trong [kế hoạch trust](postgresql_trust_execution_gate_2026-10-29.md). Kết nối thành công hiện tại không chứng minh SCRAM. Không sửa HBA, reload, role hoặc mật khẩu.
3. **Các cổng public: có cải tiến source, vẫn còn blocker.** Parser có giới hạn text/node/depth/word và hủy nhưng vẫn chạy trong process. Có source quota provider dùng bộ đếm PostgreSQL, mặc định tắt và chưa cài bảng. Bộ benchmark AI có 8 ca tổng hợp, chưa gọi model/chấm chất lượng. Secret custody, backup/restore, sandbox parser và deployment cần nghiệm thu riêng. Xem [cổng public](public_release_gate_2026-10-29.md).

## Thay đổi chính

- `src/CVFlow.Application/Auth/AccountActions.cs`: token ngẫu nhiên, digest gắn purpose, origin HTTPS cố định, TTL/quota; phản hồi yêu cầu không tiết lộ tài khoản có tồn tại. Không trả token hoặc tự đăng nhập.
- `src/CVFlow.Infrastructure/Auth/AccountActionStore.cs`: source transaction khóa account trước token, kiểm tra email/version/expiry; reset đổi hash và tăng session version cùng việc tiêu thụ token. Chỉ biên dịch, chưa chạy SQL nhánh này.
- `src/CVFlow.Infrastructure/Auth/UnavailableAccountMail.cs`: mặc định không gửi mail. Adapter fake chỉ dùng trong tests.
- AuthService, AccountSessions, MarketplaceService/Store, MarketplaceController, DependencyInjection và Program: wiring có feature flag; registration mới tạo trạng thái pending khi được bật. Không dùng IsActive để thay thế trạng thái xác minh hoặc bỏ qua suspension.
- `src/CVFlow.Api/Controllers/AccountActionsController.cs`: bốn POST, body cap, deadline, throttle và phản hồi chung; `Api/Security/ApiSecurityHeaders.cs`: no-store trên auth/candidate, no-referrer và các header API.
- `src/CVFlow.Infrastructure/AI/ProviderBudgetHandler.cs` và DI: giữ chỗ request trước generation/embedding, fail closed nếu không xác nhận được reservation; không hoàn tiền request có kết quả bất định. Không phải quota token/chi phí, không thay thế quota phân tán theo người dùng.
- `src/CVFlow.Infrastructure/Resumes/ParserBudget.cs` và parser DOCX/PDF: giới hạn cấu trúc/text, tránh quét bảng thưa theo tích hàng/cột; không coi đây là sandbox CPU/RAM.
- `frontend/src/accountLink.js`, `AccountActionPanel.jsx`, `main.jsx`, `api.js`, `frontend/index.html`: link fragment được lấy rồi gỡ khỏi URL; xác nhận chủ động, không GET redemption/tự retry/tự login; lỗi bất định không tuyên bố thao tác chưa xảy ra.
- `.gitignore`: loại output và các dạng file private khỏi lần thêm Git sau này; không phải bằng chứng secret scan hoặc làm sạch lịch sử.
- Hai SQL proposal: [account_actions_001.sql](account_actions_001.sql), [provider_budget_001.sql](provider_budget_001.sql). Chưa thực thi; không backfill hoặc cấp quyền tự động.
- Tests mới/sửa trong Application/Auth, Api/Auth và CoreDatabaseAcceptance, Infrastructure/AI và Resumes, frontend/tests. Runner `scratch/run-core-db-acceptance.ps1` thêm lựa chọn AccountSchema; mặc định Core giữ nguyên, không tự provisioning/reset.

## Bằng chứng mới đã chạy

| Nhóm | Kết quả cuối | Bằng chứng/giới hạn |
|---|---:|---|
| Application đầy đủ | 260 PASS, 0 FAIL, 0 SKIP | `scratch/release-account-evidence/account-application-validated.trx`; không DB |
| API subset liên quan | 40 PASS, 0 FAIL, 0 SKIP | `account-api-schema-prepared.trx` cùng thư mục; HTTP/security/session/quota; không chạy suite schema mới |
| Infrastructure parser/auth/AI subset | 110 PASS, 0 FAIL, 0 SKIP | `parser-auth-ai-final.trx`; 5 test quota được chạy lại sau khi thêm barrier đồng thời: `quota-handler-barrier.trx`, 5/5; không cộng rerun |
| PostgreSQL/API Core | 20 PASS, 0 FAIL, 0 SKIP | `scratch/core-db-acceptance-evidence/core-db-20261029T122755261.trx`; DB tổng hợp sở hữu sẵn, không reset |
| Frontend contract | 28 PASS, 0 FAIL | Node tests account-actions/contracts/recruitment-limits |
| Browser account | 3 PASS, 0 FAIL, exit 0 | React build thật, MOCK_HTTP, không DB; có tình huống xác nhận trả 504 bất định |
| Browser candidate races hiện có | 8 PASS, 0 FAIL | Tổng hợp; không gọi AI thật |
| Frontend build | PASS | Vite 21 modules, `scratch/release-account-frontend` |

Core có một ca browser lồng trong test: 63 phản hồi API thành công, receipt `scratch/core-db-acceptance-evidence/browser-da876681ebab4893af3be03550e813e8/artifacts/core-db-browser-receipt.json`. Không cộng browser lồng hoặc rerun vào tổng suite. Core chạy với các tính năng mới tắt và AI giả lập; không chứng minh account schema mới.

Ca commit bất định mới thực hiện COMMIT thật rồi inject exception; context mới xác nhận session cũ đã bị vô hiệu. Đây không phải cắt TCP thật hoặc crash process, và không bao phủ mọi cuộc đua logout/update.

Lần build đầu có CS0542 do tên lớp logger test trùng method; đã đổi tên và các lượt cuối PASS. Warning private Request che ControllerBase.Request đã sửa. Không che các lần lỗi ban đầu bằng tổng PASS cuối.

## Đã chuẩn bị nhưng chưa chạy

`tests/CVFlow.Api.Tests/Auth/AccountSchemaPostgresAcceptanceTests.cs`: 6 test đã được compiler kiểm tra trong build API, **chưa được chọn thực thi**. Dự kiến kiểm tra verify đồng thời/replay/suspension; reset và version; hash/login tổng hợp; quota account đồng thời; purpose/email mismatch; quota provider qua nhiều context và reread.

Các test chỉ chạy sau schema/grant được phê duyệt. Test quota cần chưa có counter ngày hiện tại; nếu đã có thì dừng prerequisite, không xóa/reset. Chưa chứng minh expiry/rollback ở mọi nhánh SQL, full HTTP reset với JWT thật, crash hoặc lỗi commit của schema mới. Fake atomic store không chứng minh durability đa instance.

## Giới hạn và việc tiếp theo

- Adapter mail thật chưa có; đồng nhất status/body không chứng minh chống dò tài khoản qua timing. Không quảng bá delivery bền vững từ mail fake.
- AccountActions mặc định OFF; origin cố định, routing `/account`, schema và quyền phải được xác nhận trước enable. Legacy được giữ nguyên không đồng nghĩa đã verified.
- Quota denial còn tương tác retry/DLQ worker; cần quyết định pause/backpressure và phục hồi trước bật production. Bộ đếm ngày không là giới hạn tiền hoặc toàn bộ admission control.
- Không gửi mail/Gemini thật, không OAuth/n8n, không WSL, deploy, cài package, thay HBA/role/credential, reset dữ liệu hay xóa CV. Retention chưa chốt và chưa bật xóa.

## Phê duyệt cụ thể cần tiếp theo — chưa được thực hiện

**A — chỉ DB tổng hợp:** phê duyệt kiểm tra target/backup, thực thi hai SQL proposal để tạo đúng 3 bảng trên `cvflow_verify_mp_cae2e0a47aa84e918782a13037d73883`, rồi cấp `SELECT, INSERT, UPDATE` trên ba bảng đó cho `cvflow_dev_app`; chạy 6 test AccountSchema với dữ liệu giả và cap provider giả 7. Không áp dụng Development, không reset, không sửa role password/HBA hoặc bật provider/mail. Nếu thiếu quyền UPDATE cột users liên quan, dừng xin phạm vi riêng; không tự cấp.

Lệnh dự kiến sau phê duyệt và prerequisite, không chạy ở đây: `pwsh -NoProfile -File D:\CVFlow\scratch\run-core-db-acceptance.ps1 -Action Test -Suite AccountSchema`. Không mặc định `pwsh` cache là host ổn định; operator chọn executable đã duyệt. SQL cần đúng admin path đã được kiểm tra và phê duyệt riêng, không dùng tài khoản runtime để lách quyền.

**B — khảo sát trust, chưa sửa:** phê duyệt kiểm tra metadata HBA/listener/client topology và đường recovery peer-admin trong Ubuntu-24.04 đang Running; nếu distro dừng thì dừng, không tự start. Không in secret/verifier, không đọc application rows, không auth probe, không edit/reload/rotate. Sau khảo sát mới đưa exact HBA diff và rollback để xin phê duyệt thay đổi tiếp.

**C — public:** phải chọn deployment/runtime cho parser sandbox, chủ sở hữu secret và backup, RPO/RTO, tiêu chí AI human review; không có phê duyệt deploy hoặc mail thật ngầm định.

Kết luận: **SOURCE + SYNTHETIC VERIFIED TRONG PHẠM VI TRÊN; ACCOUNT POSTGRES ACCEPTANCE / TRUST / PUBLIC RELEASE CHƯA ĐÓNG.**
