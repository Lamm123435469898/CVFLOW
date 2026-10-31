CVFlow Technical Architecture Specification v3.1.2
Implementation Baseline — MVP

Project: CVFlow — AI-Powered Recruitment and Workflow Automation Platform
Core Philosophy: “AI assists, Recruiter decides.”
Architecture: Pragmatic Clean Architecture
Backend: .NET 8 / ASP.NET Core Web API
Database: PostgreSQL 16+ + pgvector
AI: Gemini API
Workflow Automation: n8n
Storage: IFileStorage + LocalFileStorage
Deployment Target: MVP / Academic Portfolio / Demonstration

1. Architecture Objective

CVFlow is a recruiter-facing platform that assists recruiters in processing recruitment data and automating repetitive recruitment workflows.

The system focuses on five core capabilities:

Job Description → Structured Requirements
CV → Candidate Profile
Candidate Matching / Ranking
Recruiter Copilot
Interview Scheduling Automation

The system is designed around:

AI assists, Recruiter decides.

AI-generated results are suggestions/evidence for recruiters. Final recruitment decisions remain under recruiter control.

2. MVP Scope
2.1 Included
Capability	MVP
Recruiter authentication	✅
Job management	✅
JD analysis	✅
Requirement extraction	✅
Requirement review/editing	✅
CV upload	✅
CV validation	✅
CV parsing	✅
Candidate profile extraction	✅
Resume embeddings	✅
Hard requirement filtering	✅
Semantic matching	✅
Candidate scoring/ranking	✅
Matching evidence	✅
Requirement gaps	✅
Candidate comparison	✅
Recruiter shortlist/hold/reject	✅
Recruiter Copilot	✅
Interview invitation	✅
Interview slot configuration	✅
Human approval	✅
Candidate slot selection	✅
Transactional slot booking	✅
Gmail automation	✅
Google Calendar automation	✅
n8n workflow automation	✅
Persistent AI processing jobs	✅
Retry / stale recovery / DLQ	✅
Webhook HMAC + idempotency	✅
3. Explicitly Out of Scope

The following are not part of the MVP:

❌ AI Interview Bot
❌ Voice Interview Bot
❌ Autonomous hiring decisions
❌ AI automatically Shortlist / Reject candidates
❌ Full ATS replacement
❌ Kafka
❌ RabbitMQ
❌ Microservices
❌ Multi-tenancy
❌ Redis cluster
❌ S3 as mandatory storage
❌ ClamAV
❌ Complex compliance / Right-to-Erasure Saga
❌ Advanced PII isolation
❌ DLQ management UI
❌ Slack alerting

These may be considered future extensions but must not be introduced into the current MVP implementation.

4. High-Level Architecture
┌───────────────────────────────────────────────┐
│                  Recruiter                    │
└───────────────────────┬───────────────────────┘
                        │ HTTPS
                        ▼
┌───────────────────────────────────────────────┐
│              React Frontend                   │
└───────────────────────┬───────────────────────┘
                        │ REST API
                        ▼
┌───────────────────────────────────────────────┐
│             CVFlow API (.NET 8)               │
│                                               │
│ Authentication / Authorization                │
│ Job Management                                │
│ CV & Candidate Management                     │
│ Screening & Matching                          │
│ Recruiter Copilot                             │
│ Interview Management                          │
│ Webhook Endpoints                             │
└───────────┬──────────────┬────────────────────┘
            │              │
            │              │ Background Processing
            │              ▼
            │       ┌─────────────────────┐
            │       │ AI Processing Worker │
            │       └──────────┬──────────┘
            │                  │
            ▼                  ▼
┌──────────────────┐   ┌──────────────────┐
│ PostgreSQL       │   │ Gemini API       │
│ + pgvector       │   │                  │
└──────────────────┘   └──────────────────┘

            │
            │ Workflow abstraction
            ▼
