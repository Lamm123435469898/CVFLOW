# Cài n8n local và profile riêng — 30/10/2026

**Cập nhật mới hơn:** operator đã dọn C (đầu lượt tiếp theo khoảng10,3GiB trống). Các lượt retry, source và evidence mới được ghi tại `n8n_automation_execution_2026-10-30.md`. Phần discovery và receipt dưới đây giữ lại theo thời điểm cũ, không phải dung lượng hiện tại.

Authorization: người dùng duyệt cài n8n local và kho trạng thái automation riêng. Không bao gồm Gmail/Calendar thật, OAuth, credential cũ hoặc thay schema ứng dụng.

## Discovery

- PATH không có n8n/docker. Node project hiện tại D:\node.exe phiên bản22.17.0.
- Có thư mục D:\n8n-data\.n8n chứa database.sqlite/config và journal. Chỉ xem filename/metadata, không mở file/config/credentials, không khởi động runtime trên dữ liệu cũ, không migrate/copy/xóa.
- DockerDesktop folder chỉ tìm thấy dấu vết tmp-delete tại đường dẫn được kiểm tra; chưa có executable dùng được trong các vị trí đã rà. Không claim đã tìm mọi nơi trên máy.
- C chỉ còn khoảng6–9MB: npm metadata lần đầu thất bại ENOSPC. Không tự dọn ổC. D còn khoảng91GB. Các download/cache/profile/temp mới đặt D; OS vẫn có thể ghi C, không bảo đảm zero C writes.
- Quan sát sau đó C khoảng28–31MiB; đã hỏi operator tự dọn để có3–5GB. Launcher chặn initialization/import/start nếuC<1GB (guard thận trọng của task, không phải minimum chính thức củan8n). Chưa tự xóa file/cache hoặc khởi chạy server khi thiếu điều kiện này.
- npm stable metadata tại registry.npmjs.org: n8n2.45.6 yêu cầuNode>=24.0.0. Không thay Node chung; tải Node24.22.2portable từnodejs.org về.local/n8n-install, kiểmSHA256theoSHASUMS256.txtquaHTTPS. Đây không phải kiểm chữ ký release độc lập.

## File/path mới

- tools/n8n/install-local.ps1: cài version cố định vào.local/n8n-runtime; child env allowlist; npmconfig/cache/temp trênD, không globalinstall hay updateNodeproject.
- tools/n8n/local-runtime.ps1: Version/Start/ImportFake/List trên profile mới.local/n8n-profile; loopback127.0.0.1:5678, không tunnel. Chỉ DACL profile mới (owner/SYSTEM/Administrators), không thay ACLđịa điểm khác. Environment access trongCode giữ chặn, không hạ để chạy workflow cũ.
- .local/n8n-profile/.n8n/database.sqlite: chỉ khi n8ninit thành công; là storage n8n, **không tự động trở thành durable dedupe ledger cho outbound effects**.

## Ranh giới

Install/import/UIready, workflowexecution, durableeventacceptance, providerdelivery là các mốc khác nhau. Chưa có bằng chứng thì không gộp thành automation hoàn tất.

Fake invitation/confirmation exports hiệnactive=false. Booking workflow tham chiếu synthetic envsecret; launcher giữN8N_BLOCK_ENV_ACCESS_IN_NODE=true, nên chưa claim workflowbooking chạy được trongruntime. Cần sửa contract secret handoff phù hợp runtime tách biệt và kiểm thử trước khi activation. Không đọc realvault để làm nó xanh.

## Nguồn chính thức

- https://docs.n8n.io/hosting/installation/npm/ — npm installation (cảnh báo deprecated từ3.0); cài version đượcpin theo registry thực tế.
- https://docs.n8n.io/hosting/cli-commands/ — import/list/execute/publish; không dùngbulkpublish.
- https://docs.n8n.io/hosting/configuration/environment-variables/deployment/ — profile/listener/deployment.

## Learnings

LEARN-001/002/006: chưa có runtimeproof không reportPASS. LEARN-003: môi trườngdiskfull/chọnworkspace-local; không xóa usercache. Không sửaAGENT_LEARNINGS tự động.

## Kết quả thực thi

**INSTALL BLOCKED / runtime NOT VERIFIED.** npm2.45.6install chưa hoàn tất sau hơn20phút; cóERESOLVE/deprecationwarnings, chưa cóexitthànhcông hay package.jsonn8n tại thời điểm kiểm. Đã yêu cầu dừng riêng tiến trình npmownedPID3440, kiểm cảexecutablepath vàStartTime11:12trước termination; không stopservice/appcủangườidùng. Chờ receipt xác nhận bên dưới; không tuyên bố cleanuninstall. Filespartial giữ nguyên. Futureinstaller có15phútdeadline và guardC>=1GB; không tự retry hay downgrade/bypasspeerdependencies.

PortableNode24.22.2đã tải/giảinén và kiểm checksum, đã thực thi4SQLite tests thànhcông. n8nVersion/ImportFake/List/Start **chưa thực thi**, profileSQLite n8n chưa được xác nhận tạo. DACLlauncher chỉ mới source/syntaxreview, chưa runtimeverified. CLI import/execute chưa được kiểm tương thíchversion; đừng chạy liên tiếp nếuprerequisitefail.

Operatoraction: tự dọn/chuyển file cá nhân đểC có3–5GBtrống; không gửi secrets. Sau đó có thể tiếp tục install theo approvalhiệnhữu, không cần duyệtlại cùngscope. Giữ nguyênD:\n8n-data; chưa truy cập realcredential/oldvault. Không gọi provider, không PostgreSQL/WSL/HBA/schema ứng dụng.

Stopreceipt: `STOPPED_ONLY_OWNED_NPM_INSTALL_AFTER_20_MINUTES`exit0; independentprocessmetadataPID3440absent. C ởlượtcuối28MiB,D86255MiB. Wrapperterminal đã hoàn tất: `N8N_LOCAL_INSTALL_EXIT=-1`, shell exit1; không coi đó là installsuccess. HaiPowerShellfilesparsePASS sauedit. ActualtestcountSQLite4PASS/0FAIL; n8nruntimecasesNOTEXECUTED/BLOCKED, không cộng làPASS.

Kho fixture riêng: `.local/automation-state/synthetic-ledger.sqlite`, Node24built-inSQLite, WAL+synchronousFULL, transactionBEGIN IMMEDIATE, uniqueevent/effectkeys. Chỉ nhận syntheticOnly và invitationhostexample.invalid; không lưu invitationtoken, không external effects. **4PASS/0FAIL** kiểm reopen/replay, changedtokenidentity, conflict,2connections và rejectionnon-synthetic. Hai connection chạy tuần tự, không phải stressconcurrency/crashproof. Chưa nối n8n hoặc production ingress; không đóng durableproductiondedupe. Initialization trảevents0/effects0. Module/test: `tools/n8n/synthetic-ledger.cjs`, `synthetic-ledger.test.cjs`; test files được giữ lại dưới.local/n8n-temp.
