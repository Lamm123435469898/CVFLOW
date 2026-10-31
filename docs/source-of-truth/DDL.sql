-- =============================================================================
-- CVFlow Database DDL Script v3.1.2
-- Implementation Baseline — MVP
--
-- Project:
--   CVFlow — AI-Powered Recruitment and Workflow Automation Platform
--
-- Core Philosophy:
--   "AI assists, Recruiter decides"
--
-- Target RDBMS:
--   PostgreSQL 16+
--
-- Extensions:
--   pgcrypto
--   pgvector
--
-- Architecture:
--   Pragmatic Clean Architecture / .NET 8
--
-- Core Domain Tables:
--   12
--
-- Technical Infrastructure Tables:
--   2
--
-- IMPORTANT:
--   This schema intentionally does NOT introduce:
--     - AI Interview Bot
--     - Autonomous hiring decisions
--     - CandidateDecision.Advance
--     - Interview.Rescheduled
--     - InterviewSlot.candidate_id
--     - Kafka / RabbitMQ
--     - Microservices-specific tables
--     - Multi-tenancy
--     - S3-specific schema
-- =============================================================================


BEGIN;

-- =============================================================================
-- 0. EXTENSIONS
-- =============================================================================

CREATE EXTENSION IF NOT EXISTS "pgcrypto";
CREATE EXTENSION IF NOT EXISTS "vector";


-- =============================================================================
-- 1. CORE DOMAIN TABLES
-- =============================================================================
-- 12 Core Domain Entities
--
-- 0.  User
-- 1.  Job
-- 2.  JobRequirement
-- 3.  Candidate
-- 4.  Resume
-- 5.  ResumeEmbedding
-- 6.  ScreeningRun
-- 7.  CandidateScreeningResult
-- 8.  MatchEvidence
-- 9.  CandidateDecision
-- 10. Interview
-- 11. InterviewSlot
-- 12. AIProcessingJob
-- =============================================================================

-- -----------------------------------------------------------------------------
-- 1.0 USER
-- -----------------------------------------------------------------------------
-- Represents an authenticated user (Recruiter/Admin).
-- -----------------------------------------------------------------------------
CREATE TABLE IF NOT EXISTS users (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    email VARCHAR(255) NOT NULL UNIQUE,
    password_hash VARCHAR(255) NOT NULL,
    role VARCHAR(50) NOT NULL DEFAULT 'Recruiter'
        CHECK (role IN ('Recruiter', 'Admin')),
    is_active BOOLEAN NOT NULL DEFAULT TRUE,
    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP
);


-- -----------------------------------------------------------------------------
-- 1.1 JOB
-- -----------------------------------------------------------------------------
-- Represents a recruitment position.
--
-- Job owns:
--   JobRequirement
--   ScreeningRun
--   CandidateDecision
--   Interview
--
-- NOTE:
--   created_by is the authenticated recruiter identity.
--   Actual authorization is enforced at application/API layer.
-- -----------------------------------------------------------------------------

CREATE TABLE IF NOT EXISTS jobs (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),

    title VARCHAR(255) NOT NULL,

    department VARCHAR(100),

    description TEXT,

    status VARCHAR(50) NOT NULL DEFAULT 'Draft'
        CHECK (
            status IN (
                'Draft',
                'Published',
                'Closed',
                'Archived'
            )
        ),

    created_by UUID,

    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,

    updated_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP
);


-- -----------------------------------------------------------------------------
-- 1.2 JOB REQUIREMENT
-- -----------------------------------------------------------------------------
-- Structured recruitment requirement extracted from a Job Description.
--
-- Requirement history is preserved through immutable/versioned rows.
--
-- IMPORTANT:
--   Once a requirement row is used by a historical ScreeningRun,
--   application logic must not update that historical row in-place.
--
--   Requirement edits create a new requirement version/set.
--
-- Historical traceability:
--
--   ScreeningRun.requirement_version
--           +
--   MatchEvidence.job_requirement_id
--
-- Application layer MUST ensure that MatchEvidence references a requirement
-- belonging to the same Job and requirement version used by the ScreeningRun.
-- -----------------------------------------------------------------------------

