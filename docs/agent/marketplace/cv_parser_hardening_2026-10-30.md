# Rà soát upload và parser CV — kết quả thực thi

Ngày30/10/2026. Phạm vi được duyệt: rà source, sửa lỗi có bằng chứng, synthetic file tests và hồi quy; giữ main host5090 tắt, không provider/mail thật hay thay đổi hạ tầng. Mốc hai tiếng là kế hoạch, không phải thời lượng được khẳng định đã thực hiện.

## Kết quả chính

1. DOCX ZIP trước đây chỉ kiểm tra metadata. Archive giả length hoặc CRC có thể được lớp upload chấp nhận. Nay đọc từng entry qua buffer giới hạn, kiểm tra tổng/entry byte count và CRC; không extract entry ra filesystem hoặc giữ toàn bộ expanded payload trong memory.
2. Extractor direct/worker trước đây không kiểm tra lại giới hạn upload; DOCX cũ >5MB vẫn trả text. Nay cả PDF/DOCX public extractor entry points bắt buộc dùng cùng guard5MB/container trước decode, không có caller-provided bypass flag.
3. DOCX XML được scan trước OpenXML DOM: DTD prohibit, XmlResolver=null, cap20.971.520ký tự, node/depth budget50000/128 gộp qua các XML/.rels parts. OpenSettings.MaxCharactersInPart cũng đặt20.971.520ký tự; đây là đơn vị ký tự, khác expanded archive cap20MiB byte. Phần XML nằm ngoài main document vẫn được kiểm tra.
4. PDF có header đúng nhưng cấu trúc hỏng trước đây trả500 qua candidate-check HTTP. Nay PdfPig format exception được chuẩn hóa thành InvalidDataException; endpoint trả422 chung, không echo input/stack hay điểm giả.
5. Local storage từ chối path syntax/ADS/device-name/trailing-dot-space key trước read/delete; extension không còn được biến đổi từ đường dẫn nguy hiểm thành suffix. Key sinh mới vẫn GUID + extension chuẩn hóa. Prefix comparison dùng đúng Windows/non-Windows case semantics.
6. Đã tái hiện cancellation đến sau copy thành công nhưng SaveFile vẫn trả success. Nay kiểm tra lại token sau copy và sau disposal trong try/cleanup scope: không trả key cho persistence, chỉ dọn generated file của lượt save; sentinel khác giữ nguyên. Không xóa file sau uncertain database commit.

Đây là gia cố validation trong process, **chưa phải parser sandbox hoặc public acceptance**.

## Đường gọi và quyền truy cập đã đọc

- Recruiter: `ResumesController` yêu cầu Recruiter/Admin; `UploadResumeService` gọi RequireJobAccess trước đọc file, tối đa10file và5MB/file; guard trước save rồi persistence/queue. Known pre-write rejection mới được xóa owned file; uncertain commit giữ file, không đổi compensation model.
- Candidate: `MarketplaceService.CheckAsync` kiểm tra Candidate identity, provider consent, public Job và feature flag; cooperative budget60s; guard → real extractor → evaluator → file/storage/persistence. Không đổi consent/ownership/scoring business rules.
- Worker: chỉ claim ProcessResume+Resume; `ResumeProcessingWorker` mở stored stream rồi gọi extractor. Validation mới nằm trong extractor nên bao phủ file cũ/direct invocation. Không đổi broad worker polling, claim/recovery hoặc chạy queue thật trong offline suites.
- Download: controller role → `RecruiterWorkspaceService.RequireJobAccessAsync` → store SQL lọc đồng thời JobId/ResumeId → OpenRead. Attachment, no-store/private, nosniff, không expose physical path/storage URL. Các HTTP creator/cross-job regression hiện có nằm trong API subset. Đây không phải full BOLA re-audit mọi endpoint.

## ZIP: bằng chứng và giới hạn quan trọng

Fixture tạo ZIP nhỏ, payload toàn byte tổng hợp (32KiB hoặc20MiB+8KiB), sửa local/central declared length thành1. Guard cũ nhận file; hai test red đã tái hiện. Bản sửa chỉ byte-count ban đầu vẫn không từ chối: runtime có thể giới hạn decoded view theo declared length. Vì vậy không được gọi byte counting là bằng chứng loại mọi forged-length/ZIP bomb.

