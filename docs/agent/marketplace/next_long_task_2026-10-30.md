# Task dài đề xuất — ổn định recovery và rollout trước pilot

**Thời lượng dự kiến:6giờ, mở rộng2giờ nếu còn công việc độc lập có giá trị.** Đây là kế hoạch mới, không phải original TASK023F.3 phase mapping; audit này không thực thi implementation. Không hứa chạy đủ giờ/tiêu usage nếu hoàn thành sớm hoặc thiếu prerequisite.

Mục tiêu: tạo một milestone có thể review về account rollout, failed/interrupted processing, replay và frontend state. Giữ các public gates chưa đủ bằng chứng ở BLOCKED; không thêm tính năng ngoài core để che rủi ro vận hành.

## Lịch và đầu ra

| Gói | Dự kiến | Công việc và đầu ra | Điều kiện nghiệm thu |
|---|---|---|---|
| LT-01 — baseline/contract |30phút|Đọc [re-audit](readiness_reaudit_2026-10-30.md), freeze source/evidence baseline, enumerate pending flags/target prerequisites; chọn các mutation boundaries cần fault|Mỗi case có ownership/expected state/oracle, không chọn arbitrary DB hoặc global queue|
| LT-02 — account rollout và mail fake |60phút|Tái hiện mixed Enabled/Disabled login/bearer behavior bằng2host fixture chung state; delivery fail/cancel/late ack/replay; đề xuất fail-closed rollout contract và sửa phần source đã có contract rõ|Không legacy-auto-verify, token không log/persist plaintext, pending không được claim đã bảo vệ trên mọi instance khi flags lệch; schema-missing/disabled startup có verdict rõ|
| LT-03 — worker/quota recovery |90phút|Trace JD/Resume/Screening handling, cancellation/late result, stale claim và budget denial; bổ sung fake tests và phân biệt exhausted/uncertain/store-failed outcomes|Không actual provider sends sau denied/uncertain reservation, không ghi kết quả từ stale claim, không bỏ budget+workers startup guard; queue pause/resume policy chưa được duyệt chỉ làm proposal|
| LT-04 — fault matrix filesystem/DB |90phút|Các test-owned failure trước write/sau write/trước commit/sau actual commit; actual PG chỉ trên owned target nếu được duyệt; kiểm compensation/reconciliation|Fresh context quan sát state, không cleanup chồng pending Task, không xóa file có thể đã được commit reference, không tuyên bố server-crash/lost-packet từ interceptor|
| LT-05 — React error/recovery UX |60phút|Trạng thái quá hạn/không rõ kết quả/budget đầy/processing failed; stale response, đổi phiên/job/file, không tự resend mutations; diễn đạt tiếng Việt|Không mất phiên mới vì response cũ, không fabricated score hoặc hiển thị success sau unknown ack; browser synthetic theo contract|
| LT-06 — regression/bàn giao |30phút|Build/test tuần tự bằng tooling có sẵn; evidence inventory và báo cáo VN; diff nhỏ, backlog cập nhật theo target|PASS/FAIL/BLOCKED/SKIP đúng thực tế; giữ failure trước sửa; không cộng rerun/nested assertions thành tổng mới|

Các mốc thời gian là ước lượng. Nếu một gói cần quyết định mới về schema/queue/business policy, dừng đúng nhánh đó, ghi proposal và tiếp tục nhánh độc lập; không tự chọn chính sách để đạt lịch.

## Source scope dự kiến

- Existing account/session/auth services và tests: chỉ các boundary đã được contract hóa, giữ defaults/legacy policy.
- Existing worker error/recovery handlers, provider budget handler và tests: giữ routing/fencing, không thêm state/claim schema tự phát.
- Existing upload/storage/persistence compensation tests và helpers; không destructive reset helpers.
- `frontend/src/api.js`, account/recruiter/candidate error-state code và tests nếu có bug tái hiện hoặc contract UX rõ.
- Báo cáo mới dưới `docs/agent/marketplace/`; không overwrite historical receipts/B2–B5.

Không tạo microservice, broker, Redis cluster hoặc dependency mới để tiện. Không đưa protocol/process sandbox vào production chỉ để đánh dấu parser isolation hoàn thành. Các file sửa cụ thể phải xuất phát từ failing test/source evidence sau baseline.

## Quyết định không được tự suy diễn

