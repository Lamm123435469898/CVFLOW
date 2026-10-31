# CVFlow — Feature Map

## 1. Project Identity

**Project:** CVFlow

**Full Name:** CVFlow — AI-Powered Recruitment and Workflow Automation Platform

**Core Principle:**

> AI assists, Recruiter decides.

CVFlow is a recruiter-facing platform that uses AI to assist recruitment workflows.

AI provides analysis, extraction, matching, ranking, evidence, and assistance.

The Recruiter remains responsible for reviewing information and making final recruitment decisions.

AI must not autonomously make final recruitment decisions.
## 2. Product Scope

### In Scope

CVFlow currently includes:

1. Job Description processing
2. Structured job requirement extraction
3. CV processing
4. Candidate profile extraction
5. Candidate matching and ranking
6. Matching evidence and requirement gap analysis
7. Recruiter Copilot
8. Interview invitation workflow
9. Interview scheduling automation
10. Gmail integration
11. Google Calendar integration
12. n8n workflow automation
13. Human approval before sending interview invitations

### Out of Scope

The following are not part of the current implementation scope:

- AI Interview Bot
- AI voice interview
- Autonomous hiring decisions
- Automatic Shortlist / On Hold / Reject decisions by AI
- Full ATS implementation
- Kafka
- RabbitMQ
- Microservices
- Multi-tenancy
- Redis cluster
- S3
- ClamAV
- Complex compliance / Right-to-Erasure system

Do not implement out-of-scope features unless explicitly requested.
## 3. Technology Stack

### Backend

- .NET 8
- ASP.NET Core Web API
- Entity Framework Core 8
- Pragmatic Clean Architecture

### Database

- PostgreSQL 16+
- pgvector
- UUID
- HNSW vector index

### AI

- Gemini API
- IAIService
- IEmbeddingService

### Automation

- n8n
- Gmail API
- Google Calendar API
- IInterviewAutomationService

### File Storage

- IFileStorage
- LocalFileStorage

### Background Processing

- ASP.NET Core BackgroundService
- Persistent ai_processing_jobs
- Atomic job claiming
- Persistent retry
- Dead Letter Queue (DLQ)
## 4. Actors

### Recruiter

The primary user of CVFlow.

Recruiter can:

- Login and Logout
- Create, view, and update Jobs
- Analyze Job Descriptions
- Review and edit extracted requirements
- Upload and manage CVs
- View and manage candidate profiles
- Search and filter candidates
- Run candidate screening
- Review candidate matching results
- View matching evidence and requirement gaps
- Compare candidates
- Shortlist candidates
- Put candidates On Hold
- Reject candidates
- Create interview invitations
- Configure interview slots
- Approve interview invitations
- Send interview invitations
- Track interview status

### Candidate

The interview participant.

Candidate can:

- View available interview slots
- Select an available interview slot
- Confirm the interview

Candidate does not have a reschedule flow in the current scope.

### AI / LLM Service

External AI service used by CVFlow for AI-assisted processing.

AI can assist with:

- Job Description requirement extraction
- CV information extraction
- Semantic matching
- Candidate ranking
- Matching evidence generation
- Requirement gap analysis
- Recruiter Copilot responses

AI must not make final recruitment decisions.

### n8n

External workflow automation service.

n8n is responsible for workflow orchestration and integration automation.

n8n is an infrastructure/integration component, not a business use case.

### Gmail

External email service used by the interview invitation automation workflow.

### Google Calendar

External calendar service used by the interview scheduling automation workflow.
## 5. Feature Map

CVFlow is organized into five main business feature groups.

---

## D-02 — Authentication

### Purpose

Provide basic authentication for Recruiters.

### Features

- Login
- Logout

### Actor

Recruiter

### Rules

- Recruiter must be authenticated before accessing protected recruitment features.
- Authentication and authorization are security concerns.
- Do not introduce additional authentication features unless they are explicitly part of the product scope.

---

## D-03 — Job Management

### Purpose

Allow Recruiters to create and manage Jobs and define structured recruitment requirements.

### Features

1. Create Job
2. View Job
3. Update Job
4. Analyze Job Description
5. Review Extracted Requirements
6. Edit Requirements
7. Change Job Status

### Main Flow

Create / Update Job
        ↓
Analyze Job Description
        ↓
Extract Structured Requirements
        ↓
Review Requirements
        ↓
Edit Requirements if necessary
        ↓
Use Confirmed Requirements for Screening

### AI Boundary

AI extracts and proposes structured requirements from the Job Description.

Recruiter reviews and determines the final requirements.

AI must not autonomously decide the final recruitment requirements.

### Requirement Versioning