CREATE TABLE IF NOT EXISTS job_requirements (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),

    job_id UUID NOT NULL
        REFERENCES jobs(id)
        ON DELETE RESTRICT,

    category VARCHAR(100) NOT NULL,

    requirement TEXT NOT NULL,

    is_hard_requirement BOOLEAN NOT NULL DEFAULT FALSE,

    evaluation_rule JSONB NULL,

    is_confirmed BOOLEAN NOT NULL DEFAULT FALSE,

    version INT NOT NULL DEFAULT 1
        CHECK (version > 0),

    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,

    updated_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP
);


-- -----------------------------------------------------------------------------
-- 1.3 CANDIDATE
-- -----------------------------------------------------------------------------
-- Represents a global candidate profile.
--
-- IMPORTANT:
--   Candidate.status is GLOBAL lifecycle/display state.
--
--   It is NOT the source of truth for Job-specific recruitment decisions.
--
--   Job-specific:
--       Shortlist
--       OnHold
--       Reject
--
--   are stored in CandidateDecision.
-- -----------------------------------------------------------------------------

CREATE TABLE IF NOT EXISTS candidates (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),

    full_name VARCHAR(255) NOT NULL,

    email VARCHAR(255) NOT NULL,

    phone VARCHAR(50),

    education JSONB NOT NULL DEFAULT '[]'::jsonb,

    experience JSONB NOT NULL DEFAULT '[]'::jsonb,

    skills JSONB NOT NULL DEFAULT '[]'::jsonb,

    status VARCHAR(50) NOT NULL DEFAULT 'New'
        CHECK (
            status IN (
                'New',
                'Screened',
                'Shortlisted',
                'OnHold',
                'Rejected',
                'Interviewing',
                'Offered',
                'Hired'
            )
        ),

    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,

    updated_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP
);


-- -----------------------------------------------------------------------------
-- 1.4 RESUME
-- -----------------------------------------------------------------------------
-- Represents an uploaded candidate resume.
--
-- File storage is abstracted through:
--
--   IFileStorage
--       |
--       +-- LocalFileStorage (MVP)
--
-- storage_key is provider-neutral and MUST NOT be treated as an S3-specific
-- field.
-- -----------------------------------------------------------------------------

CREATE TABLE IF NOT EXISTS resumes (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),

    candidate_id UUID NULL
        REFERENCES candidates(id)
        ON DELETE RESTRICT,

    job_id UUID NOT NULL
        REFERENCES jobs(id)
        ON DELETE RESTRICT,

    file_name VARCHAR(255) NOT NULL,

    storage_key VARCHAR(500) NOT NULL,

    file_hash VARCHAR(64) NOT NULL,

    parsing_status VARCHAR(50) NOT NULL DEFAULT 'Pending'
        CHECK (
            parsing_status IN (
                'Pending',
                'Processing',
                'Parsed',
                'Failed'
            )
        ),

    parsed_text TEXT,

    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,

    updated_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP
);


-- -----------------------------------------------------------------------------
-- 1.5 RESUME EMBEDDING
-- -----------------------------------------------------------------------------
-- Stores chunked resume content and vector embeddings.
--
-- Current MVP embedding dimension:
--   768
--
-- Vector search:
--   cosine similarity
--
-- Index:
--   HNSW
-- -----------------------------------------------------------------------------

CREATE TABLE IF NOT EXISTS resume_embeddings (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),

    resume_id UUID NOT NULL
        REFERENCES resumes(id)
        ON DELETE CASCADE,

    chunk_index INT NOT NULL
        CHECK (chunk_index >= 0),

    content TEXT NOT NULL,

    embedding vector(768) NOT NULL,

    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,

    CONSTRAINT unique_resume_chunk
        UNIQUE (resume_id, chunk_index)
);


-- -----------------------------------------------------------------------------
-- 1.6 SCREENING RUN
-- -----------------------------------------------------------------------------
-- Represents one execution of candidate screening for a Job.
--
-- Every new screening execution creates a new ScreeningRun.
--
-- Historical ScreeningRuns are preserved.
--
-- Lifecycle:
--
--   Pending
--      |
--      v
--   Processing
--      |
--      +------> Completed
--      |
--      +------> Failed
--
-- IMPORTANT:
--   Default MUST be Pending because screening can be processed asynchronously.
-- -----------------------------------------------------------------------------