┌───────────────────────────────────────────────┐
│                    n8n                        │
│                                               │
│ Gmail API                                     │
│ Google Calendar API                           │
└───────────────────────────────────────────────┘
5. Clean Architecture

Solution structure:

CVFlow.sln

├── src/
│   ├── CVFlow.Domain/
│   ├── CVFlow.Application/
│   ├── CVFlow.Infrastructure/
│   └── CVFlow.Api/
│
└── tests/
    ├── CVFlow.UnitTests/
    └── CVFlow.IntegrationTests/
Dependency direction
API
 │
 ▼
Application
 │
 ▼
Domain

Infrastructure
 └──────────────► Application / Domain

Domain must not depend on Infrastructure.

Application must not directly depend on concrete Gemini, PostgreSQL, n8n, Gmail, or Google Calendar implementations.

6. Domain Layer

CVFlow.Domain contains business entities, value objects, enums, and domain rules.

Core entities:

Job
JobRequirement
Candidate
Resume
ResumeEmbedding
ScreeningRun
CandidateScreeningResult
MatchEvidence
CandidateDecision
Interview
InterviewSlot
AIProcessingJob

Technical persistence tables such as:

processed_webhook_events
audit_logs

are infrastructure concerns and are not treated as core business entities.

7. Entity Responsibilities
7.1 Job

Represents a recruitment position.

Responsibilities:

Store job information.
Store raw JD.
Maintain job status.
Own JobRequirements.
Own ScreeningRuns.
Own CandidateDecisions.
Own Interviews.
7.2 JobRequirement

Represents a structured recruitment requirement extracted from a JD.

Important fields:

id
job_id
category
requirement
is_hard_requirement
is_confirmed
version
created_at
updated_at
Requirement immutability

Once a requirement set has been used by a ScreeningRun, historical requirement rows must not be modified in place.

Changes create new requirement rows/version sets.

Example:

Requirement v1
      ↓
Screening Run #1
      ↓
Historical data preserved

Recruiter edits requirements
      ↓
Requirement v2
      ↓
Screening Run #2
8. Requirement Historical Traceability

ScreeningRun.requirement_version records the requirement version used by that screening run.

MatchEvidence.job_requirement_id provides the exact historical JobRequirement row referenced by the matching result.

Therefore:

ScreeningRun
    │
    │ requirement_version
    ▼
Requirement Set Version

CandidateScreeningResult
    │
    ▼
MatchEvidence
    │
    │ exact FK
    ▼
JobRequirement
Application invariant

The Application layer MUST validate that every requirement referenced by MatchEvidence:

belongs to the same Job as the ScreeningRun;
belongs to the requirement version used by that ScreeningRun.

requirement_version is metadata identifying the screening snapshot; it is not by itself a PostgreSQL foreign key to a requirement set.

No separate RequirementVersion entity is required for the MVP.

9. Candidate

Represents a candidate profile.

Important fields:

id
full_name
email
phone
status
created_at
updated_at
Candidate.status semantics

Candidate.status is a global candidate lifecycle/display status.

It is not the source of truth for recruitment decisions for a specific Job.

Recruitment decisions are stored in:

CandidateDecision

Therefore:

CandidateDecision
    = source of truth
      for Shortlist / OnHold / Reject
      per Job

Candidate status may represent the candidate's broader lifecycle, such as:

New
Screened
Interviewing
Offered
Hired

Application services must prevent global candidate status from being incorrectly interpreted as a job-specific recruitment decision.

10. Resume

Represents an uploaded candidate resume.

Storage is abstracted through:

IFileStorage

MVP implementation:

LocalFileStorage

The database stores:

job_id
storage_key

rather than a provider-specific field such as s3_key.

This allows future migration to S3 or another storage provider without changing the domain model.

11. Resume Processing

Resume processing pipeline:

Upload CV
   ↓
Validate File
   ↓
Store File
   ↓
Create AI Processing Job
   ↓
Background Worker
   ↓
Parse Resume
   ↓
