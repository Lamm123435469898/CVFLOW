# Kết quả đợt tiếp tục: SCRAM và kiểm tra hồi quy

Ngày địa phương 30/10/2026; receipt dùng UTC 29/10. Người dùng đã duyệt thay đúng hai method HBA, backup/reload/rollback và kiểm tra xác thực; chấp nhận test role lịch sử có thể bị chặn, không duyệt xoay mật khẩu. Đây là bằng chứng công việc thực tế, không phải tuyên bố đã chạy đủ sáu giờ hoặc sản phẩm đã public-ready.

## Hạ tầng đã thực thi

Cluster PostgreSQL16/main, port55432, system identifier `7686188509103464071`, Ubuntu-24.04 đã Running. Guard xác nhận DB verification marker và peer-admin trước thao tác. Không restart/start PostgreSQL, không đổi networking, role, password, privileges hoặc schema trong đợt này.

File `/etc/postgresql/16/main/pg_hba.conf` hiện có thứ tự active rules:

```text
local all postgres peer
local cvflow_dev cvflow_dev_app scram-sha-256
host cvflow_dev cvflow_dev_app 127.0.0.1/32 scram-sha-256
local all all scram-sha-256
host all all 127.0.0.1/32 scram-sha-256
```

Chỉ hai từ `trust` cuối được thay. Giữ nguyên comment, thứ tự, địa chỉ và metadata owner postgres UID105/GID109, mode0640. Fail closed nếu file/reparse/xattr/rules khác dự kiến. Backup `/var/tmp/cvflow-hba-ad0qwnd3` mode0700; hai file `original`, `candidate` mode0640. SHA256 ở `scratch/account-release-acceptance/evidence/hba-backup-receipt-2026-10-30.json` là **digest file HBA không chứa password**, không phải password/verifier.

Đã atomic replace, kiểm tra parser rồi gọi `pg_reload_conf()`; không restart. Peer-admin đang mở và một peer connection độc lập sau reload đều hoạt động. Không dùng thành công qua trust như bằng chứng password.

## Bằng chứng xác thực mới

Receipt cuối: `scratch/account-release-acceptance/evidence/hba-verify-20261029T171240553.json`, UTC17:12:40. Verify là lượt riêng **không edit/reload**; xác nhận current-file digest đúng candidate. Parser:5rules,0errors,0trust,4SCRAM,1peer.

Ma trận21record:5CONNECTED (gồm precheck),11PASSWORD_AUTH_DENIED,3PASSWORD_REQUIRED,2PEER_AUTH_DENIED. Không cộng thành21 kiểm thử sản phẩm độc lập.

- Credential ứng dụng hiện có: fresh Windows TCP và Unix socket đăng nhập đúng `cvflow_dev_app` vào Development và DB verification.
- Credential sai/thiếu: bị từ chối trên cả hai transport; Windows TCP postgres sai/thiếu bị từ chối; Unix socket postgres từ ordinary nobody bị peer từ chối.
- Historical `cvflow_test_user` sai/thiếu bị từ chối TCP/socket. **Credential đúng của role này chưa được đọc hoặc thử: tương thích fixture cũ UNVERIFIED.** Không tự rotate để làm test xanh.
- Socket positive dùng OS postgres để không giao secret thật cho UID nobody dùng chung; DB identity vẫn app role, không SET ROLE/superuser substitution. Socket negative chạy nobody UID/GID65534 đã xác nhận. Không tuyên bố positive ordinary-user handoff đã kiểm chứng.
- Windows positive quan sát SSL=true; chưa chứng minh certificate/hostname validation hay production TLS policy.

Receipt Apply đầu có lỗi định dạng: PowerShell phát thêm `{}` từ kết quả OpenAsync. Đã suppress output không cần thiết, thêm shape assertion và chạy lại Verify để có21record phẳng. Không dùng receipt lỗi shape làm bằng chứng cuối; không đổi HBA thêm lần nữa.

## Source/tooling của đợt này

- `scratch/account-release-acceptance/hba_file_guard.py`: exact patch, private backup, ownership/digest gate, atomic replacement, guarded rollback và read-only verify.
- `scratch/account-release-acceptance/auth_socket_probe.py`: fixed psql identity metadata, bounded child, output categorical; password qua stdin tới child environment ngắn hạn, không argv/file/log.
- `scratch/account-release-acceptance/remediate-approved-hba.ps1`: fixed ADMIN/server/target guards, persistent và independent peer recovery, fresh auth matrix, default Verify; Apply cần switch phê duyệt riêng.
- `tests/CVFlow.Api.Tests/Auth/AccountRuntimePostgresFailureTests.cs`: thêm ba ca đóng connection test-owned sau write trước commit và quan sát bằng context mới. Kết quả cuối ghi bên dưới sau khi thực thi.