Job requirements are versioned.

Requirements that have been used by a ScreeningRun must remain historically traceable.

When requirements are edited, historical requirements must not be overwritten.

A new requirement version should be created when required by the domain rules.
## D-04 — CV & Candidate Management

### Purpose

Allow Recruiters to upload CVs and maintain structured candidate information.

### Features

1. Upload CV
2. Validate CV File
3. Process CV
4. Extract Candidate Information
5. View Candidate Profile
6. Update Candidate Information
7. Search Candidates
8. Filter Candidates

### Main Flow

Upload CV
    ↓
Validate CV
    ↓
Process CV
    ↓
Extract Candidate Information
    ↓
Store Candidate Profile
    ↓
Generate Embeddings when required

### AI Boundary

AI assists with extracting candidate information from CV content.

The extracted information must be validated before being persisted as trusted application data.

### File Storage

Application code must access CV files through:

IFileStorage

Current implementation:

LocalFileStorage

Do not couple business logic directly to the physical file system.
## D-05 — Screening & Review

### Purpose

Help Recruiters evaluate candidates against Job requirements using AI-assisted screening.

### Features

1. Run Candidate Screening
2. Apply Hard Filters
3. Perform Semantic Matching
4. Generate Candidate Match Result
5. Rank Candidates
6. Review Candidate
7. View Matching Evidence
8. View Requirement Gaps
9. Compare Candidates
10. Shortlist Candidate
11. Put Candidate On Hold
12. Reject Candidate

### Main Flow

Run Screening
      ↓
Apply Hard Filters
      ↓
Semantic Matching
      ↓
Generate Match Results
      ↓
Rank Candidates
      ↓
Generate Evidence / Gaps
      ↓
Recruiter Review
      ↓
Recruiter Decision

### AI Responsibilities

AI may assist with:

- Semantic matching
- Match scoring
- Ranking support
- Matching evidence
- Requirement gap analysis

### Recruiter Responsibilities

Recruiter makes the final decision:

- Shortlist
- On Hold
- Reject

AI must not automatically make these decisions.

### Screening History

Each screening execution creates a new ScreeningRun.

Previous screening results must remain unchanged.

ScreeningRun
    ↓
CandidateScreeningResult
    ↓
MatchEvidence

A new screening execution must not overwrite the results of a previous execution.
## D-06 — Interview & Scheduling

### Purpose

Allow Recruiters to create interview invitations and automate interview scheduling with human approval.

### Recruiter Features

1. Create Interview Invitation
2. Configure Interview Slots
3. Send Interview Invitation
4. Track Interview Status
5. Approve Interview Invitation

### Candidate Features

6. View Available Slots
7. Select Interview Slot
8. Confirm Interview

### Main Flow

Recruiter
    ↓
Create Interview Invitation
    ↓
Configure Interview Slots
    ↓
Approve Interview Invitation
    ↓
Send Invitation
    ↓
Candidate Views Available Slots
    ↓
Candidate Selects Slot
    ↓
Confirm Interview

### Automation Flow

CVFlow
    ↓
Human Approval
    ↓
n8n
    ├── Gmail
    └── Google Calendar

### Booking Rules

- Candidate can select only an available slot.
- InterviewSlot does not contain candidate_id.
- Candidate identity is obtained through the related Interview.
- Slot booking must use transactional concurrency control.
- Optimistic concurrency is used.
- A booking conflict returns HTTP 409 Conflict.
- Candidate must select another available slot after a conflict.
- There is no Reschedule Interview flow in the current scope.

### Human Approval

Interview invitations must not be automatically sent without the required Recruiter approval.

AI or automation may assist with the workflow, but the Recruiter remains responsible for approval.
## 6. Domain Entities

CVFlow currently contains 12 core domain entities.

### 1. Job

Represents a recruitment job.

Main responsibilities:

- Store job information
- Store raw Job Description
- Track job status
- Associate the Job with its requirements
- Associate the Job with screening runs
- Associate the Job with candidate decisions
- Associate the Job with interviews

---

### 2. JobRequirement

Represents a structured recruitment requirement extracted from or defined for a Job.

Main responsibilities:

- Store requirement description
- Store requirement category
- Identify hard requirements
- Track confirmation state
- Track requirement version

Important rule:

Requirements used by a ScreeningRun must remain historically traceable.

Historical requirement data must not be overwritten.

---

### 3. Candidate

Represents a candidate profile.

Main responsibilities:

- Store candidate identity/profile information
- Associate the candidate with resumes
- Associate the candidate with screening results
- Associate the candidate with job-specific decisions
- Associate the candidate with interviews

Candidate.status represents a global candidate lifecycle/display status.