Extract Candidate Information
   ↓
Generate Embeddings
   ↓
Persist Results

Processing is asynchronous where appropriate.

12. Screening Architecture

Candidate screening consists of:

Run Candidate Screening
        │
        ├── Apply Hard Filters
        │
        ├── Perform Semantic Matching
        │
        ├── Generate Candidate Match Result
        │
        └── Rank Candidates

AI produces:

matching scores
evidence
requirement gaps
ranking signals

AI does not directly perform:

Shortlist
Hold
Reject

Those decisions remain recruiter actions.

13. Screening History

Every screening execution creates a new ScreeningRun.

Example:

ScreeningRun #1
    ↓
Results #1
    ↓
Evidence #1

Recruiter changes requirements

ScreeningRun #2
    ↓
Results #2
    ↓
Evidence #2

Previous screening results are preserved.

There is no Delete Screening Run API in the MVP.

14. CandidateDecision

CandidateDecision records recruiter decisions.

Allowed decision types:

Shortlist
OnHold
Reject

There is no:

Advance

and no AI-generated recruitment decision.

Each decision contains an evidence_snapshot to preserve the evidence/context available when the recruiter made the decision.

15. Recruiter Copilot

Recruiter Copilot is an AI-assisted read-only capability.

It can help the recruiter understand:

candidate information
matching evidence
requirement gaps
job requirements
screening results
relevant recruitment data

Architecture:

Recruiter
   ↓
Copilot Request
   ↓
Application Layer
   ↓
Relevant CVFlow Data
   ↓
RAG / Context Construction
   ↓
Gemini API
   ↓
Generated Answer
   ↓
Recruiter

Copilot must not:

modify candidate decisions;
shortlist candidates automatically;
reject candidates automatically;
modify requirements;
book interviews automatically without the required workflow.
16. AI Service Abstraction

Application layer defines:

IAIService

Responsibilities include AI operations such as:

JD requirement extraction
CV information extraction
matching analysis
Copilot generation

Infrastructure provides the Gemini implementation.

Example:

Application
    │
    ▼
IAIService
    │
    ▼
GeminiAIService
    │
    ▼
Gemini API

The Application layer must not directly instantiate the Gemini SDK/client.

17. Embedding Service

Application abstraction:

IEmbeddingService

Infrastructure provides the actual embedding implementation.

Embeddings are stored using PostgreSQL + pgvector.

Current MVP vector dimension:

768

Similarity search uses cosine distance.

HNSW is used as the vector index.

18. AI Processing Queue

AI-heavy/background operations use the persistent:

ai_processing_jobs

queue.

State machine:

             ┌──────────────┐
             │    Pending   │
             └──────┬───────┘
                    │ Claim
                    ▼
             ┌──────────────┐
             │  Processing  │
             └──────┬───────┘
                    │
          ┌─────────┼─────────┐
          │         │         │
       Success    Failure    Stale
          │         │         │
          ▼         ▼         ▼
      Completed   Pending   Pending
                    │
                    │ max retries
                    ▼
                   DLQ
19. Atomic AI Job Claim

Workers must atomically claim jobs.

Conceptually:

UPDATE ai_processing_jobs
SET
    status = 'Processing',
    claim_token = @ClaimToken,
    claimed_at = NOW(),
    updated_at = NOW()
WHERE id = (
    SELECT id
    FROM ai_processing_jobs
    WHERE status = 'Pending'
    ORDER BY created_at ASC
    FOR UPDATE SKIP LOCKED
    LIMIT 1
)
RETURNING ...;

The claim operation must execute inside a short database transaction.

The transaction should commit the ownership claim before the worker performs long-running AI processing.

This prevents a database transaction from remaining open while waiting for the external AI service.

20. Worker Ownership

Every processing worker receives a unique:

claim_token

The worker may finalize only the job it owns.

Completion:

UPDATE ai_processing_jobs
SET status = 'Completed',
    ...
