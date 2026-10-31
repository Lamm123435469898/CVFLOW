# CVFLOW — OFFICIAL PRODUCT REQUIREMENTS DOCUMENT (PRD)

---

## 1\. EXECUTIVE SUMMARY &amp; VISION

### 1.1 Product Overview

**CVFlow** là nền tảng hỗ trợ nhà tuyển dụng quản lý và xét duyệt hồ sơ ứng viên bằng cách kết hợp **AI-powered CV screening** và **workflow automation**. Hệ thống đồng hành cùng Recruiter xuyên suốt quy trình: từ tạo vị trí tuyển dụng, phân tích Job Description (JD), tiếp nhận và chuẩn hóa CV, đối chiếu ứng viên với yêu cầu tuyển dụng, đến shortlist và sắp xếp phỏng vấn. Bằng cách chuyển đổi dữ liệu không cấu trúc trong JD và CV thành thông tin có cấu trúc, CVFlow giúp việc tìm kiếm, so sánh và đánh giá ứng viên trở nên chính xác và hiệu quả. Các tác vụ lặp lại sau khi có quyết định của Recruiter (gửi thư mời, tạo lịch phỏng vấn) sẽ được tự động hóa qua workflow integration.

### 1.2 Product Vision

Tầm nhìn của CVFlow là giúp Recruiter xử lý và xét duyệt CV nhanh hơn, có cơ sở hơn và giảm thiểu các công việc mang tính thủ công lặp lại. CVFlow **không hướng đến việc thay thế Recruiter**; hệ thống đóng vai trò là công cụ hỗ trợ phân tích, đề xuất và tự động hóa, trong khi Recruiter luôn giữ **quyền quyết định cuối cùng**.

### 1.3 Core Value Proposition

CVFlow mang lại 3 giá trị cốt lõi:

1. **Reduce Manual Screening**: Tự động trích xuất và chuẩn hóa thông tin từ JD và CV, giảm thời gian đọc hồ sơ thủ công.
2. **Evidence-based Candidate Screening**: Đối chiếu và xếp hạng ứng viên dựa trên yêu cầu JD, cung cấp minh chứng cụ thể (Matched Requirements, Missing Requirements, Relevant Experience) để Recruiter kiểm tra.
3. **Automate Repetitive Recruitment Tasks**: Tự động hóa gửi email phỏng vấn và tạo lịch Google Calendar ngay sau khi Recruiter phê duyệt.

---

## 2\. PRODUCT PRINCIPLES

### 2.1 Triết lý "AI assists, Recruiter decides"

CVFlow vận hành theo nguyên tắc tối cao: **AI assists, Recruiter decides**. AI chịu trách nhiệm phân tích, đối chiếu, đề xuất, xếp hạng và trích xuất minh chứng, nhưng **tuyệt đối không tự động đưa ra quyết định tuyển dụng** (không tự động Shortlist, Hold, hay Reject).

### 2.2 Nguyên tắc Human-in-the-Loop

Mọi luồng công việc quan trọng đều phải trải qua chuỗi: $$\\text{AI Analysis} \\rightarrow \\text{AI Recommendation} \\rightarrow \\text{Recruiter Review} \\rightarrow \\text{Recruiter Decision} \\rightarrow \\text{Approved Action} \\rightarrow \\text{Automation}$$ Mọi tác vụ tự động hóa bên ngoài (Email/Calendar) chỉ được kích hoạt sau khi có sự phê duyệt chính thức từ Recruiter.

---

## 3\. TARGET USERS &amp; PERSONAS

* **Primary User (Recruiter / Talent Acquisition Specialist - P0)**: Người dùng trung tâm quản lý vị trí tuyển dụng, tiêu chí, tiếp nhận CV, đánh giá ứng viên, ra quyết định Shortlist/Reject và quản lý lịch phỏng vấn.
* **Secondary User (Hiring Manager - P1)**: Tham gia đánh giá hoặc xem xét ứng viên ở các bước nâng cao.
* **External Participant (Candidate - P1)**: Tương tác gián tiếp với hệ thống thông qua việc nhận thư mời phỏng vấn, xem khung giờ và chọn lịch phỏng vấn khả dụng.

