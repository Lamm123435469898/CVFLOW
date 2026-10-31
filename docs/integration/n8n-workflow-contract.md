# n8n Workflow Contract for CVFlow Interview Automation

TASK023E hardening aligns both outbound and inbound requests with ARCHITECTURE.md.
n8n must implement this contract before enabling integration; legacy body-only signatures are rejected.

## Configuration and safety

- N8n:IsEnabled defaults to false. Disabled dispatchers do not claim/recover events or send HTTP.
- N8n:WebhookUrl is the outbound endpoint.
- N8n:WebhookSecret must be provided through secret configuration.
- N8n:PublicBaseUrl is the public CVFlow origin used for candidate invitation links.
- Endpoint URLs require HTTPS; HTTP is allowed only for a Uri.IsLoopback host. User-info and fragments are rejected.
- InterviewToken:SecretKey requires at least 32 UTF-8 bytes; there is no fallback secret.
- InterviewToken:ExpiryDays defaults to 7 and must be between 1 and 365.
- InterviewDispatch:MaxAttempts defaults to 5 and counts total claims, including interrupted attempts.
- InterviewDispatch:LeaseDuration defaults to five minutes; polling defaults to five seconds; recovery defaults to two minutes.
- InterviewDispatch:RetryBaseDelay defaults to ten seconds; retry delay is base * 2^AttemptCount.

## Signed requests in both directions

Headers:
- x-cvflow-timestamp: Unix UTC seconds in decimal.
- x-cvflow-signature: hexadecimal HMAC-SHA256 (send lowercase).

The signature input is the ASCII timestamp header, one ASCII period, and the **exact raw HTTP body bytes**:
HMACSHA256(secret, ASCII(timestamp + ".") || bodyBytes).

Neither side may parse and reserialize JSON before verifying. Compare decoded signature bytes in constant time.
Both sides must reject missing/malformed signatures or timestamps, tampered bytes/timestamps, and requests outside
the replay window. CVFlow uses N8n:ReplayWindowSeconds (default 300; permitted 1–3600), allowing that bounded
past/future clock difference. Keep clocks synchronized. Retries use a fresh signed timestamp and stable event identity.

## Outbound CVFlow -> n8n

POST N8n:WebhookUrl with this JSON envelope:

```json
{
  "eventId": "stable-outbox-uuid",
  "eventType": "InterviewApproved",
  "payload": {
    "InterviewId": "interview-uuid",
    "Action": "Approve",
    "CandidateId": "candidate-uuid",
    "JobId": "job-uuid",
    "InvitationUrl": "https://cvflow.example/#interview=encoded-signed-token"
  }
}
```

InterviewApproved is queued in the recruiter approval transaction. Before sending, the dispatcher checks that
the interview is approved/active and the latest job-specific CandidateDecision is Shortlist.
It generates the existing stateless HMAC token for that interview/candidate with configured expiry.
The token is generated at dispatch, never persisted in the outbox or logged. Its expiry/link can vary across retries;
n8n must deduplicate side effects by stable eventId, not transport timestamp or token text.

InvitationUrl points to the Candidate booking page. The bearer token is carried only in the URL fragment,
which browsers do not send in HTTP requests or referrers; the page removes it from browser history before
making an API call and loads slots with POST `/api/interviews/public/slots` and JSON `{ "token": "..." }`.
The older GET `/api/interviews/public/slots?token=...` remains for compatibility. Selecting a slot uses POST
`/api/interviews/public/select-slot` with Token, SlotId, and ExpectedVersion. Missing/tampered/expired tokens
or candidate mismatch are rejected. The client does not persist the token or retry an uncertain booking.

InterviewConfirmed is queued atomically with slot booking and has payload:
```json
{
  "InterviewId": "interview-uuid",
  "SlotId": "booked-slot-uuid",
  "Action": "Confirm"
}
```

n8n orchestrates invitation email and calendar creation. It must durably deduplicate each eventId before
side effects and return **exactly HTTP 200 OK** only after durable acceptance.
A 200 means workflow acceptance, not proof that Gmail/Calendar completed.
CVFlow retries network failures, HTTP timeouts, 429, and 5xx with bounded exponential backoff.
Other responses, including 201/202/204, are contract failures and terminal.
No external operation is performed by the verification suite: HTTP handlers are fake.

Pending rows are eligible when due. Failed rows are eligible only with a non-null due retry timestamp and
AttemptCount below MaxAttempts. Failed + NULL is terminal; Succeeded is never claimable.
Claiming increments AttemptCount atomically; that persisted generation fences completion/failure writes.
Finalization also requires Processing and an unexpired lease. No transaction remains open across HTTP.
Recovery requires an expired lease and the requested minimum processing age; it never increments/reset attempts.
Recovery at the maximum becomes terminal. Recovery timeout is measured from claim time inferred from the stored
deadline minus configured LeaseDuration; keep lease configuration consistent across concurrent instances.

## Inbound n8n -> CVFlow

POST /api/webhooks/n8n/interview-events, using the same timestamp/signature algorithm, with:

```json
{
  "EventId": "stable-callback-id",
  "EventType": "InterviewCalendarCreated",
  "InterviewId": "interview-uuid",
  "SlotId": "booked-slot-uuid-optional",
  "CalendarEventId": "calendar-id-optional",
  "MeetingUrl": "https://meeting.example/room"
}
```

CalendarEventId and MeetingUrl are optional. CalendarEventId is at most 255 characters.
MeetingUrl, when supplied, must be HTTPS. SlotId, when supplied, must belong to a booked slot of the interview.
EventId is nonblank and at most 255 characters. Cancelled interviews reject new metadata callbacks.
Only InterviewCalendarCreated is currently supported.

- Same EventId and same meaningful content returns 200 as a no-op.
- Same EventId with changed EventType, InterviewId, SlotId, CalendarEventId, or MeetingUrl returns 409.
- JSON property order/casing and signed transport timestamp are not meaningful identity differences.
- Concurrent inserts are resolved by PostgreSQL unique constraint SQLSTATE 23505, then comparing the committed winner.
- Dedup insertion and metadata changes commit atomically; a metadata failure rolls both back.
- Invalid signatures/timestamps return 401; unknown interview returns 404; malformed contracts return 400.
- Disabled integration or missing webhook secret returns 503.

## Retention

The hourly cleanup (including when integration is disabled) deletes only processed_webhook_events older than 24 hours,
using database UTC time. It does not touch interview metadata or outbound events.
Both sides must bound replays to the signed timestamp window; the dedup history is not permanent.
Test hosts disable unrelated hosted services and explicitly exercise cleanup against the dedicated existing
cvflow_test database. Tests only delete application data; they never create/drop databases or mutate schema.