WHERE id = @JobId
  AND status = 'Processing'
  AND claim_token = @ClaimToken;

Expected result:

1 row → worker still owns job → commit
0 rows → ownership lost → rollback/discard business writes

A stale worker must never overwrite the result of a newer worker.

21. Stale Worker Recovery

A job remaining in Processing beyond the defined timeout is considered stale.

MVP timeout:

10 minutes

Recovery:

Processing
     ↓
claimed_at older than 10 minutes
     ↓
Pending

During recovery:

claim_token = NULL
claimed_at = NULL
retry_count = retry_count + 1

If:

retry_count >= max_retries

the job transitions to:

DLQ
22. AI Processing Transaction Boundary

AI processing involves two conceptual phases.

Phase 1 — Claim

Short DB transaction:

Pending
 ↓
Atomic Claim
 ↓
Processing + claim_token
 ↓
COMMIT
Phase 2 — AI processing

No database transaction is held while calling Gemini.

Worker
 ↓
Gemini
 ↓
Validate result
Phase 3 — Finalization

Business data and job completion are coordinated in one database transaction.

BEGIN
   ↓
Write validated business data
   ↓
UPDATE ai_processing_jobs
SET Completed
WHERE id = ...
AND claim_token = ...
   ↓
Rows affected = 1
   ↓
COMMIT

If ownership verification fails:

Rows affected = 0
      ↓
ROLLBACK business writes

This prevents stale workers from committing outdated AI results.

23. Retry Policy

Transient processing failures increase:

retry_count

and return the job to:

Pending

until:

retry_count >= max_retries

Then:

DLQ

retry_count is persisted in PostgreSQL.

It must not exist only as an in-memory worker variable.

24. Interview Architecture

Interview structure:

Job
 │
 └── Interview
       │
       └── InterviewSlot

An Interview belongs to one Candidate and one Job.

An InterviewSlot belongs to an Interview.

There is no candidate_id inside InterviewSlot.

Candidate identity is obtained through:

Interview.candidate_id
25. Interview Status & Approval

MVP Interview business statuses (`status`):

Scheduled
Completed
Cancelled

There is no:

Rescheduled

because rescheduling is explicitly outside the current product scope.

Human recruiter approval is managed independently via `approval_status`:

Draft
Approved

This field represents HUMAN RECRUITER APPROVAL only and must not represent outbound delivery state.

26. Interview Slot

Slot statuses:

Available
Booked
Cancelled

Each slot has:

version

for optimistic concurrency.

A slot must satisfy:

end_time > start_time
27. Transactional Slot Booking

Candidate selects an available slot.

Booking uses optimistic concurrency:

UPDATE interview_slots
SET
    status = 'Booked',
    version = version + 1,
    updated_at = NOW()
WHERE id = @SlotId
  AND status = 'Available'
  AND version = @ExpectedVersion;

Result:

Rows = 1
    → Booking successful

Rows = 0
    → Slot already changed
    → Return HTTP 409 Conflict

Candidate must select another available slot.

There is no reschedule flow.

28. Interview Automation & Outbox

Interview automation uses:

IInterviewAutomationService

The implementation delegates workflow execution to n8n.

Conceptually:

CVFlow
   ↓
IInterviewAutomationService
   ↓
n8n
   ├── Gmail
   └── Google Calendar

n8n is an integration/workflow component, not a business-domain actor.

Reliable Outbound Delivery (Outbox)

To guarantee that recruiter approvals are reliably dispatched, the architecture uses a durable `interview_outbox` table.

Lifecycle:

Pending
→ Processing
→ Succeeded

Retry path:

Pending/Processing
→ Failed
→ Pending

If delivery may have reached n8n but CVFlow cannot confirm the exact event acknowledgement, or a processing lease expires, the terminal state is `Uncertain`. It is not automatically retried; an operator must reconcile the receiver/provider state before any manual re-dispatch. This prevents an ambiguous network result from silently duplicating an external effect. `Uncertain` is excluded from the dispatch queue.

