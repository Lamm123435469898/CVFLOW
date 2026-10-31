# PostgreSQL trust — cổng phê duyệt hạ tầng

**Cập nhật:** phê duyệt A (khảo sát) đã được người dùng cấp và thực hiện; xem [bằng chứng mới](postgresql_trust_inspection_2026-10-29.md). Các đoạn dưới là kế hoạch trước khảo sát. Chưa có phê duyệt B edit/reload/rollback/auth probes; trust vẫn chưa được đóng.

## Trạng thái hiện tại

**CHƯA ĐÓNG. Đã chuẩn bị bước điều tra và phương án; chưa có phê duyệt thay đổi HBA trong đợt này.** Không đọc HBA hiện hành, không gọi WSL, không đổi/reload HBA, không tạo/đổi role hoặc mật khẩu. Không dùng đăng nhập thành công để suy ra SCRAM.

Bằng chứng phải phân biệt:

| Nguồn | Phạm vi và giá trị |
|---|---|
| `task023f3_auth_remediation_execution_report.md` | Lịch sử: đã rollback vì credential test-role không qua được SCRAM. Không dùng credential đó như đã xác minh. |
| `marketplace/sprint02_result_2026-10-28.md` | Lịch sử mới hơn: Development cvflow_dev/cvflow_dev_app có cả đúng-password thành công và sai-password 28P01. Không chứng minh mọi database dùng role này đã bỏ trust. |
| `marketplace/sprint03_result_2026-10-28.md` | Lịch sử: credential sai vẫn được chấp nhận trên database verification khác. Có thể có rule hẹp theo database; nguyên nhân HBA hiện hành chưa xác lập. |
| Nghiệm thu 29/10 | Fresh: kết nối identity đúng trên target sở hữu `127.0.0.1:55432 / cvflow_verify_mp_cae2e0a47aa84e918782a13037d73883 / cvflow_dev_app`, PostgreSQL 16, comment/owner đúng. Không có probe password sai trong đợt này, nên phương thức xác thực vẫn UNVERIFIED. |
| Windows identity 29/10 | Fresh metadata: SID `S-1-5-21-1092538559-2466953273-3291896789-1002`, process 64-bit. Không còn suy luận rằng sandbox SID 1008 là blocker hiện tại. SID đúng không tự chứng minh helper provenance, WSL state hoặc quyền sửa HBA. |

## Phê duyệt A — chỉ kiểm tra hiện trạng

Đề nghị riêng: cho phép dùng WSL Ubuntu-24.04 đang có, OS postgres và peer-admin path để đọc metadata cấu hình/catalog, không application rows; không khởi động distribution/service đang dừng. Chỉ sau phê duyệt mới chọn executable/client hiện hữu và kiểm tra provenance/identity theo cơ chế được duyệt; không bỏ qua gate B5 hoặc dựng frame giả.

Metadata cần thu: server identity/system identifier/version/port; hba_file thực và includes/ordering/options/errors qua pg_hba_file_rules; owner/mode/reparse/symlink của đúng file; listener/socket binding; reload/config timestamps; roles LOGIN/superuser/expiry/membership; các client đã biết và nguồn credential theo tên. Không trả password, verifier, environment hoặc connection string. Không tự truy cập pg_authid; nếu thiếu bằng chứng khả năng SCRAM thì giữ UNVERIFIED và yêu cầu cơ chế kiểm tra riêng.

Kiểm tra đường recovery peer bằng metadata-only session phải được duyệt rõ. Mọi thao tác vào distro đều nằm ngoài source-only work đã thực hiện. Nếu distro dừng, đường admin không dùng được hoặc identity/provenance khác: dừng, không startup/repair ngầm.

## Phê duyệt B — bản diff thực tế, chưa thể chốt trước A

Chỉ tạo exact diff sau khi biết file và thứ tự hiệu lực mới nhất. Template điều kiện cho policy lịch sử:

```text
local all postgres peer
# Giữ các rule hẹp hợp lệ khác theo đúng thứ tự đã review.
local all all scram-sha-256
host all all 127.0.0.1/32 scram-sha-256
```