---

## 4\. PRODUCT SCOPE &amp; MVP STRATEGY

### 4.1 In-Scope for MVP

* **Job Management**: Tạo Job, cập nhật, đóng Job, AI phân tích JD thành tiêu chí có cấu trúc.
* **CV Ingestion &amp; Parsing**: Upload tệp CV (PDF/DOCX), kiểm tra hợp lệ, lưu CV gốc bất biến, AI bóc tách thông tin ứng viên cấu trúc.
* **Candidate Screening &amp; Ranking**: Lọc tiêu chí cứng (Hard Filter), đối chiếu ngữ nghĩa (Semantic Matching qua `pgvector`), tính điểm Match Score, xếp hạng ứng viên, trích xuất minh chứng (Evidence) và cảnh báo thiếu sót (Gaps).
* **Recruiter Review &amp; Copilot**: Xem chi tiết hồ sơ, so sánh ứng viên, tương tác qua Recruiter Copilot (RAG Read-Only) để truy vấn thông tin ứng viên.
* **Interview &amp; Automation**: Recruiter cấu hình slot phỏng vấn, phê duyệt thư mời $\\rightarrow$ n8n gửi Gmail $\\rightarrow$ Candidate chọn Slot $\\rightarrow$ n8n tạo sự kiện Google Calendar $\\rightarrow$ gửi email xác nhận.

### 4.2 Out-of-Scope for MVP

* AI Interview Bot, Voice Bot, AI tự động phỏng vấn hoặc tự quyết định tuyển dụng.
* Hệ thống hạ tầng cồng kềnh: Kafka, RabbitMQ, Microservices, Multi-tenancy, Redis Cluster.
* AWS S3, ClamAV, Compliance Subsystem phức tạp, hay Right-to-Erasure Saga.

### 4.3 MVP Feature Priority Matrix

* **P0 — Core Product**: Job Management, AI JD Analysis, CV Management, AI CV Parsing, Hard Filtering, Semantic Matching, Ranking, Evidence, Recruiter Decision (Shortlist/Hold/Reject).
* **P1 — AI &amp; Automation**: Recruiter Copilot, Interview Management, n8n Integration, Gmail API, Google Calendar API.
* **P2 — Supporting Features**: Automation Logs, Advanced Search/Filtering, Candidate Comparison, Retry Management.

---

## 5\. FEATURE &amp; USE CASE BREAKDOWN (EPIC-01 TO EPIC-08)

### EPIC-01: Authentication &amp; Access Control

* **`UC-AUTH-01` — Login (P0)**: Recruiter đăng nhập bằng Email/Password, hệ thống kiểm tra mật khẩu và trạng thái tài khoản để cấp JWT Access Token.
* **`UC-AUTH-02` — Access Protected Resource (P0)**: Kiểm tra JWT token đối với các yêu cầu truy cập tài nguyên bảo vệ.
* **`UC-AUTH-03` — Enforce Role Permission (P0)**: Phân quyền Server-side dựa trên vai trò (Recruiter / Admin).

### EPIC-02: Job Management

* **`UC-JOB-01` — Create Job (P0)**: Recruiter tạo vị trí tuyển dụng mới và nhập Job Description (JD) thô; khởi tạo trạng thái `Draft`.
* **`UC-JOB-02` — View Job (P0)**: Xem chi tiết vị trí tuyển dụng, tiêu chí, trạng thái và tiến độ sàng lọc.
* **`UC-JOB-03` — Update Job (P0)**: Sửa thông tin tuyển dụng (Job ở trạng thái `Closed` không nhận thêm CV/screening mới).
* **`UC-JOB-04` — Analyze Job Description (P0)**: AI phân tích JD tự động để bóc tách thành các tiêu chí bắt buộc (Must-have) và ưu tiên (Nice-to-have) ở dạng `isConfirmed = false`.
* **`UC-JOB-05` — Review Extracted Requirements (P0)**: Recruiter xem xét bộ tiêu chí AI đề xuất trước khi áp dụng.
* **`UC-JOB-06` — Edit Requirements (P0)**: Recruiter điều chỉnh, thêm/bớt hoặc đánh dấu tiêu chí cứng (Hard Filter); dữ liệu đính chính này có độ tin cậy cao hơn AI.
* **`UC-JOB-07` — Change Job Status (P0)**: Chuyển đổi trạng thái vị trí tuyển dụng (`Draft` $\\rightarrow$ `Open` $\\rightarrow$ `Screening` $\\rightarrow$ `Closed`).

