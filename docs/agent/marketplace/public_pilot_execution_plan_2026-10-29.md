# Từ bản local tới pilot — các việc còn lại và điều kiện nghiệm thu

**Cập nhật30/10:** [Hai trust methods đã đổi và fresh auth matrix đã chạy](scram_execution_2026-10-30.md), sau approval riêng. Mục1 bên dưới là kế hoạch lịch sử; không cần thực hiện lại Apply. Credential đúng của historical test role chưa kiểm chứng; các gate khác vẫn mở.

Ngày 29/10/2026. Đây là kế hoạch tiếp theo, không phải chứng nhận public. Đợt hiện tại chỉ cài ba bảng trên DB verification và khảo sát trust; không cài Development, deploy hoặc gửi mail/AI thật.

## 1. Ưu tiên ngay: đóng trust bằng thay đổi riêng

Đọc [khảo sát mới](postgresql_trust_inspection_2026-10-29.md). Có rule SCRAM riêng cho Development; socket/TCP trust chung vẫn có trong file view. Giữ peer-admin; đề xuất chỉ đổi method hai rule trust, không mở thêm địa chỉ. Cần duyệt exact file patch/backup/reload/rollback và fresh positive/negative authentication, sau khi inventory client. Không tự rotate test-role credential đang chưa xác minh. Nếu prerequisite không đạt, vẫn BLOCKED.

## 2. Chọn môi trường để cách ly parser thật

Cập nhật30/10: [validation parser đã được gia cố và có test](cv_parser_hardening_2026-10-30.md), gồm XML scan trước DOM và guard bắt buộc ở extractor; [acceptance isolation](parser_isolation_acceptance_plan_2026-10-30.md) vẫn chưa triển khai. Các giới hạn trong process không được coi là OS sandbox.

Hiện parser vẫn ở process API/worker, cùng quyền và khả năng truy cập secret. Text/node/depth/word limits và sửa allocation PDF giúp giảm work sau decode; không ngăn lỗi/hang/memory exhaustion trong library open/decode.

Trước implementation cần operator chốt host/runtime và phương án vận hành. Contract tối thiểu:

- Parser nhận stream/file tổng hợp hoặc bản sao có giới hạn, không nhận DB/provider/OAuth credentials, JWT key hoặc toàn bộ environment của API.
- Identity riêng ít quyền; chỉ đọc input được cấp, ghi output vào vùng tạm riêng, không truy cập CV khác; không network egress. Tách process đơn thuần chưa chứng minh các giới hạn này.
- CPU/RAM/PID/output/file-size giới hạn; deadline ngoài process, termination/descendant cleanup chỉ áp dụng process group do chính harness sở hữu và kiểm chứng. Không dùng broad kill/WSL shutdown.
- Protocol kết quả có version và allowlist fields; lỗi/cancel/overflow từ chối, không dùng output một phần như thành công. Quota concurrency/queue phải có giới hạn.
- Test bằng tài liệu tổng hợp: hợp lệ, hỏng, compressed/deep/empty-node, output flood, process crash/hang/cancel, mất response, attempt truy cập sentinel file ngoài vùng cấp và sentinel network đã kiểm soát. Không dùng CV thật hoặc probe Internet.

Chưa chọn implementation Windows restricted identity/container/Linux runtime, chưa cài công cụ hay sửa OS policy. Không tự gọi phương án đó đã “sandboxed”. Không đồng nhất với A03/B5 vốn có acceptance riêng.

## 3. Quota và AI: phần đã có, phần phải đóng

Đã nghiệm thu DB reservation cap7 bằng 8 connection; process nghiệm thu mới đọc lại counter và bị từ chối khi đầy/cap lệch. Handler fake kiểm tra số send, uncertain commit, cancellation và disposal. Đây là quota **số lượt giữ chỗ theo ngày UTC**, không phải tiền/token, không chứng minh quota phía provider dùng cùng ranh giới ngày.

Tính năng mặc định OFF. Startup từ chối cấu hình budget bật cùng Workers bật vì worker hiện có thể retry tới DLQ. Đây là rollout guard, **không phải backpressure đã hoàn thiện**. Trước bật tự động cần thiết kế/duyệt hành vi pause, resume, fairness và operator recovery mà không tiêu retry khi hết budget; xử lý trường hợp một operation đã gửi vài lượt rồi budget chặn lượt sau. Không tự tạo trạng thái queue hoặc bảng mới trong đợt này.

Global cap không thay per-actor/distributed login/registration/upload/concurrency admission; IP limiter vẫn process-local. Deployment cần xác định trusted proxies trước tin forwarded IP.