Không dùng template để ghi đè toàn file. Giữ các selector/rule deny/replication/TLS hợp lệ; rà includes, IPv6 và mọi đường loopback/relay có trust. Nếu có trust cho ::1 hoặc địa chỉ khác thì cần diff được duyệt riêng; không tự thêm allow mới. Rule SCRAM phải đứng trước mọi trust cùng selector; không append SCRAM sau trust. PostgreSQL dùng rule đầu tiên khớp và không fallback sau lỗi. [Tài liệu PostgreSQL 16](https://www.postgresql.org/docs/16/auth-pg-hba-conf.html).

TCP-only không đủ: Unix-socket trust vẫn cho phép chọn tên role. Peer postgres phải được giữ làm đường recovery. Mật khẩu thiếu hoặc không tương thích khiến password auth thất bại; verifier tồn tại cũng không chứng minh credential mà client đang giữ là đúng. [Password authentication PostgreSQL 16](https://www.postgresql.org/docs/16/auth-password.html).

Điều kiện trước edit: inventory tất cả client bị ảnh hưởng; credential hợp lệ của từng login cần tiếp tục hoạt động; ít nhất một peer-admin session/recovery độc lập đã kiểm chứng; backup exact bytes/owner/mode ngoài include path; không có người sửa file đồng thời; cửa sổ reload và điều kiện rollback được operator chấp nhận. Không mở ngoại lệ trust để làm test xanh. Nếu cần rotate riêng test-role: quay về handoff đã review và xin phép rotation riêng, không đưa mật khẩu vào SQL argv/terminal.

## Quy trình tương lai được đề nghị

1. A hoàn tất và review exact diff. So khớp lại nguồn trước sửa; tạo backup chỉ đúng file, quyền riêng, ghi digest của HBA không chứa secret. Không backup credential file vào report.
2. Apply chỉ diff được duyệt; kiểm tra parser metadata toàn include chain. Nếu sai, không reload. Không restart server, không đổi listener/relay/firewall.
3. Reload qua peer session; reload acknowledgement chưa đủ chứng minh xác thực có hiệu lực.
4. Kết nối mới không pool, host/port/db/user cố định: credential đúng phải qua trên TCP và socket theo topology được duyệt. Kiểm tra đúng server/database/role; chỉ metadata.
5. Thiếu password và password tổng hợp sai phải bị lỗi xác thực cho role app trên **cả cvflow_dev và verification target**, và test-role/database riêng nếu có trong scope. Không dùng .pgpass/service fallback, không thử nhiều secret, không prompt. Connection refused/timeout là BLOCKED, không phải PASS.
6. Peer postgres vẫn qua; OS user thường không được mạo danh postgres trên socket; TCP postgres không-password phải bị từ chối. Không cần tạo password superuser. Mọi tài khoản/admin transport khác phải được inventory thay vì suy diễn.
7. Chỉ sau positive/negative acceptance mới chạy regression ghi database tổng hợp; giữ workers/provider/n8n tắt và không reset dữ liệu cũ.
8. Dừng ngay nếu legitimate client hỏng, mất recovery, parse mismatch hoặc commit/reload không rõ. Chỉ rollback exact backup nếu current file vẫn đúng candidate của chính phiên này; không ghi đè thay đổi đồng thời. Rollback/reload cần nằm trong B được duyệt. Khôi phục trust là khôi phục tương thích, **không phải hoàn tất bảo mật**.

HBA rollback không hoàn tác password rotation hoặc SQL grants. Host administrator/OS postgres vẫn là trusted boundary. SCRAM không thay thế review TLS/certificate, SQL privileges hoặc việc relay che địa chỉ gốc.

## Yêu cầu phê duyệt cụ thể

- **A trước:** chỉ WSL/admin metadata và kiểm tra peer recovery, không startup/edit/reload/SQL ghi hay auth probing.
- **B sau A:** exact HBA diff + backup + reload + rollback + matrix fresh positive/negative; ghi rõ cluster/file/client và interruption window.
- **C riêng nếu cần:** dedicated-role credential rotation và private handoff. Chưa được bao gồm trong A/B.
- Không coi việc người dùng chọn thời hạn token email là phê duyệt hạ tầng.

**Verdict: READY FOR READ-ONLY INFRASTRUCTURE INSPECTION APPROVAL; HBA REMEDIATION AND SCRAM ACCEPTANCE NOT EXECUTED.**