### EPIC-03: CV &amp; Candidate Management

* **`UC-CV-01` — Upload CV (P0)**: Recruiter tải lên một hoặc nhiều CV (PDF/DOCX) cho một Job.
* **`UC-CV-02` — Validate CV File (P0)**: Kiểm tra định dạng, dung lượng, tính toàn vẹn và tính toán SHA-256 Hash để phát hiện trùng lặp.
* **`UC-CV-03` — Process CV (P0)**: Tiến trình ngầm bóc tách văn bản, trích xuất dữ liệu cấu trúc và tạo vector embeddings (`pgvector`).
* **`UC-CV-04` — Extract Candidate Information (P0)**: AI trích xuất Hồ sơ Ứng viên cấu trúc (Họ tên, Email, Phone, Học vấn, Kinh nghiệm, Kỹ năng).
* **`UC-CV-05` — Store Original CV (P0)**: Lưu trữ và bảo toàn tệp CV gốc bất biến phục vụ đối chiếu.
* **`UC-CV-06` — View Candidate Profile (P0)**: Xem hồ sơ ứng viên cấu trúc kèm bản xem trước CV gốc.
* **`UC-CV-07` — Update Candidate Information (P0)**: Recruiter đính chính thông tin bóc tách sai.
* **`UC-CV-08` — Search Candidates (P2)**: Tìm kiếm ứng viên theo từ khóa (Tên, Email, Kỹ năng).
* **`UC-CV-09` — Filter Candidates (P2)**: Lọc ứng viên theo Match Score, Trạng thái, Kinh nghiệm, Học vấn.

### EPIC-04: AI Screening &amp; Matching

* **`UC-MATCH-01` — Run Candidate Screening (P0)**: Khởi tạo đợt sàng lọc tự động đối chiếu các Candidate với bộ tiêu chí đã xác nhận.
* **`UC-MATCH-02` — Apply Hard Filters (P0)**: Đánh giá độc lập các tiêu chí cứng bắt buộc (Must-have checks) trước khi xếp hạng.
* **`UC-MATCH-03` — Perform Semantic Matching (P0)**: Tìm kiếm tương đồng ngữ nghĩa bằng `pgvector` giữa tiêu chí tuyển dụng và các đoạn CV.
* **`UC-MATCH-04` — Generate Candidate Match Result (P0)**: Tổng hợp điểm số (Overall Score), kết quả Hard Filter, danh sách Matched/Gaps.
* **`UC-MATCH-05` — Rank Candidates (P0)**: Sắp xếp thứ hạng ứng viên trong danh sách.
* **`UC-MATCH-06` — View Matching Evidence (P0)**: Trích xuất trích dẫn minh chứng trực tiếp từ CV cho từng tiêu chí đạt.
* **`UC-MATCH-07` — View Requirement Gaps (P0)**: Cảnh báo các tiêu chí thiếu hoặc không đủ bằng chứng (Insufficient Evidence).

### EPIC-05: Recruiter Review &amp; Copilot