CREATE TABLE IF NOT EXISTS screening_runs (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),

    job_id UUID NOT NULL
        REFERENCES jobs(id)
        ON DELETE RESTRICT,

    requirement_version INT NOT NULL DEFAULT 1
        CHECK (requirement_version > 0),

    status VARCHAR(50) NOT NULL DEFAULT 'Pending'
        CHECK (
            status IN (
                'Pending',
                'Processing',
                'Completed',
                'Failed'
            )
        ),

    created_by UUID,

    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,

    updated_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP
);


-- -----------------------------------------------------------------------------
-- 1.7 CANDIDATE SCREENING RESULT
-- -----------------------------------------------------------------------------
-- Stores the screening result of one Candidate within one ScreeningRun.
--
-- Historical runs are preserved.
--
-- One candidate can appear only once per ScreeningRun.
-- -----------------------------------------------------------------------------

CREATE TABLE IF NOT EXISTS candidate_screening_results (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),

    screening_run_id UUID NOT NULL
        REFERENCES screening_runs(id)
        ON DELETE CASCADE,

    candidate_id UUID NOT NULL
        REFERENCES candidates(id)
        ON DELETE RESTRICT,

    overall_score NUMERIC(5,2) NULL
        CHECK (
            overall_score >= 0
            AND overall_score <= 100
        ),

    rank INT
        CHECK (rank IS NULL OR rank > 0),

    hard_requirement_result VARCHAR(20) NOT NULL
        CHECK (
            hard_requirement_result IN ('PASS', 'FAIL', 'UNKNOWN')
        ),

    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,

    CONSTRAINT unique_run_candidate
        UNIQUE (screening_run_id, candidate_id)
);


-- -----------------------------------------------------------------------------
-- 1.8 MATCH EVIDENCE
-- -----------------------------------------------------------------------------
-- Granular evidence explaining how a Candidate matches a JobRequirement.
--
-- Historical traceability:
--
--   MatchEvidence.job_requirement_id
--       |
--       v
--   Exact JobRequirement historical row
--
-- Application layer MUST validate that the referenced requirement:
--   1. belongs to the same Job as the ScreeningRun;
--   2. belongs to the requirement version used by the ScreeningRun.
-- -----------------------------------------------------------------------------

CREATE TABLE IF NOT EXISTS match_evidence (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),

    result_id UUID NOT NULL
        REFERENCES candidate_screening_results(id)
        ON DELETE CASCADE,

    job_requirement_id UUID NOT NULL
        REFERENCES job_requirements(id)
        ON DELETE RESTRICT,

    evidence_text TEXT,

    source_reference VARCHAR(255),

    semantic_similarity DOUBLE PRECISION NOT NULL,

    score NUMERIC(5,2) NULL,

    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,

    CONSTRAINT unique_result_requirement
        UNIQUE (result_id, job_requirement_id),

    CONSTRAINT match_evidence_score_check
        CHECK (
            score IS NULL
            OR (score >= 0 AND score <= 100)
        ),

    CONSTRAINT match_evidence_semantic_similarity_check
        CHECK (
            semantic_similarity >= -1
            AND semantic_similarity <= 1
        )
);


-- -----------------------------------------------------------------------------
-- 1.8.5 CANDIDATE REQUIREMENT EVALUATION
-- -----------------------------------------------------------------------------
-- Persists per-requirement HardFilter evaluation produced during ScreeningRun.
--
-- IMPORTANT:
--   FAIL candidates intentionally have zero MatchEvidence rows, so this table
--   is the authoritative storage for hard-filter state.
-- -----------------------------------------------------------------------------

CREATE TABLE IF NOT EXISTS candidate_requirement_evaluations (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),

    candidate_screening_result_id UUID NOT NULL
        REFERENCES candidate_screening_results(id)
        ON DELETE CASCADE,

    job_requirement_id UUID NOT NULL
        REFERENCES job_requirements(id)
        ON DELETE RESTRICT,

    status VARCHAR(50) NOT NULL
        CHECK (
            status IN ('PASS', 'FAIL', 'UNKNOWN')
        ),

    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,

    updated_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,

    CONSTRAINT idx_cand_req_eval_result_req
        UNIQUE (candidate_screening_result_id, job_requirement_id)
);