The recruiter approval transaction atomically commits `approval_status = 'Approved'` and a `Pending` outbox record. A background dispatcher sends the event to n8n. External Gmail/Calendar failure does not roll back the recruiter approval.

Meeting Metadata

Calendar and meeting information returned by n8n callbacks are stored durably as:

interviews.calendar_event_id
interviews.meeting_url

processed_webhook_events remains strictly an inbound webhook idempotency log.

29. Human Approval & Candidate Access

Interview invitation flow:

Recruiter
   ↓
Create Interview Invitation
   ↓
Configure Slots
   ↓
Approve Invitation (Commits outbox event atomically)
   ↓
n8n dispatcher
   ↓
Gmail / Google Calendar

Automation must not bypass the required human approval step.

Candidate Access Token

Candidate public slot selection is authenticated using a stateless signed HMAC invitation token. The token cryptographically binds:

interview_id
candidate_id
expiry (configurable)

This is a stateless architecture decision to prevent UUID enumeration without requiring a database token table. Cancellation or completion of the interview naturally invalidates practical use of the token.

The outbound invitation link places the bearer token in the URL fragment, not the query string. The Candidate booking page removes the fragment from browser history before making API requests, then loads available slots with `POST /api/interviews/public/slots` and the token in the JSON body. The older GET query route remains for compatibility with previously issued links. Slot selection uses the existing atomic `POST /api/interviews/public/select-slot` contract with the token, slot ID and expected version; clients must not automatically retry an uncertain booking result.

Interview Eligibility

The canonical source of truth for whether a candidate is eligible for an interview invitation is the latest `CandidateDecision` for that `(candidate_id, job_id)`. The required decision is `Shortlist`. `Candidate.Status` is not the source of truth for job-specific eligibility.

30. Webhook Security

External webhook endpoints must implement:

HMAC

Used for:

authenticity
integrity verification

Signature comparison should use timing-safe comparison such as FixedTimeEquals.

Timestamp

A timestamp included in the signed request is validated to reduce replay attacks.

Idempotency

Processed webhook events are persisted in:

processed_webhook_events

with a unique:

idempotency_key

Duplicate events must not execute the business operation more than once.

New callback idempotency records store a versioned SHA-256 fingerprint of the canonical callback fields in `payload`, rather than a second plaintext copy of calendar metadata or the meeting URL. The fingerprint is a deduplication aid, not encryption. Legacy rows with full payload JSON remain readable during the retention window. PostgreSQL integration verification is required before rollout.

31. Webhook Retention

Processed webhook events are retained for:

24 hours

This is an application/background cleanup policy.

The database schema itself does not magically enforce the 24-hour retention period.

A background cleanup task is responsible for removing expired records.

32. File Storage

Application abstraction:

IFileStorage

MVP implementation:

LocalFileStorage

Database stores:

storage_key

The architecture deliberately avoids coupling the Domain/Application layers to:

S3
Azure Blob
Google Cloud Storage

Future storage providers can implement IFileStorage.

33. Authentication & Authorization

API uses authenticated recruiter identity.

Authorization is enforced at the Application/API boundary.

Recruiters may access only Jobs and related resources they are authorized to access.

Authentication/security infrastructure is cross-cutting and is not modeled as separate business use cases such as:

Refresh Token
Reset Password

unless those capabilities are explicitly implemented in the product.

34. API Architecture

REST API is organized around business resources/features.

Suggested feature structure:

Application/
├── Authentication/
├── Jobs/
├── Candidates/
├── Resumes/
├── Screening/
├── Copilot/
├── Interviews/
├── AIProcessing/
└── Webhooks/

Prefer feature-oriented Application Services rather than creating an unnecessarily large generic service layer.

Lightweight CQRS may be used where useful, but full CQRS infrastructure is not required.

35. API Error Handling

Business-level errors must be mapped to appropriate HTTP responses.

