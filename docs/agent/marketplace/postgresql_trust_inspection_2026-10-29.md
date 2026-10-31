# PostgreSQL trust — khảo sát được phê duyệt, chưa remediation

Ngày 29/10/2026. Người dùng đã duyệt mục 2: metadata và đường peer-admin, không edit/reload/rotate. Không thực hiện negative-password probe.

## Bằng chứng mới

Receipt trước schema: `scratch/account-release-acceptance/evidence/infrastructure-20261029T151931286.json`; sau schema: `infrastructure-20261029T152841214.json`. Script: `scratch/account-release-acceptance/inspect-infrastructure.ps1`.

- Windows ADMIN SID đúng literal đã duyệt, kết thúc 1002. Host cố định `C:\Users\ADMIN\.cache\codex-runtimes\codex-primary-runtime\dependencies\native\powershell\pwsh.exe`, PowerShell 7.6.5 x64. Đây là đường cache, không coi là bản cài có lifecycle ổn định.
- `C:\Windows\System32\wsl.exe --list --verbose`: Ubuntu-24.04 Running, WSL2, exit 0; không start distro. Signature observation là Valid/Microsoft Windows, owner TrustedInstaller; **không phải nghiệm thu offline Authenticode/B5** hoặc bằng chứng zero-network.
- Đường admin: explicit distro Ubuntu-24.04, OS user postgres, `/usr/bin/psql -X -w --host=/var/run/postgresql --port=55432 --username=postgres --dbname=cvflow_verify_mp_cae2e0a47aa84e918782a13037d73883`; SQL qua stdin. `current_user=session_user=postgres`, Unix socket, Linux UID 105. Không sudo/su/SET ROLE hoặc password superuser.
- Server major16, client psql 16.15; system identifier `7686188509103464071`, target owner postgres và marker đúng. Không đọc PostgreSQL verifiers/pg_authid, HBA options có thể chứa secret, process arguments/environment hoặc application rows trong khảo sát.
- Runtime settings: port55432, socket `/var/run/postgresql`, listen_addresses `*`, ssl `on`. `ss` chỉ lọc listener port55432: `0.0.0.0:55432` và `[::]:55432`. Không chứng minh Internet reachability hoặc TLS của từng client.
- Windows listener `127.0.0.1:55432` và `::1:55432`, cùng PID10104 `C:\Program Files\WSL\wslrelay.exe`; không thấy listener55433 trong lượt này. Không phục hồi Windows/Python hoặc Linux/Python relay. Metadata clients tại thời điểm khảo sát chỉ thấy phiên peer-admin của chính lượt đó; đây không phải inventory đầy đủ các client đang offline.
- File `/etc/postgresql/16/main/pg_hba.conf`: regular file, postgres:postgres, mode0640; mtime 05/10/2026 23:34:31 +07. `pg_conf_load_time()` 28/10/2026 10:50:45 +07. View rules không có parse error.

## Rule hiện có trong view, đúng precedence

| Order | File line | Selector | Method |
|---:|---:|---|---|
| 1 | 1 | local / all databases / postgres | peer |
| 2 | 3 | local / cvflow_dev / cvflow_dev_app | scram-sha-256 |
| 3 | 4 | host / cvflow_dev / cvflow_dev_app / 127.0.0.1/32 | scram-sha-256 |
| 4 | 5 | local / all databases / all users | trust |
| 5 | 6 | host / all databases / all users / 127.0.0.1/32 | trust |

Tất cả rule trả về thuộc cùng file, không thấy include mở rộng trong view. Không có IPv6 HBA allow trong các rule trả về; không tự thêm allow mới.

**Kết luận có bằng chứng:** file rules có ngoại lệ SCRAM chỉ cho Development tuple, còn verification DB không thuộc ngoại lệ đó. Điều này phù hợp với lịch sử đúng/sai password khác nhau giữa hai database. Local postgres đi vào peer trước trust; local role khác vẫn có selector trust. TCP loopback postgres cũng khớp trust trong view, nên rủi ro mạo danh superuser qua TCP vẫn nghiêm trọng nếu rules này đang được nạp.

