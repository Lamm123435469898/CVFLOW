# Parser isolation — điều kiện triển khai tiếp theo

Đây là thiết kế và acceptance checklist, **chưa implementation hoặc sandbox PASS**. Bản hardening [upload/parser](cv_parser_hardening_2026-10-30.md) vẫn ở trong process. Không dùng kế hoạch này làm quyền tự cài runtime hoặc thay OS policy.

## Boundary tối thiểu

1. API/worker giữ phần xác thực, Job/candidate ownership, consent, immutable file/hash và queue fencing. Parser chỉ đọc byte và trả text; không được quyết định tuyển, ghi DB hoặc gọi AI.
2. Parent cấp bản sao input5MiB tối đa; không chuyển arbitrary host path, connection string, JWT/provider/OAuth key hoặc toàn bộ environment. Protocol version cố định, length-prefixed bounded binary input; không shell command/caller-selected executable/arguments. Output UTF-8 strict, text60000units tối đa, response schema allowlist; reject trailing/unknown/malformed/multiple results. Never persist partial text as success.
3. Parser phải có identity và boundary ít quyền thực sự: chỉ input/output được cấp, không CV khác, DB/vault/log/private config; no network egress. Process con cùng ADMIN/app identity với environment scrubbed **không đủ** làm sandbox.
4. OS enforcement phải giới hạn CPU/RAM/PID/disk/output/concurrency và có deadline từ bên ngoài parser. Managed cancellation/text cap không thay hard limits. Không tự chọn con số memory/CPU rồi gọi đã được capacity-test.
5. Parent chỉ cleanup process tree do nó tạo và xác minh ownership độc lập. Timeout/cancel/crash của parent hoặc child phải có bằng chứng không để descendant; không dùng broad kill, WSL shutdown, backend kill hay unrelated process enumeration. Không kéo B5/A03 vào status PASS.
6. Input/temp artifact mới phải private, no reparse escape, bounded lifetime. Không xóa CV gốc hoặc dữ liệu khác; uncertain DB commit giữ compensation/reconciliation hiện có. Failure/cleanup uncertainty từ chối success và không tự gửi provider lại.

## Quyết định còn thiếu trước code vận hành

Operator cần xác định host pilot (OS/runtime thực tế), identity chạy API và parser, cơ chế enforce egress/filesystem/resources đã có, owner vận hành, cleanup/recovery behavior và rollout/rollback. Không đủ bằng chứng từ máy Windows development + WSL hiện tại để kết luận host production có container/job-object/cgroup policy phù hợp.

Sau khi biết host, chọn cơ chế chuẩn **đã hỗ trợ và có thể kiểm chứng** của host; không thêm supervisor/topology nếu một boundary đơn giản hơn có đủ ownership/cleanup proof. Nếu cơ chế có sẵn không tách quyền/filesystem/egress, giữ BLOCKED. Không thay bằng bypass flag hoặc caller-attested assessment.

## Acceptance cần thực thi riêng

| Nhóm | Ca cần chứng minh | Điều kiện đạt |
|---|---|---|
| Happy path | PDF/DOCX tổng hợp một/hai cột, bảng, stream input có giới hạn | Text/order đúng, không truncate, original bytes/hash giữ nguyên |
| Input | Header/length sai, truncated frame, >5MiB, trailing bytes, cancel giữa stream | Không chạy decode hoặc không nhận partial success; bounded cleanup |
| Output | Flood, invalidUTF8/JSON, >60000text, nhiều response hoặc fields lạ | Parent từ chối, không AI/persistence success |
| Parser | Hỏng/DTD/deep/nodes/ZIP budget; controlled crash/hang/allocation | OS limit thật, parent deadline thật, không ảnh hưởng API khác |
| Secret | Chỉ fake canary trong parent env và sentinel file ngoài vùng cấp | Parser không đọc được; không dùng secret thật để chứng minh |
| Filesystem | Own input/temp + sentinel ngoài boundary, reparse attempt trong fixture | Không đọc/ghi ngoài vùng, không xóa original/unrelated file |
| Egress | Endpoint sentinel trong test environment đã duyệt | OS boundary chặn; không dùng Internet probe hoặc chỉ dựa source review |
| Lifecycle | Cancel/timeout/parent-crash/child-crash/descendant attempt | Independently verified test-owned cleanup; uncertainty giữ BLOCKED |
| Concurrency | Nhiều actor/instances, queue đầy, budget denied | Admission/concurrency hữu hạn, không retry storm hoặc mất ownership |
| Recovery | Response mất sau decode, uncertain persist, explicit retry | Không claim exactly-once side effects, không xóa file tham chiếu |

Chạy các fault từng ca có deadline và quan sát độc lập, không flood/hang không giới hạn. File độc hại thực ngoài corpus được kiểm soát không nằm trong approval hiện tại. Một fake process sink chỉ chứng minh parent logic; không thay runtime isolation/egress/cleanup evidence.

## Approval boundary

- Source-only protocol/parent validation và offline synthetic harness có thể chuẩn bị theo scope tiếp theo sau khi host contract rõ; không bật đường thực thi chưa đủ boundary.
- Tạo identity/ACL/container/runtime, cài dependency, resource/egress policy, process-fault runtime tests và deployment cần operator duyệt exact target và thay đổi. Không thực hiện ở đợt này.
- Không đổi HBA, credentials, role/schema, networking WSL, n8n hoặc mail/AI thật như một phần “parser fix”. Không tạo/public deployment tự động.

Điểm dừng an toàn: giữ parser hiện tại được gắn nhãn **in-process validation only**, giữ public gate mở; bàn giao các test và thiết kế thay vì tuyên bố đã sandbox.