Candidate.status is NOT the source of truth for a job-specific recruitment decision.

---

### 4. Resume

Represents a candidate CV/resume uploaded for a specific Job.

Main responsibilities:

- Associate the resume with a Job
- Store resume metadata
- Store file storage reference
- Store file hash
- Track parsing status
- Store parsed text
- Associate the resume with a Candidate

Resume files must be accessed through IFileStorage.

---

### 5. ResumeEmbedding

Represents an embedding generated from a resume content chunk.

Main responsibilities:

- Associate an embedding with a Resume
- Store chunk index
- Store chunk content
- Store vector embedding

Embeddings use pgvector.

---

### 6. ScreeningRun

Represents one execution of candidate screening for a Job.

Main responsibilities:

- Associate a screening execution with a Job
- Track the requirement version used by the screening
- Track screening status
- Track screening progress
- Preserve screening execution history

Each new screening execution creates a new ScreeningRun.

Previous ScreeningRun results must not be overwritten.

---

### 7. CandidateScreeningResult

Represents the screening result of one Candidate within one ScreeningRun.

Main responsibilities:

- Associate a Candidate with a ScreeningRun
- Store overall screening score
- Store candidate rank
- Store hard requirement result

A Candidate must not have duplicate screening results within the same ScreeningRun.

---

### 8. MatchEvidence

Represents evidence explaining how a Candidate matches a specific JobRequirement.

Main responsibilities:

- Associate evidence with a CandidateScreeningResult
- Associate evidence with the exact JobRequirement used
- Store match score
- Store evidence text
- Store optional source reference

MatchEvidence provides historical traceability between screening results and the exact requirement used.

---

### 9. CandidateDecision

Represents a Recruiter's job-specific recruitment decision for a Candidate.

Allowed decision types:

- Shortlist
- OnHold
- Reject

The decision belongs to a specific:

- Job
- Candidate

CandidateDecision is the source of truth for job-specific recruitment decisions.

AI-generated evidence and Recruiter decisions must remain separate.

---

### 10. Interview

Represents an interview associated with a specific Job and Candidate.

Main responsibilities:

- Associate an interview with a Job
- Associate an interview with a Candidate
- Track interview status
- Store interview information
- Track approval/sending/confirmation information when required

An Interview is candidate-specific.

---

### 11. InterviewSlot

Represents a time slot available for an Interview.

Main responsibilities:

- Associate the slot with an Interview
- Store start and end time
- Track availability/booking state
- Support optimistic concurrency

Important rules:

- InterviewSlot must not contain candidate_id.
- Candidate identity is obtained through Interview.
- Slot booking must use transactional concurrency control.
- Booking conflicts return HTTP 409 Conflict.
- There is no reschedule flow in the current scope.

---

### 12. AIProcessingJob

Represents a persistent background AI processing task.

Main responsibilities:

- Identify the processing target
- Track AI job type
- Track processing status
- Persist retry count
- Persist maximum retries
- Track worker ownership
- Support stale job recovery
- Store processing errors

Important fields for worker ownership and recovery include:

- retry_count
- max_retries
- claim_token
- claimed_at

AIProcessingJob state is persisted in PostgreSQL.

Do not rely on in-memory worker state for retry or ownership.
## 7. Domain Relationships & Critical Invariants

### 7.1 Core Relationships

Job has many JobRequirements.

Job has many ScreeningRuns.

Job has many CandidateDecisions.

Job has many Interviews.

Candidate has many Resumes.

Candidate has many CandidateScreeningResults.

Candidate has many CandidateDecisions.

Candidate has many Interviews.

Resume has many ResumeEmbeddings.

ScreeningRun has many CandidateScreeningResults.

CandidateScreeningResult has many MatchEvidence records.

MatchEvidence references the exact JobRequirement used for the screening result.

Interview has many InterviewSlots.

---

### 7.2 Screening Relationship Chain

The screening domain follows this relationship:

Job
    ↓
ScreeningRun
    ↓
CandidateScreeningResult
    ↓
MatchEvidence
    ↓
JobRequirement

This chain must preserve the relationship between:

- the Job being screened
- the screening execution
- the Candidate
- the exact requirement version
- the evidence generated for that requirement

Do not introduce redundant relationships when the relationship can already be derived through the existing domain model.

---

### 7.3 Interview Relationship Chain

The interview domain follows:

Job + Candidate
        ↓
    Interview
        ↓
  InterviewSlot

InterviewSlot belongs to an Interview.

InterviewSlot must not contain candidate_id.

Candidate identity is obtained through the related Interview.

Do not introduce a direct Candidate → InterviewSlot relationship unless explicitly required by the approved architecture.