* **`UC-REVIEW-01` — Review Candidate (P0)**: Recruiter xem xét kết quả đánh giá, minh chứng và thiếu sót của ứng viên.
* **`UC-REVIEW-02` — Compare Candidates (P2)**: So sánh bảng tiêu chí của 2 hoặc nhiều ứng viên side-by-side.
* **`UC-COP-01` — Ask Recruiter Copilot (P1)**: Hỏi đáp bằng ngôn ngữ tự nhiên về ứng viên/vị trí tuyển dụng dựa trên dữ liệu hệ thống (RAG).
* **`UC-COP-02` — Explain Candidate Match (P1)**: AI giải thích lý do ứng viên đạt/không đạt điểm số.
* **`UC-COP-03` — Find Candidate Evidence (P1)**: Định vị chính xác vị trí minh chứng trong CV gốc.
* **`UC-DEC-01` — Shortlist Candidate (P0)**: Recruiter quyết định đưa ứng viên vào danh sách Phân loại (Shortlist).
* **`UC-DEC-02` — Put Candidate On Hold (P0)**: Đưa ứng viên vào trạng thái Tạm dừng (On Hold).
* **`UC-DEC-03` — Reject Candidate (P0)**: Đưa ứng viên vào trạng thái Từ chối (Reject).

### EPIC-06: Interview Management

* **`UC-INT-01` — Create Interview Invitation (P1)**: Khởi tạo thư mời phỏng vấn cho ứng viên đã Shortlist.
* **`UC-INT-02` — Configure Interview Slots (P1)**: Cấu hình các khung giờ phỏng vấn khả dụng.
* **`UC-INT-03` — Send Interview Invitation (P1)**: Kích hoạt quy trình tự động gửi email qua n8n và Gmail API.
* **`UC-INT-04` — View Available Slots (P1)**: Ứng viên mở liên kết lời mời để xem các khung giờ phỏng vấn còn trống.
* **`UC-INT-05` — Select Interview Slot (P1)**: Ứng viên chọn khung giờ phỏng vấn mong muốn (Server-side validate chống trùng slot).
* **`UC-INT-06` — Confirm Interview (P1)**: Xác nhận đặt lịch phỏng vấn, tạo sự kiện Google Calendar và gửi thư xác nhận.
* **`UC-INT-07` — Track Interview Status (P1)**: Recruiter theo dõi trạng thái lịch phỏng vấn (`Invitation Pending` $\\rightarrow$ `Sent` $\\rightarrow$ `Scheduled`).

### EPIC-07: Workflow Automation

* **`UC-AUTO-01` — Trigger Automation Workflow (P1)**: Backend phát sự kiện Webhook sang n8n sau khi Recruiter phê duyệt.
* **`UC-AUTO-02` — Send Interview Email (P1)**: n8n thực thi gửi Gmail mời phỏng vấn.
* **`UC-AUTO-03` — Receive Candidate Selection (P1)**: Tiếp nhận lựa chọn khung giờ của ứng viên.
* **`UC-AUTO-04` — Create Calendar Event (P1)**: n8n gọi Google Calendar API tạo sự kiện phỏng vấn.
* **`UC-AUTO-05` — Send Confirmation Email (P1)**: Tự động gửi thư xác nhận kèm file đính kèm lịch.
* **`UC-AUTO-06` — Retry Failed Workflow (P2)**: Thử lại các luồng tự động hóa bị lỗi trong giới hạn cho phép.
* **`UC-AUTO-07` — Record Automation Result (P2)**: Ghi nhật ký thực thi automation (`AutomationExecution`).

### EPIC-08: Process Tracking &amp; Logs

* **`UC-TRACK-01` — View CV Processing Status (P2)**: Theo dõi tiến độ xử lý bóc tách CV.
* **`UC-TRACK-02` — View Automation Status (P2)**: Xem nhật ký trạng thái các luồng n8n.
* **`UC-TRACK-03` — View Processing Error (P2)**: Xem thông báo lỗi an toàn chi tiết khi tác vụ thất bại.
* **`UC-TRACK-04` — Retry Failed Processing (P2)**: Thực hiện chạy lại tác vụ AI/xử lý file bị lỗi.

---

## 6\. CORE BUSINESS RULES (BR-01 TO BR-20)