Secret đã có được dùng trong memory và environment của child psql ngắn hạn; không tuyên bố zero exposure trước OS admin/debugger/transcription. Không in/copy secret vào receipt, không đọc PostgreSQL password verifiers. Windows private source precedence của harness không thay cấu hình runtime API.

## Kiểm tra hồi quy

- Schema repeatable: **5PASS/0FAIL/0SKIP**, `scratch/core-db-acceptance-evidence/core-db-20261029T171329332.trx`.
- AccountRuntime trước thêm disconnect: **14PASS/0FAIL/0SKIP**, `scratch/core-db-acceptance-evidence/core-db-20261029T171550742.trx`.
- AccountRuntime cuối, gồm ba disconnect cases: **17PASS/0FAIL/0SKIP**, `scratch/core-db-acceptance-evidence/core-db-20261029T171643769.trx`. Actual client CloseAsync đã hoàn tất sau write; context mới thấy stamp/password/verification/token chưa đổi và explicit retry có thể dùng token. Đây không phải mô phỏng server crash hoặc mất COMMIT packet.
- Core cuối: **25PASS/0FAIL/0SKIP**, `scratch/core-db-acceptance-evidence/core-db-20261029T171823178.trx`; runner exit0. Bao gồm browser thật/API thật local trên synthetic target, không provider thật. Browser receipt `scratch/core-db-acceptance-evidence/browser-a886584f594b433e8767f9813d770228/artifacts/core-db-browser-receipt.json`:71actualApiResponses,1PASS/0FAIL lồng trong suite.
- Tổng ba suite không trùng: **47PASS/0FAIL/0SKIP**. Không cộng14test rerun trước,21auth records hoặc browser assertions lồng thành tổng lớn hơn.
- PowerShell AST parse:5file dưới `scratch/account-release-acceptance/`,0syntaxerrors. Không execute installer/publish script khi parse; syntax check không thay runtime proof.

Không reset database/counter; giữ dữ liệu/file synthetic. AccountRuntime phụ thuộc fixture cap7 của ngày UTC hiện tại; không xóa counter hoặc tự seed ngày khác để né điều kiện.

## Rollback và giới hạn

Không rollback trong lượt thành công. File guard chỉ khôi phục original nếu current digest vẫn đúng candidate của đợt này (hoặc xác nhận original đã có); concurrent edit/unknown timeout phải STOP để operator kiểm tra, không overwrite mù. Recovery cần peer OS postgres hiện có, kiểm tra đúng server/file/backup rồi restore original và reload, xác minh peer bằng connection mới. **Rollback sẽ mở lại trust** nên chỉ dùng khi có sự cố cần khôi phục trong maintenance window và operator quyết định, không dùng vì test-role fixture cũ thiếu password đúng. Không đưa lệnh copy/kill rộng vào runbook.

Atomic rename không tạo universal writer lock: cần maintenance window hợp tác; metadata check và last-byte comparison không loại hết TOCTOU trước local privileged writer. Backup HBA không phải backup database/CV hoặc DR drill. Không xóa backup tự động.

## Chưa đủ để public

AccountActions/ProviderBudget vẫn mặc định OFF, production mail unavailable, ba bảng mới chỉ ở DB verification. Parser vẫn cùng process; distributed per-actor admission, worker backpressure, AI calibration/human review, secret custody, backup/restore và deployment review còn mở. Không gọi provider/mail thật, OAuth/n8n; không triển khai xóa CV khi retention chưa chốt. A03/B5 không được nghiệm thu trong đợt này.

Ưu tiên tiếp theo: chốt host pilot và parser isolation boundary, sau đó làm sandbox/quotas theo đúng host; chốt mail provider/custody trước bật AccountActions; thực hiện AI benchmark tổng hợp với model/request cap được duyệt riêng; DR drill vào target mới được duyệt. Không có cơ sở tuyên bố đã đóng tất cả điểm yếu hoặc đủ an toàn cho dữ liệu thật. Host nghiệm thu người dùng đã dừng được giữ nguyên, không tự bật lại port5090.

AGENT LEARNINGS APPLIED: LEARN-001/002 (tách source/build/runtime và lưu failures); LEARN-006–010 (target guard, không reset, actor/context độc lập, routing và phạm vi fixture). Những ràng buộc đã áp dụng của đợt trước tiếp tục giữ nguyên.

NEW LEARNING CANDIDATE: kết quả Task API có thể phát output phụ qua PowerShell pipeline; receipt bảo mật cần shape assertion và lượt verify độc lập. Không tự sửa AGENT_LEARNINGS.md.