Examples:

400 Bad Request
401 Unauthorized
403 Forbidden
404 Not Found
409 Conflict
422 Unprocessable Entity
500 Internal Server Error

Technical exception details must not be exposed directly to clients.

For slot race conditions:

409 Conflict

is required.

36. Database Architecture

Database:

PostgreSQL 16+

Extensions:

pgcrypto
vector

UUID generation:

gen_random_uuid()

No uuid-ossp dependency is required.

Vector storage:

vector(768)

Vector index:

HNSW

Cosine similarity:

vector_cosine_ops
37. Core Database Model

The MVP contains 12 core domain tables:

Job
├── JobRequirement
├── ScreeningRun
├── CandidateDecision
└── Interview

Candidate
├── Resume
│   └── ResumeEmbedding
├── CandidateScreeningResult
├── CandidateDecision
└── Interview

ScreeningRun
└── CandidateScreeningResult
    └── MatchEvidence
        └── JobRequirement

Interview
└── InterviewSlot

AIProcessingJob

Technical infrastructure tables:

processed_webhook_events
audit_logs
38. Referential Integrity

Core ownership relationships use appropriate foreign keys.

Important principles:

Job cannot be deleted while dependent business data exists.
Candidate cannot be deleted while dependent business records exist.
JobRequirement cannot be deleted if referenced by historical MatchEvidence.
InterviewSlot may be removed with its owning Interview where appropriate.
Resume embeddings may be removed with their Resume.
Screening results/evidence may cascade from their owning screening execution because the application exposes no Delete Screening Run operation.

Historical business data is preserved through application-level lifecycle rules.

39. Indexing Strategy

The database contains indexes for:

foreign keys
screening lookup
candidate lookup
interview lookup
queue processing
slot availability
vector similarity search
unique business constraints

The MVP includes the required foreign-key indexes for the 13 FK relationships.

Unique constraints also provide their required unique indexes.

40. Idempotency Constraints

processed_webhook_events.idempotency_key is unique.

This guarantees that duplicate webhook event keys cannot be persisted twice.

No duplicate non-unique index is required for this field.

41. Audit Logging

audit_logs is an infrastructure persistence table.

It can record:

user_id
action
entity_name
entity_id
changes
created_at

It does not become a Domain Entity unless future business requirements give audit records domain-level behavior.

42. Security & Secrets

Local development:

.NET User Secrets

Staging/production:

Environment Variables
or
Managed Secret Store

Secrets must not be committed to source control.

Examples:

Gemini API key
JWT signing secret
Webhook secret
Google credentials
Gmail credentials
n8n credentials
Database credentials
43. External Integrations
Gemini

Used for AI-assisted processing.

Abstraction:

IAIService
IEmbeddingService
n8n

Used for workflow automation.

Abstraction:

IInterviewAutomationService
Gmail

Used through n8n for interview invitation communication.

Google Calendar

Used through n8n for calendar automation.

The core Application layer should not contain provider-specific Gmail/Google Calendar implementation details.

44. Testing Strategy

Minimum recommended testing:

Unit Tests

Test:

domain rules
application services
requirement versioning
candidate decisions
slot booking logic
AI job state transitions
Integration Tests

Test:

PostgreSQL
EF Core mappings
optimistic concurrency
AI processing persistence
webhook idempotency
transactional booking

External APIs should be mocked/faked where appropriate.

45. Important Application-Level Invariants

The following are implementation invariants, not merely database constraints.

INV-01 — AI decision boundary

AI may recommend, analyze and provide evidence.

AI must not make final recruitment decisions.

INV-02 — Candidate decision source

CandidateDecision is the source of truth for job-specific:

Shortlist
OnHold
Reject
INV-03 — Requirement history

Requirements used by historical ScreeningRuns must remain traceable.

INV-04 — Worker ownership

Only the worker holding the valid claim_token may finalize an AI job.

INV-05 — Stale worker safety