* **BR-01 &amp; BR-20 (Human Decision Authority)**: AI chỉ phân tích, đối chiếu, đề xuất và giải thích; AI **không tự động** Shortlist, Reject hay Hire.
* **BR-02 (Requirement Confirmation)**: Tiêu chí do AI phân tích từ JD mang trạng thái `Draft` (`isConfirmed = false`) và bắt buộc phải được Recruiter phê duyệt trước khi đưa vào sàng lọc chính thức.
* **BR-04 &amp; BR-05 (Hard Filter vs. Semantic Match)**: Đánh giá Hard Filter (Must-have checks) và Semantic Similarity là hai bước tách biệt. Việc ứng viên không đạt tiêu chí cứng bắt buộc phải được hiển thị rõ ràng và không được phép bị bù đắp bởi điểm tương đồng ngữ nghĩa cao.
* **BR-06 (Candidate Lifecycle Transitions)**: Chuyển đổi trạng thái ứng viên phải tuân thủ nghiêm ngặt ma trận trạng thái hợp lệ, không được phép chuyển trạng thái bất hợp lệ (ví dụ: `Rejected` $\\rightarrow$ `InterviewScheduled`).
* **BR-07 (Interview Eligibility)**: Chỉ những ứng viên ở trạng thái `Shortlisted` mới đủ điều kiện tạo và gửi thư mời phỏng vấn.
* **BR-08 &amp; BR-09 (Interview Slot Concurrency &amp; Server-Side Validation)**: Khung giờ phỏng vấn đơn (single-occupancy) không được phép ghi trùng (double-booking). Việc chọn slot của ứng viên bắt buộc phải được kiểm tra tính khả dụng nguyên tử ở Server-side trong DB transaction.
* **BR-10, BR-11 &amp; BR-12 (Automation Idempotency &amp; Isolation)**: Hành động Shortlist commit thành công trong DB trước khi trigger n8n. Sự cố thất bại của n8n/Gmail không được phép rollback quyết định tuyển dụng của Recruiter. Mọi webhook side-effect bắt buộc phải có `Idempotency Key` để chống thực thi trùng lặp.
* **BR-18 (Closed Job Input Restriction)**: Job ở trạng thái `Closed` tuyệt đối không tiếp nhận CV mới hay khởi tạo đợt sàng lọc mới.

---

## 7\. CANDIDATE LIFECYCLE &amp; STATE MACHINE

### 7.1 Phân định Trạng thái Nghiệp vụ và Trạng thái Xử lý

CVFlow tách biệt hoàn toàn giữa **Business State** (vị trí ứng viên trong quy trình tuyển dụng) và **Processing State** (trạng thái vận hành kỹ thuật):

1. **Candidate Business Status**: `New` $\\rightarrow$ `Screening` $\\rightarrow$ `Reviewed` $\\rightarrow$ (`Shortlisted` / `OnHold` / `Rejected`) $\\rightarrow$ `InterviewInvited` $\\rightarrow$ `InterviewScheduled`.
2. **CV Processing Status**: `Pending` $\\rightarrow$ `Processing` $\\rightarrow$ `Completed` / `Failed`.
3. **Screening Processing Status**: `Pending` $\\rightarrow$ `Processing` $\\rightarrow$ `Completed` / `Failed`.
4. **Automation Execution Status**: `Pending` $\\rightarrow$ `Triggered` $\\rightarrow$ `Running` $\\rightarrow$ `Completed` / `Failed`.

### 7.2 Ma trận Chuyển Trạng thái Hợp lệ (Valid State Transition Matrix)

* `New` $\\rightarrow$ `Screening`
* `Screening` $\\rightarrow$ `Reviewed`
* `Reviewed` $\\rightarrow$ `Shortlisted` / `OnHold` / `Rejected`
* `OnHold` $\\rightarrow$ `Reviewed`
* `Shortlisted` $\\rightarrow$ `InterviewInvited`
* `InterviewInvited` $\\rightarrow$ `InterviewScheduled`

---

## 8\. NON-FUNCTIONAL REQUIREMENTS (NFRS)