AI benchmark `quality_benchmark_001.json` mới có 8 ca. Chưa chạy model hoặc human review. Live smoke cũ không thay calibration. Source kiểm tra citation được cung cấp; nó không chứng minh mọi câu không có citation đều đúng. Embedding similarity có thể cao dù có phủ định/mâu thuẫn; không được đổi tên thành % đáp ứng.

Đợt AI riêng cần duyệt exact model/embedding IDs, tối đa request/cost, chỉ 8 fixture tổng hợp hoặc subset được chọn, không retry tự động, output storage/redaction và người review. Nếu mỗi case một profile + một CV embedding + một requirement embedding, 8 case đã cần tới 24 sends; **không nằm trong approval smoke 4 sends lịch sử**. Nếu tăng chunks/criteria phải tính lại trước gọi. Reviewer kiểm tra hallucination, negation, instruction injection, quote, missing evidence và personal attributes; lưu disagreement. Chưa đặt ngưỡng tuyển/loại hoặc tự quyết định tuyển.

## 4. Mail thật, secret custody và recovery

Mail fake hiện chỉ trong test assembly, không có endpoint đọc token cho client. Link/token không xuất ra report/TRX; chỉ digest được lưu DB. Production mail adapter vẫn unavailable và AccountActions mặc định OFF.

Mail thật cần thiết kế chống spam/timing enumeration và delivery outcome bất định. Nếu chọn durable mail outbox có token recoverable thì ciphertext/key custody phải được duyệt trước; không lưu plaintext link vào DB/log. Chưa có phê duyệt provider/OAuth/SMTP hoặc thêm bảng outbox.

Đã chặn publish Development/local config/key-file patterns bằng metadata project, không sửa nội dung config. **Chưa publish artifact, chưa scan base appsettings.json hoặc toàn bộ lịch sử Git**, không tuyên bố secret-free. Trước pilot phải build/package từ allowlist src API + frontend output đã review; không upload workspace/scratch/DB/CV dirs/tests/receipts. Chọn runtime identity, vault ownership, rotation/recovery, log/APM/body redaction và bảo vệ dump/debugger; không coi User Secrets/environment là zero-exposure trước host admin.

## 5. Backup/restore drill riêng trước dữ liệu thật

Backup đã tạo trong đợt này là **schema-only**, không phục hồi được CV/application data. Không dùng nó như bằng chứng DR.

Operator cần chọn RPO/RTO, backup retention, encrypted storage/key owner và target drill mới. Backup DB + blobs phải có manifest nhất quán (IDs/storage references/revisions), checksum và kiểm tra thiếu/thừa file. Full backup chứa password hashes/token digests/PII nên phải có quyền và custody riêng; không đưa key vào backup công khai.

Drill đầu tiên chỉ dùng fixtures tổng hợp, restore vào DB/directory mới có marker và tên được duyệt; không restore chồng Development hoặc reset DB hiện có. Xác minh quan hệ/FK, file bytes, quyền recruiter/candidate và consent. Trước reopen phải chứng minh JWT/reset-token cũ không sống lại từ snapshot; chưa có cơ chế session/token epoch phục hồi toàn cụm nên không tự cập nhật mọi user để giả định đã giải quyết. Mất key hoặc thiếu blobs là FAIL/BLOCKED, không “backup PASS” vì có file.

## 6. Deployment và điều kiện pilot

Chưa có domain/host/proxy/TLS/operational owner được chốt. Cần HTTPS, frontend/API same-origin hoặc CORS allowlist đã review, HSTS/TLS termination, header HTML, known hosts/proxies, storage không public, swagger/debug không public, least-privilege database/private networking, shared quota/admission, dependency advisories và alert/rollback.

Account rollout phải đồng bộ các instance; không để instance disabled bỏ qua pending state do instance enabled tạo. Cần cài/kiểm chứng schema trên target Development bằng approval riêng, trusted origin thực và mail adapter được duyệt. Tài khoản legacy chưa được tự coi verified; phải có kế hoạch product riêng cho pilot. Chưa triển khai xóa CV vì retention chưa chốt. n8n/OAuth/Gmail/Calendar và unknown provider side effects vẫn là gate riêng.

**Điểm dừng hiện tại:** đã có thêm bằng chứng local/synthetic và schema verification, chưa có cơ sở mở public. Bước hạ tầng tiếp theo là duyệt narrow HBA change; bước thiết kế tiếp theo là chọn deployment/parser boundary và recovery ownership.