-- -----------------------------------------------------------------------------
-- 1.9 CANDIDATE DECISION
-- -----------------------------------------------------------------------------
-- Records recruiter decisions for a Candidate against a Job.
--
-- SOURCE OF TRUTH for Job-specific recruitment decisions.
--
-- Allowed:
--   Shortlist
--   OnHold
--   Reject
--
-- Explicitly NOT supported:
--   Advance
--
-- evidence_snapshot preserves the evidence/context available when the
-- recruiter made the decision.
-- -----------------------------------------------------------------------------

CREATE TABLE IF NOT EXISTS candidate_decisions (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),

    candidate_id UUID NOT NULL
        REFERENCES candidates(id)
        ON DELETE RESTRICT,

    job_id UUID NOT NULL
        REFERENCES jobs(id)
        ON DELETE RESTRICT,

    user_id UUID NOT NULL
        REFERENCES users(id)
        ON DELETE RESTRICT,

    decision_type VARCHAR(50) NOT NULL
        CHECK (
            decision_type IN (
                'Shortlist',
                'OnHold',
                'Reject'
            )
        ),

    evidence_snapshot JSONB NOT NULL DEFAULT '{}'::jsonb,

    notes TEXT,

    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP
);


-- -----------------------------------------------------------------------------
-- 1.10 INTERVIEW
-- -----------------------------------------------------------------------------
-- Candidate-specific interview for a Job.
--
-- Lifecycle:
--
--   Scheduled
--   Completed
--   Cancelled
--
-- Explicitly NOT supported:
--   Rescheduled
--
-- Candidate is attached to the Interview, not InterviewSlot.
-- -----------------------------------------------------------------------------

CREATE TABLE IF NOT EXISTS interviews (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),

    candidate_id UUID NOT NULL
        REFERENCES candidates(id)
        ON DELETE RESTRICT,

    job_id UUID NOT NULL
        REFERENCES jobs(id)
        ON DELETE RESTRICT,

    status VARCHAR(50) NOT NULL DEFAULT 'Scheduled'
        CHECK (
            status IN (
                'Scheduled',
                'Completed',
                'Cancelled'
            )
        ),

    approval_status VARCHAR(50) NOT NULL DEFAULT 'Draft'
        CHECK (
            approval_status IN (
                'Draft',
                'Approved'
            )
        ),

    calendar_event_id VARCHAR(255),

    meeting_url TEXT,

    created_by UUID,

    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,

    updated_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP
);


-- -----------------------------------------------------------------------------
-- 1.11 INTERVIEW SLOT
-- -----------------------------------------------------------------------------
-- Represents an available/booked/cancelled time slot for an Interview.
--
-- IMPORTANT:
--   candidate_id is intentionally NOT stored here.
--
-- Candidate is derived through:
--
--   InterviewSlot
--       -> Interview
--           -> Candidate
--
-- Optimistic concurrency:
--
--   version
--
-- Booking must verify:
--   status = Available
--   version = expected version
-- -----------------------------------------------------------------------------

CREATE TABLE IF NOT EXISTS interview_slots (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),

    interview_id UUID NOT NULL
        REFERENCES interviews(id)
        ON DELETE CASCADE,

    start_time TIMESTAMPTZ NOT NULL,

    end_time TIMESTAMPTZ NOT NULL,

    status VARCHAR(50) NOT NULL DEFAULT 'Available'
        CHECK (
            status IN (
                'Available',
                'Booked',
                'Cancelled'
            )
        ),

    version INT NOT NULL DEFAULT 1
        CHECK (version > 0),

    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,

    updated_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,

    CONSTRAINT valid_slot_time
        CHECK (end_time > start_time)
);


-- -----------------------------------------------------------------------------
-- 1.12 AI PROCESSING JOB
-- -----------------------------------------------------------------------------
-- Persistent asynchronous processing queue.
--
-- Worker ownership is represented by:
--
--   claim_token
--   claimed_at
--
-- Lifecycle:
--
--   Pending
--      |
--      v
--   Processing
--      |
--      +----> Completed
--      |
--      +----> Pending (retry)
--      |
--      +----> DLQ
--
-- Stale Processing jobs can be returned to Pending after the configured
-- timeout by the application worker/recovery task.
--
-- IMPORTANT:
--   The database schema stores the state required for atomic claim,
--   ownership verification, retry and stale recovery.
--
--   The actual transaction boundary and worker algorithm are application
--   responsibilities defined in the Architecture Specification.
-- -----------------------------------------------------------------------------

