-- =============================================================================
-- Migration: v3.4_candidate_requirement_evaluations.sql
-- Description: Adds candidate_requirement_evaluations table (Task020P)
-- =============================================================================

BEGIN;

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

COMMIT;