---

### 7.4 Requirement Versioning Invariant

JobRequirement data used by a completed or historical ScreeningRun must remain immutable.

When requirements are changed:

- historical requirement rows must not be overwritten
- a new requirement version must be created when required
- previous ScreeningRuns must continue to reference the requirements that were used at that time

The exact historical requirement relationship is represented through:

MatchEvidence
    ↓
JobRequirement

ScreeningRun.requirement_version is metadata describing the requirement version used by the screening.

Do not rely on requirement_version alone as the only historical link.

---

### 7.5 Screening History Invariant

Each screening execution is represented by a separate ScreeningRun.

Rerunning screening creates new:

- ScreeningRun
- CandidateScreeningResult
- MatchEvidence

Previous screening results must remain unchanged.

Do not overwrite historical screening results.

There is currently no Delete ScreeningRun feature.

---

### 7.6 Candidate Decision Invariant

CandidateDecision is the source of truth for job-specific recruitment decisions.

Allowed decision types are:

- Shortlist
- OnHold
- Reject

A decision belongs to:

- one Job
- one Candidate
- one Recruiter decision

Candidate.status must not be used as the source of truth for a job-specific decision.

AI-generated screening results and evidence must remain separate from the Recruiter's final CandidateDecision.

---

### 7.7 Candidate Status Invariant

Candidate.status represents a global candidate lifecycle/display state.

It must not be interpreted as:

- the candidate's decision for a specific Job
- the source of truth for Shortlist
- the source of truth for OnHold
- the source of truth for Reject

For job-specific recruitment decisions, use CandidateDecision.

---

### 7.8 Interview Slot Booking Invariant

Interview slot booking must be concurrency-safe.

The booking operation must ensure that:

- the slot is still Available
- the expected version is still current
- the update is atomic

If another request has already booked or changed the slot:

- booking must fail safely
- the API should return HTTP 409 Conflict
- the Candidate must select another available slot

Do not solve concurrent booking using application-level assumptions alone.

---

### 7.9 AI Processing Job Invariant

AIProcessingJob is persistent infrastructure state.

The worker must not rely on in-memory state for:

- retry_count
- job ownership
- processing status

Worker ownership is represented by:

- claim_token
- claimed_at

A worker may finalize a job only when it still owns the claimed job.

A stale worker must not overwrite the result of a newer worker.

---

### 7.10 AI and Human Decision Boundary

AI may:

- extract information
- analyze information
- calculate matching scores
- generate ranking support
- generate evidence
- identify requirement gaps
- assist Recruiter through Copilot

AI must not:

- autonomously Shortlist a Candidate
- autonomously put a Candidate On Hold
- autonomously Reject a Candidate
- make the final recruitment decision
- bypass required Recruiter approval

The Recruiter remains responsible for final recruitment decisions.

---

### 7.11 Interview Automation Invariant

Interview invitation automation must respect human approval.

The expected high-level flow is:

Create Interview
    ↓
Configure Slots
    ↓
Recruiter Approval
    ↓
Automation
    ↓
Gmail / Google Calendar

Automation must not bypass the required Recruiter approval step.

n8n is an integration/orchestration component.

Business logic must not become directly dependent on n8n-specific implementation details.

---

### 7.12 File Storage Invariant

Application and Domain logic must depend on:

IFileStorage

The current implementation is:

LocalFileStorage

Business logic must not directly depend on filesystem-specific APIs or paths.

---

### 7.13 Database Invariant

PostgreSQL is the primary persistence layer.

The database schema defined by DDL v3.1.2 is the authoritative source for:

- table structure
- columns
- constraints
- foreign keys
- indexes
- database-level invariants

Do not change the database schema during feature implementation unless the change is explicitly justified and verified against the Architecture and DDL.

---

### 7.14 Architecture Invariant

CVFlow follows pragmatic Clean Architecture.

Dependency direction:

Domain
    ↑
Application
    ↑
Infrastructure
    ↑
API

Domain must not depend on:

- ASP.NET Core
- Entity Framework Core
- PostgreSQL
- Gemini
- n8n
- Gmail
- Google Calendar
- Local filesystem implementation

Infrastructure implements the required abstractions for external systems and persistence.

---

### 7.15 Scope Invariant

Do not introduce features, entities, infrastructure, or integrations that are outside the approved CVFlow scope.

In particular, do not add:

- AI Interview Bot
- AI voice interview
- autonomous hiring
- automatic recruitment decisions
- Kafka
- RabbitMQ
- microservices
- multi-tenancy
- Redis cluster
- S3
- ClamAV
- complex compliance / Right-to-Erasure

unless explicitly approved as a scope change.