* **NFR-PERF-01 &amp; NFR-PERF-02 (Performance &amp; Async)**: Phản hồi API CRUD thông thường P95 $\\le$ 500ms. Các tác vụ nặng (CV Parsing, Embedding, Matching, Batch Screening) xử lý bất đồng bộ qua Background Worker, trả về `HTTP 202 Accepted` kèm Job ID.
* **NFR-REL-01 &amp; NFR-REL-03 (Reliability &amp; Idempotency)**: Lỗi dịch vụ ngoài (Gemini/n8n/Gmail/Calendar) không làm mất dữ liệu CSDL. Mọi tác vụ có side-effect phải đảm bảo tính Idempotency (chống lặp lại tác vụ).
* **NFR-AI-01 &amp; NFR-AI-04 (AI Reliability)**: Yêu cầu AI trả kết quả theo cấu trúc JSON Schema cố định và bắt buộc qua lớp Schema/Business Validation trước khi lưu CSDL.
* **NFR-SEC-01 $\\rightarrow$ NFR-SEC-05 (Security)**: Xác thực bằng JWT Token; kiểm tra phân quyền Server-side (RBAC); quản lý secret qua Environment Variables; kiểm tra bảo mật tệp upload (PDF/DOCX, giới hạn dung lượng, lưu đĩa cách ly).
* **NFR-DATA-01 $\\rightarrow$ NFR-DATA-03 (Data Integrity)**: Lưu trữ CSDL đảm bảo giao dịch nguyên tử (Transactional Consistency); giữ nguyên mẫu tệp CV gốc không chỉnh sửa; ghi vết nhật ký kiểm toán (Audit Log) cho các hành động quan trọng.
* **NFR-MAIN-01 (Architecture)**: Kiến trúc Clean Architecture phân tầng rõ ràng (.NET 8): `Api` $\\rightarrow$ `Application` $\\rightarrow$ `Domain` $\\leftarrow$ `Infrastructure`. CSDL PostgreSQL 16+ với extension `pgvector` (Vector Embeddings 768-dim, chỉ mục HNSW).

---

## 9\. SUCCESS METRICS &amp; PRODUCT KPIS

* **North Star Metric (NSM-01)**: **Qualified Candidate Review Completion Rate $\\ge$ 95%** (Tỷ lệ ứng viên tải lên được chuyển đổi thành công thành hồ sơ cấu trúc kèm kết quả sàng lọc và minh chứng cho Recruiter đánh giá).
* **Screening Time Reduction (KPI-EFF-01)**: Giảm **$\\ge$ 50% thời gian sàng lọc CV** so với quy trình làm thủ công.
* **Average Review Time (KPI-EFF-02)**: Thời gian Recruiter xem xét 1 ứng viên đạt **$\\le$ 2–3 phút**.
* **Requirement &amp; Evidence Coverage (KPI-AI-01/02)**: Độ phủ tiêu chí đối chiếu **$\\ge$ 90%** và độ phủ minh chứng trích xuất **$\\ge$ 95%**.
* **Unintended Duplicate Actions**: **0 lỗi** thực thi lặp tác vụ (Email/Calendar) trong quá trình thử nghiệm nghiệm thu.
* **Data Integrity Rate**: **100% dữ liệu nghiệp vụ toàn vẹn** sau các sự cố gián đoạn dịch vụ ngoài hoặc thử lại tác vụ.

---

## 10\. GOLDEN PATH WORKFLOW (30 STEPS END-TO-END)

Recruiter đăng nhập
→ Tạo Job
→ Nhập JD
→ Phân tích JD
→ AI trích xuất yêu cầu
→ Recruiter review & xác nhận yêu cầu
→ Upload CV
→ Lưu CV + SHA-256
→ Async CV Parsing
→ Generate Vector Embeddings
→ Screening
→ Hard Filter
→ Semantic Search (pgvector)
→ Match Evidence & Gaps
→ Calculate Score & Rank
→ Recruiter Review
→ Inspect Profile & Evidence
→ Recruiter Copilot
→ Recruiter quyết định Shortlist
→ Commit DB Transaction
→ CandidateShortlisted Event
→ Configure Interview Slots
→ n8n/Gmail gửi Invitation
→ Candidate mở Invitation
→ Candidate chọn Slot
→ Server-side Concurrency Check
→ Reserve Slot
→ Create Google Calendar Event
→ Confirmation Email
→ Candidate = InterviewScheduled