CREATE TABLE IF NOT EXISTS ai_processing_jobs (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),

    entity_type VARCHAR(50) NOT NULL
        CHECK (
            entity_type IN (
                'Job',
                'Resume',
                'Candidate',
                'ScreeningRun'
            )
        ),

    entity_id UUID NOT NULL,

    job_type VARCHAR(50) NOT NULL,

    payload JSONB NOT NULL DEFAULT '{}'::jsonb,

    status VARCHAR(50) NOT NULL DEFAULT 'Pending'
        CHECK (
            status IN (
                'Pending',
                'Processing',
                'Completed',
                'Failed',
                'DLQ'
            )
        ),

    retry_count INT NOT NULL DEFAULT 0
        CHECK (retry_count >= 0),

    max_retries INT NOT NULL DEFAULT 3
        CHECK (max_retries >= 0),

    claim_token VARCHAR(100),

    claimed_at TIMESTAMPTZ,

    error_message TEXT,

    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,

    updated_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP
);


-- -----------------------------------------------------------------------------
-- 1.13 INTERVIEW OUTBOX
-- -----------------------------------------------------------------------------
-- Durable queue for CVFlow -> n8n interview automation delivery.
-- Ensures reliable dispatch of interview invitations upon recruiter approval.
-- -----------------------------------------------------------------------------

CREATE TABLE IF NOT EXISTS interview_outbox (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),

    interview_id UUID NOT NULL
        REFERENCES interviews(id)
        ON DELETE CASCADE,

    event_type VARCHAR(100) NOT NULL,

    idempotency_key VARCHAR(255) NOT NULL UNIQUE,

    payload JSONB NOT NULL DEFAULT '{}'::jsonb,

    status VARCHAR(50) NOT NULL DEFAULT 'Pending',

    attempt_count INT NOT NULL DEFAULT 0
        CHECK (attempt_count >= 0),

    next_attempt_at TIMESTAMPTZ,

    last_error TEXT,

    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,

    processed_at TIMESTAMPTZ,

    CONSTRAINT ck_interview_outbox_status CHECK (
        status IN ('Pending', 'Processing', 'Succeeded', 'Failed', 'Uncertain')
    )
);


-- =============================================================================
-- 2. TECHNICAL INFRASTRUCTURE TABLES
-- =============================================================================


-- -----------------------------------------------------------------------------
-- 2.1 PROCESSED WEBHOOK EVENTS
-- -----------------------------------------------------------------------------
-- Infrastructure persistence for webhook idempotency.
--
-- idempotency_key is UNIQUE and therefore already has a unique index.
--
-- Retention:
--   24 hours
--
-- IMPORTANT:
--   24-hour retention is enforced by an application/background cleanup task,
--   not by this table definition itself.
-- -----------------------------------------------------------------------------

CREATE TABLE IF NOT EXISTS processed_webhook_events (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),

    idempotency_key VARCHAR(255) NOT NULL UNIQUE,

    event_type VARCHAR(100) NOT NULL,

    payload JSONB NOT NULL DEFAULT '{}'::jsonb,

    processed_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP
);


-- -----------------------------------------------------------------------------
-- 2.2 AUDIT LOGS
-- -----------------------------------------------------------------------------
-- Infrastructure audit persistence.
--
-- This table is NOT a Core Domain Entity.
-- -----------------------------------------------------------------------------

CREATE TABLE IF NOT EXISTS audit_logs (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),

    user_id UUID,

    action VARCHAR(100) NOT NULL,

    entity_name VARCHAR(100) NOT NULL,

    entity_id UUID NOT NULL,

    changes JSONB NOT NULL DEFAULT '{}'::jsonb,

    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP
);


-- =============================================================================
-- 3. INDEXES
-- =============================================================================


-- -----------------------------------------------------------------------------
-- 3.1 VECTOR INDEX
-- -----------------------------------------------------------------------------
-- HNSW index for cosine similarity.
-- -----------------------------------------------------------------------------