Đã thêm ZIP IEEE CRC-32 streaming, so với entry.Crc32. Vector độc lập `123456789` → `CBF43926`, empty entry, archive-byte preservation và CRC mismatch có test. CRC không phải chữ ký/hash chống attacker: attacker có thể thay cả dữ liệu và CRC; không chứng minh không còn hidden compressed data, malware hoặc polyglot. Không viết custom ZIP parser/Deflate decoder để giả định đã đóng mọi khác biệt giữa decoder. Input/expanded/entry/node/text caps là defense in depth; cần OS isolation trước dữ liệu không tin cậy ở public.

Giữ giới hạn đã có:5MiB upload,20MiB expanded,1000ZIP entries,60000text,50000nodes,depth128,20000PDF words/page. Không truncate để giả thành công. XML preflight nay tính cả metadata/custom parts, có thể từ chối document phức tạp trước đây chỉ traversal body chưa đếm; không sửa file CV gốc hoặc migrate dữ liệu.

## Source thay đổi

- `src/CVFlow.Application/Marketplace/CvUploadGuard.cs`: cancellation ở ranh giới, expanded constants, decoded count + CRC.
- `src/CVFlow.Infrastructure/Resumes/ParserBudget.cs`: shared mandatory input guard, lỗi container chung.
- `src/CVFlow.Infrastructure/Resumes/DocxResumeTextExtractor.cs`: input guard, XML preflight và OpenXML character cap.
- `src/CVFlow.Infrastructure/Resumes/PdfResumeTextExtractor.cs`: input guard/bounded seekable copy và sanitized known format error.
- `src/CVFlow.Infrastructure/Storage/LocalFileStorage.cs`: reject unsafe extension/key before normalization/IO, OS-aware path comparison. Không đổi storage root/configuration/ACL.
- `tests/CVFlow.Application.Tests/Marketplace/CvContainerSafetyTests.cs`: forged length/CRC, known CRC vector và empty entry.
- `tests/CVFlow.Infrastructure.Tests/Resumes/ResumeInputBoundaryTests.cs`: oversized legacy DOCX, nonseekablePDF/DOCX, wrong signature, XMLDTD/depth/nodes/malformed.
- `tests/CVFlow.Infrastructure.Tests/Storage/LocalFileStorageTests.cs`: bad key/extension, compatibility round-trip.
- `tests/CVFlow.Api.Tests/Marketplace/CvParserHttpSafetyTests.cs`: real guard/parser qua HTTP, fake DB/identity metadata/provider/storage; check400/422, no-store, không ghi/gửi hoặc fabricate score.

Tài liệu tạo/cập nhật: report này, `parser_isolation_acceptance_plan_2026-10-30.md`, `api_contract.md`, `completion_backlog_2026-10-28.md`, `public_pilot_execution_plan_2026-10-29.md`. Không sửa historical B2/B3/B4/B5 evidence hoặc agent learnings.

Không thêm dependency, endpoint, schema, role hoặc quy tắc tuyển dụng. Storage lexical contract giữ flat keys do adapter sinh; legacy nested/path-like key nếu tồn tại sẽ bị từ chối, chưa đọc production data để inventory. Không tự rewrite legacy keys.

## Evidence thực thi

| Lượt | Kết quả | Receipt dưới scratch/account-release-acceptance/evidence/ |
|---|---|---|
| ZIP red trên guard cũ |266PASS/2FAIL/0SKIP|application-20261030T015524909.trx|
| Chỉ đếm decoded bytes, chưa đủ |266PASS/2FAIL/0SKIP|application-20261030T015626299.trx|
| Guard + CRC + boundary fixtures |270PASS/0FAIL/0SKIP|application-20261030T020035069.trx|
| Direct extractor red |129PASS/3FAIL/0SKIP|infrastructure-20261030T015901810.trx|
| Input/XML guards green |136PASS/0FAIL/0SKIP|infrastructure-20261030T020145650.trx|
| Storage negative + roundtrip red |138PASS/11FAIL/0SKIP|infrastructure-20261030T020428956.trx|
| Storage + parser green cuối |149PASS/0FAIL/0SKIP|infrastructure-20261030T020726000.trx|
| HTTP PDF red |295PASS/1FAIL/0SKIP|api-20261030T020609936.trx|
| HTTP + API subset cuối |296PASS/0FAIL/0SKIP|api-20261030T020915874.trx|
| Storage cancel-after-copy red |149PASS/1FAIL/0SKIP|infrastructure-20261030T021549660.trx|
| Storage cancel-after-copy green, Infrastructure cuối |150PASS/0FAIL/0SKIP|infrastructure-20261030T021736062.trx|