**Giới hạn:** `pg_hba_file_rules` phản ánh file hiện tại, không phải chứng minh từng rule đã loaded hoặc fresh authentication outcome. Mtime trước config load hỗ trợ sự nhất quán nhưng không thay positive/negative tests. Không kết luận fresh SCRAM PASS từ kết nối thành công, từ ssl=on hoặc từ bản report lịch sử.

Roles metadata: postgres là superuser; cvflow_dev_app và cvflow_test_user có LOGIN, không superuser/CREATEROLE/CREATEDB/BYPASSRLS; valid-until null; không thấy membership cho ba role trong catalog snapshot. Không kiểm tra hash format/password correctness. Credential test-role từng thất bại dưới SCRAM vẫn UNVERIFIED.

## Thay đổi tối thiểu được đề xuất — chưa thực hiện

Giữ nguyên rules 1–3 và comments/whitespace không liên quan. Đổi **method của đúng hai rule cuối**:

```diff
-local all all trust
+local all all scram-sha-256
-host all all 127.0.0.1/32 trust
+host all all 127.0.0.1/32 scram-sha-256
```

Đây là **diff ngữ nghĩa chuẩn hóa từ catalog**, chưa phải byte-exact patch của file. Bước được phê duyệt tiếp phải so khớp file/rule ordering lại, giữ cả rule hẹp Development và peer-admin. Không sửa listener, IPv6, firewall, relay hoặc thêm ngoại lệ trust để làm test xanh. TCP-only không đủ vì socket trust vẫn có thể chọn role khác postgres.

Ảnh hưởng: verification DB/app-role, cvflow_test/test-role và các client loopback/socket khác trước đây dùng trust; kể cả các helper admin TCP không password. Peer-admin postgres phải tiếp tục hoạt động. Wrapper test chuẩn dùng CVFLOW_TEST_PASSWORD trước PGPASSWORD; runner owned acceptance có handoff riêng từ Development connection source rồi ghim database/endpoint/role tổng hợp, không chứng minh test-role fixture credential đúng.

## Ranh giới xin duyệt tiếp theo

1. Duyệt kiểm tra lại metadata, backup riêng đúng HBA file với owner/mode, so khớp candidate hai-method-only; giữ một recovery peer-admin và kiểm chứng peer session độc lập.
2. Duyệt áp dụng exact patch đã khớp, kiểm tra parser trước reload; **reload, không restart**, không đổi password/role/listener.
3. Duyệt fresh nonpooled auth matrix trên cả Development và owned verification: đúng credential app phải qua; thiếu/sai password phải bị lỗi auth trên TCP IPv4 và socket; ordinary Linux user không được local impersonation; TCP postgres không-password phải bị từ chối; peer postgres vẫn qua. Không coi timeout/refused là auth PASS. Không lấy credential test-role chưa xác minh thay credential app.
4. Nếu credential hợp lệ không qua, dừng; rotation riêng cần phê duyệt riêng và private handoff. Không đọc verifier hoặc in credential để đoán.
5. Duyệt rollback exact backup + reload nếu legitimate clients hỏng; chỉ ghi đè khi current file vẫn đúng candidate do chính phiên tạo, không đè chỉnh sửa đồng thời. Rollback không khôi phục bảo mật, không hoàn tác SQL grant/credential.

Trước bước này cần xác nhận những client test-role cần duy trì. Không có phê duyệt sửa HBA trong câu “duyệt mục 1 và 2” của đợt hiện tại; mục 2 chỉ là khảo sát. **TRUST REMEDIATION OPEN; READY FOR NARROW CHANGE APPROVAL, SUBJECT TO CLIENT/RECOVERY PREREQUISITES.**

Lựa chọn cần operator chốt trước edit: nếu credential cvflow_test_user chưa thể xác minh, có chấp nhận client test-role tạm thời bị từ chối theo fail-closed cho tới một đợt handoff/rotation được duyệt riêng hay không? Nếu yêu cầu mọi client cũ tiếp tục hoạt động ngay, prerequisite này vẫn BLOCKED. Không mặc định chấp nhận downtime, không đọc verifier, không rotate ngầm và không tạo lại ngoại lệ trust cho test-role để giữ test xanh.