A stale worker must not overwrite a newer worker's result.

INV-06 — Slot concurrency

A slot can transition from Available to Booked only when the expected version still matches.

INV-07 — Candidate assignment

Candidate assignment is represented by:

Interview.candidate_id

not InterviewSlot.candidate_id.

INV-08 — Webhook idempotency

A previously processed idempotency key must not execute the same business event again.

INV-09 — Requirement consistency

MatchEvidence must reference a requirement belonging to the same Job and requirement version used by the ScreeningRun.

INV-10 — AI transaction consistency

Business data generated by a worker must only commit together with successful ownership-verified AI job finalization.

46. Architecture-to-UML Alignment

The architecture must remain consistent with the finalized UML scope.

D-02 Authentication
Login
Logout
D-03 Job Management
Create Job
View Job
Update Job
Analyze Job Description
Review Extracted Requirements
Edit Requirements
Change Job Status
D-04 CV & Candidate Management
Upload CV
Validate CV File
Process CV
Extract Candidate Information
View Candidate Profile
Update Candidate Information
Search Candidates
Filter Candidates
D-05 Screening & Review
Run Candidate Screening
Apply Hard Filters
Perform Semantic Matching
Generate Candidate Match Result
Rank Candidates
Review Candidate
View Matching Evidence
View Requirement Gaps
Compare Candidates
Shortlist Candidate
Put Candidate On Hold
Reject Candidate
D-06 Interview & Scheduling
Create Interview Invitation
Configure Interview Slots
Send Interview Invitation
Track Interview Status
Approve Interview Invitation
View Available Slots
Select Interview Slot
Confirm Interview

There is:

NO Reschedule Interview
NO AI Interview Bot
NO Advance Candidate
47. Deployment Model

MVP deployment may use:

Frontend
   ↓
ASP.NET Core API
   ↓
PostgreSQL + pgvector

Background Worker
   ↓
Same PostgreSQL

n8n
   ↓
Gmail
Google Calendar

Gemini API

The API and worker may initially run as separate processes/services while sharing the same database.

Microservices are not required.

48. Observability

MVP should provide basic:

structured application logging
error logging
AI processing job status
retry count
failure reason
audit logs

Advanced distributed tracing and centralized observability platforms are optional future improvements.

49. Future Evolution

The architecture intentionally leaves extension points for:

IFileStorage
IAIService
IEmbeddingService
IInterviewAutomationService

Future implementations may add:

S3 / Object Storage
Advanced malware scanning
Kafka / RabbitMQ
Dedicated AI services
Multi-tenancy
Advanced compliance
DLQ management UI
Slack notifications

These are future architecture options, not MVP requirements.

50. Final Implementation Baseline

The implementation baseline is therefore:

.NET 8
ASP.NET Core Web API
        │
        ▼
Pragmatic Clean Architecture
        │
        ├── Domain
        ├── Application
        ├── Infrastructure
        └── API
        │
        ▼
PostgreSQL 16+
        │
        └── pgvector

BackgroundService
        │
        └── ai_processing_jobs
              ├── Atomic Claim
              ├── claim_token
              ├── claimed_at
              ├── retry_count
              ├── stale recovery
              └── DLQ

Gemini
        │
        ├── JD Analysis
        ├── CV Extraction
        ├── Matching
        └── Copilot

n8n
        │
        ├── Gmail
        └── Google Calendar
🔒 Baseline decisions

This version intentionally does not redesign the existing CVFlow model.

The following are locked for MVP:

12 Core Domain Entities + 2 Technical Infrastructure Tables

AI assists, Recruiter decides

CandidateDecision is the job-specific decision source of truth

Requirement history is immutable and traceable

AI processing is persistent and crash-safe through claim ownership

Interview booking uses optimistic concurrency

No candidate_id in InterviewSlot

No Reschedule Interview

No Advance decision

No AI Interview Bot

No autonomous hiring

No unnecessary microservices/infrastructure