1. Mixed rollout: luôn query state table chưa được cài có thể phá legacy; shared rollout policy có thể cần schema. Không tự thêm bảng/flip flag. Cần chốt rollout/migration contract trước khi sửa hành vi có ảnh hưởng legacy.
2. Worker budget: exhausted có được pause tới UTC day mới, ai resume, fairness, partial multi-send và unknown commit xử lý thế nào? Chưa có approved queue state/policy; không tự tạo retry loop hoặc fail/DLQ mọi job để “an toàn”. Có thể hoàn thiện classification/tests trước và giữ startup guard.
3. Parser OS boundary: cần biết host/runtime/identity và enforcement đang có. Không có target thì chỉ thiết kế/fixture; không claim sandbox. [Acceptance plan](parser_isolation_acceptance_plan_2026-10-30.md) giữ nguyên.
4. Data lifecycle: retention/withdrawal/erasure chưa chốt; không triển khai xóa CV tự động hoặc sửa dữ liệu user.

## Kiểm thử và hạ tầng được đề nghị cho lần chạy tới

- Đầu tiên offline suites với fake providers/mail, không network provider và không dùng CV thật. Dùng pwsh7 và các runner có sẵn; no-restore, không install/update.
- Khi tái sử dụng phạm vi PostgreSQL synthetic regression đã được duyệt: chỉ database `cvflow_verify_mp_cae2e0a47aa84e918782a13037d73883`, marker đã biết, app principal cvflow_dev_app,IPv4:55432; preflight fail thì STOP nhánh DB, không repair/start/relay/fallback5432. Không reset, mutate Development/historical cvflow_test, đọc user thật hoặc sửa grants/HBA/password. Không yêu cầu duyệt lại cùng thao tác trong cùng boundary đã có.
- AccountRuntime có first-run counter prerequisite theo ngày UTC. Receipt ngày trước không chứng minh row ngày mới tồn tại; không chạy mù rồi reset/seed counter để xanh. Nếu chưa có prerequisite, report BLOCKED cho case đó hoặc dùng suite/filter tách tên rõ và liệt kê test không chạy. Không silently loại test để giữ pass count.
- Chỉ đóng connection do test sở hữu hoặc inject lỗi vào test-owned provider boundary theo scope được duyệt. Không pg_terminate_backend, kill server, WSL shutdown, sửa relay/firewall hoặc crash process chưa có containment/cleanup plan.
- Browser chạy tuần tự, local isolated host/fixture sở hữu; không bật lại acceptance host5090 của người dùng hay broad background workers. Output chỉ categorical/IDs synthetic, không raw CV/token/password/config dump.

## Nhánh mở rộng2giờ nếu đủ prerequisite

Chọn tối đa một nhánh, không làm cả ba để lấp thời gian:

- **Host chưa chốt:** hoàn thiện parser protocol/security contract và negative fixture plan; không launch child hoặc thêm runtime adapter để gọi là sandbox. Bàn giao exact missing host evidence.
- **Host/identity/enforcement đã được duyệt riêng:** chuẩn bị implementation proposal nhỏ và offline parent/protocol tests; runtime sandbox proof vẫn cần approval/resource/cleanup boundary tương ứng.
- **Fault coverage đã đủ nhưng evidence rời rạc:** gom source/runtime/evidence matrix và deployment review checklist không secret values, sửa mâu thuẫn nhãn lịch sử ở docs; không package/publish/artifact scan ngoài scope.

## Approval và thông tin cần trước execution

Task này **chưa được thực thi** trong audit. Khi người dùng yêu cầu execution, tiếp tục quyền source fixes/offline tests/owned PostgreSQL-browser regression đã có trong đúng boundary, không hỏi lại cho cùng thao tác đã duyệt. Những thay đổi mới về policy/schema/identity/OS enforcement/target hoặc dịch vụ ngoài cần xác định và duyệt riêng. Không suy ra deployment hoặc dữ liệu thật từ quyền làm task dài.

Trước runtime parser isolation cần operator xác định **Windows hay Linux host/runtime, identity và nơi enforce filesystem/network/resources**. Trước live mail cần chọn provider/origin/custody và anti-abuse contract. Live AI cần exact model IDs/request cap/cost boundary + reviewer. Backup/restore cần target mới/RPO/RTO/custody. Đây là các task riêng, không tự thực hiện nếu chưa có thông tin/approval.

Không cần người dùng bật host hoặc dán key để làm nhánh offline. Giữ host đã dừng. Không gọi OAuth/Gmail/Calendar/n8n, không provisioning automation DB, không rotate credential, không deploy.

## Hoàn thành task nghĩa là gì

Một report tiếng Việt chỉ ra: bug đã tái hiện/sửa, files changed, exact fresh test results và receipts, cases chưa chạy, source-only design, remaining gates và action operator thật sự cần làm. Chỉ cập nhật trạng thái đúng scope; không “public-ready”, không phần trăm hoàn thành, không claim đã dùng hết6–8giờ.
