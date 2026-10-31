BEGIN;

-- 1. job_requirements
ALTER TABLE job_requirements
ADD COLUMN evaluation_rule JSONB NULL;

-- 2. candidate_screening_results overall_score
ALTER TABLE candidate_screening_results
ALTER COLUMN overall_score DROP DEFAULT,
ALTER COLUMN overall_score DROP NOT NULL;

-- 3. candidate_screening_results hard_requirement_result
ALTER TABLE candidate_screening_results
ALTER COLUMN hard_requirement_result DROP DEFAULT;

ALTER TABLE candidate_screening_results
ALTER COLUMN hard_requirement_result TYPE VARCHAR(20)
USING CASE
    WHEN hard_requirement_result = true THEN 'PASS'
    WHEN hard_requirement_result = false THEN 'FAIL'
END;

ALTER TABLE candidate_screening_results
ADD CONSTRAINT candidate_screening_results_hard_requirement_result_check 
CHECK (hard_requirement_result IN ('PASS', 'FAIL', 'UNKNOWN'));

COMMIT;