CREATE INDEX IF NOT EXISTS idx_resume_embeddings_hnsw
ON resume_embeddings
USING hnsw (embedding vector_cosine_ops)
WITH (
    m = 16,
    ef_construction = 64
);


-- -----------------------------------------------------------------------------
-- 3.2 FOREIGN KEY INDEXES
-- -----------------------------------------------------------------------------
-- 13 FK indexes corresponding to the core FK relationships.
-- -----------------------------------------------------------------------------

CREATE INDEX IF NOT EXISTS idx_job_requirements_job_id
ON job_requirements(job_id);

CREATE INDEX IF NOT EXISTS idx_resumes_job_id
ON resumes(job_id);

CREATE INDEX IF NOT EXISTS idx_resumes_candidate_id
ON resumes(candidate_id);

CREATE INDEX IF NOT EXISTS idx_resume_embeddings_resume_id
ON resume_embeddings(resume_id);

CREATE INDEX IF NOT EXISTS idx_screening_runs_job_id
ON screening_runs(job_id);

CREATE INDEX IF NOT EXISTS idx_candidate_screening_results_run
ON candidate_screening_results(screening_run_id);

CREATE INDEX IF NOT EXISTS idx_candidate_screening_results_candidate
ON candidate_screening_results(candidate_id);

CREATE INDEX IF NOT EXISTS idx_match_evidence_result
ON match_evidence(result_id);

CREATE INDEX IF NOT EXISTS idx_match_evidence_req
ON match_evidence(job_requirement_id);

CREATE INDEX IF NOT EXISTS idx_candidate_decisions_candidate
ON candidate_decisions(candidate_id);

CREATE INDEX IF NOT EXISTS idx_candidate_decisions_job
ON candidate_decisions(job_id);

CREATE INDEX IF NOT EXISTS idx_interviews_candidate
ON interviews(candidate_id);

CREATE INDEX IF NOT EXISTS idx_interviews_job
ON interviews(job_id);

CREATE INDEX IF NOT EXISTS idx_interview_slots_interview
ON interview_slots(interview_id);

CREATE INDEX IF NOT EXISTS idx_interview_outbox_interview
ON interview_outbox(interview_id);


-- -----------------------------------------------------------------------------
-- 3.3 AI PROCESSING QUEUE INDEX
-- -----------------------------------------------------------------------------
-- Supports worker discovery of Pending jobs and stale Processing jobs.
-- -----------------------------------------------------------------------------

CREATE INDEX IF NOT EXISTS idx_ai_processing_jobs_queue
ON ai_processing_jobs(status, created_at)
WHERE status IN ('Pending', 'Processing');


-- -----------------------------------------------------------------------------
-- 3.4 INTERVIEW SLOT BOOKING INDEX
-- -----------------------------------------------------------------------------

CREATE INDEX IF NOT EXISTS idx_interview_slots_booking
ON interview_slots(status, start_time);


-- -----------------------------------------------------------------------------
-- 3.5 INTERVIEW OUTBOX QUEUE INDEX
-- -----------------------------------------------------------------------------
-- Supports worker discovery of outbox events ready for dispatch.
-- -----------------------------------------------------------------------------

CREATE INDEX IF NOT EXISTS idx_interview_outbox_queue
ON interview_outbox(status, next_attempt_at)
WHERE status IN ('Pending', 'Processing', 'Failed');


-- =============================================================================
-- 4. OPTIONAL / SUPPORTING INDEXES
-- =============================================================================
-- These indexes support common application lookups without duplicating indexes
-- already provided by UNIQUE constraints.
-- =============================================================================

CREATE INDEX IF NOT EXISTS idx_jobs_created_by
ON jobs(created_by);

CREATE INDEX IF NOT EXISTS idx_candidates_email
ON candidates(email);

CREATE INDEX IF NOT EXISTS idx_resumes_file_hash
ON resumes(file_hash);

CREATE INDEX IF NOT EXISTS idx_ai_processing_jobs_entity
ON ai_processing_jobs(entity_type, entity_id);


-- =============================================================================
-- 5. COMMIT
-- =============================================================================

COMMIT;


-- =============================================================================
-- END OF CVFlow DDL v3.1.2
-- =============================================================================
