# Automation để báo cáo — 30/10/2026

## Kết quả và giới hạn

Đã chuẩn bị showcase tiếng Việt, tương tác được qua các bước lời mời/đặt lịch/callback preview. Nội dung được tính bằng **Code node thật từ hai workflow FAKE hiện có**, không chỉ là text tự viết. Chạy ngoài n8n, bằng Node và module có sẵn; chưa nối từ màn hình recruiter hoặc API phỏng vấn.

Không có Gmail/Calendar thật, HTTP callback, database, real CV hay credential thật. Chỉ sinh synthetic key tạm trong bộ nhớ để kiểm HMAC, không ghi key, signature, raw callback body hoặc invitation token vào artifact. `node:vm` là công cụ thực thi fixture tin cậy trong repository, **không phải sandbox an toàn cho code không tin cậy**.

**n8n runtime/import: NOT VERIFIED. Durable outbound dedupe: BLOCKED.** Ingress vẫn fail-closed503, không thay bằng200. Không có thao tác n8n import/activate/install hoặc thay đổi production dispatcher.

## Cách mở để báo cáo

Trang đã tạo: `D:\CVFlow\scratch\automation-showcase\index.html`. Mở bằng Edge (có thể kéo file vào trình duyệt). Không cần host5090, WSL, PostgreSQL, API key hoặc OAuth.

Nếu cần build lại từ source:

```powershell
Set-Location D:\CVFlow
& D:\node.exe .\tools\n8n\showcase.cjs
```

Các nút chỉ trình bày receipt offline, không chạy giao dịch backend:

1. **Xem lời mời FAKE**: hiển thị `InterviewApproved`, recipient example.invalid, sent=false.
2. **Xem xác nhận FAKE**: hiển thị `InterviewConfirmed`, fake Calendar, callback `InterviewCalendarCreated`; created=false/sent=false.
3. **Trình bày lại từ đầu**: reset UI, không phải retry/deduplication test, không thay đổi DB.

Nên nói với cô: “Em đã có hai workflow export và kiểm thử các Code node với provider giả. Showcase này minh họa automation, chưa xác nhận triển khai n8n và gửi mail/lịch thật. Hệ thống giữ chặn nhận event cho tới khi có chống trùng bền vững.”

Không nói “bấm nút đã gửi thư/đặt lịch thành công”. Hai event fixture độc lập không chứng minh chuyển trạng thái booking trên API. HTTP200 trong contract là durable acceptance, không phải hoàn tất provider.

## Files

- `tools/n8n/showcase.cjs`: chạy fixed inactive/manual workflow graph, validate linear connectivity/no cycles, callback signature, lọc receipt.
- `tools/n8n/showcase.html`: UI tự chứa, không fetch/external assets; CSP connect-src none, textContent khi hiển thị dữ liệu.
- `tools/n8n/showcase.test.cjs`:7case mới về result, không lộ dữ liệu signature/token, boundary, graph và HTML escaping.
- `frontend/tests/automation-showcase.mjs`: browser acceptance cho các nút/reset/no HTTP request.
- `scratch/automation-showcase/index.html`, `receipt.json`: output sinh từ workflow hiện tại, có hash file workflow để đối chiếu, không giả runtime n8n.
- Báo cáo này và bổ sung kịch bản báo cáo.

Không sửa workflow JSON gốc, application source, schema, HBA, credentials hoặc frontend chính.

## Bằng chứng thực thi

- `D:\node.exe --test tools/n8n/verify-workflows.test.cjs tools/n8n/showcase.test.cjs`: **32PASS,0FAIL,0SKIP** (25case cũ +7mới). HMAC/replay/duplicate rejection chạy bằng fake input, không phải HTTP n8n runtime.
- `D:\node.exe tools/n8n/showcase.cjs`:exit0; artifact tạo thành công.
- Browser lượt đầu FAIL: timeout30s ở click lời mời, locator đã resolve nhưng chưa vượt actionability/stability. Không có force click. Lượt sau bổ sung flags headless chống background throttling; kết quả riêng bên dưới. Chưa chứng minh flags là nguyên nhân hay giải pháp dứt điểm.
- Browser lượt sau: **1PASS,0FAIL**, observedUTC `2026-10-30T03:33:40.537Z`; thao tác lời mời→xác nhận→reset, zero HTTP requests được Playwright quan sát, zero page errors. `scratch/automation-showcase/browser-receipt.json` và `automation-showcase.png`. Không suy ra zero traffic toàn OS từ observation ở page.
- Windows metadata: `Get-Command n8n,docker -ErrorAction SilentlyContinue` không trả command trong PATH. Điều này không chứng minh không có runtime ở nơi khác; không launch WSL, probe port, đọc secret hoặc cài phần mềm để xác minh tiếp.

## Việc cần làm trước live automation

1. Xác định runtime n8n/version và boundary import/chạy synthetic riêng; hiện chưa có proof runtime.
2. Chốt existing durable store hoặc duyệt storage change riêng. Atomic eventId acceptance, identity conflict detection, per-effect state/fencing/recovery phải được kiểm thực tế. Không dùng static data/in-memory replay làm thay thế.
3. Giải quyết unknown provider outcome, approval revocation/current eligibility và reconciliation trước live sends. Ledger riêng không bảo đảm exactly-once Gmail.
4. OAuth/secret custody, thử với hộp thư/lịch do operator kiểm soát và spending/network scope cần phê duyệt riêng. Chưa yêu cầu tạo OAuth trong đợt này.

Không suy diễn các phase C/D/E từ task map cũ. Showcase phục vụ mốc báo cáo, không đóng B5/A03, production automation hoặc public gates.

## Learnings

LEARN-001/002/006: runtime/source/mock có nhãn riêng, số32không thay proof n8n. Không sửa learnings tự động. Failure thực tế cần lưu: browser actionability timeout; chưa xác định nguyên nhân nên không ghi là resolved.