Trong11storage failures,9 là negative behavior mới, **2 là lỗi fixture** giữ read handle trong lúc xóa trên Windows. Đã đóng handle trước delete; không thay FileShare để test xanh. Device-name cases vốn đã bị OS từ chối ở lượt cũ, không tính chúng là hai exploit mới. Direct wrong-signature lỗi khác type được chuẩn hóa, không coi đó là bằng chứng file đã được khai thác.

Core25PASS/0FAIL/0SKIP trước bổ sung cancellation race storage: `scratch/core-db-acceptance-evidence/core-db-20261030T021229125.trx`, runner exit0; actual PostgreSQL/HTTP/browser trên owned synthetic database `cvflow_verify_mp_cae2e0a47aa84e918782a13037d73883`, app principal cvflow_dev_app,IPv4:55432. Không reset/provision, không chạy broad worker hoặc counter first-run. Wrapper dùng cơ chế credential private đã được duyệt trước để nối đúng target, không in/persist credential value trong report. Offline suites dùng dummy DB/test JWT/fake providers, không kết nối DB; bootstrap .NET vẫn theo configuration loaders có sẵn, không tuyên bố zero secret-file access. Audit không dump cấu hình/secret stores hoặc mở CV thật.

Lượt Core cuối sau cancellation storage:25PASS/0FAIL/0SKIP, `scratch/core-db-acceptance-evidence/core-db-20261030T021953199.trx`, runner exit0. Source hiện tại đã build/chạy trong lượt này. Application270,Infrastructure150,API296,Core25 đều0FAIL/0SKIP ở lượt cuối mỗi suite. API296 chạy trước sửa cancellation storage cuối; ca race được kiểm tra trực tiếp ở Infrastructure150 và normal end-to-end bằng Core cuối. Không cộng rerun, nested browser hoặc số assert thành tổng giả. Synthetic inputs dựng trong memory/private disposable directories. Không claim đã chạy full Infrastructure/PostgreSQL suite hoặc public security acceptance. Không có test còn chạy nền khi chốt report.

## Những gì chưa được giải quyết

- Parser vẫn chạy cùng identity/process API hoặc worker; không có hard CPU/RAM/PID/egress boundary. XML/PDF open/decode và synchronous IO vẫn có khoảng không ngắt được bằng cancellation. `Task.WaitAsync` không được dùng để bỏ mặc task rồi cleanup chồng.
- Không chống mọi PDF decompression/parser bug, không antivirus, OCR hay proof no-network bằng packet capture. DTD fixture chỉ là internal entity tổng hợp, không gọi URL/file thật. XML resolver-null/prohibit là source + negative parser evidence, không phải kiểm thử egress toàn process.
- LocalFileStorage lexical containment không ngăn symlink/junction/root replacement race. Không tạo junction, đổi ACL hoặc claim filesystem jail. Trên Windows đã chạy tests; Linux case-sensitive comparison mới có source evidence, chưa Linux runtime verification.
- Không có malware analysis, dependency advisory scan, load/soak test hay hard resource-exhaustion test. Không chạy corpus độc hại ngoài kiểm soát hoặc giữ process chết để tạo false PASS.
- PDF chưa có page-count cap riêng; nhiều trang trống vẫn có thể tốn work dù ít text. Header/input/text caps không chứng minh chi phí decode hữu hạn theo thời gian; cần capacity tests/OS enforcement của host thật.
- Candidate hiện validate rồi extractor validate lại: thêm bounded copy/ZIP scan; chưa benchmark concurrency/memory. Không nhận trusted-validation boolean để bỏ qua guard.

Xem kế hoạch [parser isolation acceptance](parser_isolation_acceptance_plan_2026-10-30.md). Chưa chốt host/identity/OS enforcement nên không tự triển khai sandbox, cài runtime hoặc thay policy. Retention vẫn chưa chốt: không có xóa CV thật/tự động. SCRAM giữ nguyên; credential test role cũ vẫn UNVERIFIED.

AGENT LEARNINGS APPLIED: LEARN-001 — tách source/build/runtime và ghi red; LEARN-002 — không normalize trước reject path, negative test thực thi; LEARN-004 — dùng Xunit/BCL/dependencies đang có; LEARN-005 — xác nhận worker routing và không claim broad queue; LEARN-006 — test có Arrange/Act/Assert, phân biệt fixture fault với product fault. NEW LEARNING CANDIDATES: ZIP decoded stream có thể theo declared length, byte-count đơn lẻ không chứng minh full compressed payload; fixture Windows phải đóng handle trước delete. Không sửa AGENT_LEARNINGS.md.
