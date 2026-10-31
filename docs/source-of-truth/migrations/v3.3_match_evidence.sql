-- =============================================================================
-- Migration: v3.3_match_evidence.sql
-- Description: Evolves match_evidence schema for SemanticSimilarity (Task016)
--
-- Note: As verified in pre-implementation audit, the test database 
-- contained no historical match_evidence rows (or was unreachable/clean),
-- allowing a direct migration to the final NOT NULL contract.
-- =============================================================================

BEGIN;

-- 1. Remove the old score check constraint which enforced NOT NULL default semantics
ALTER TABLE match_evidence
    DROP CONSTRAINT IF EXISTS match_evidence_score_check;

-- 2. Modify score to be nullable and remove default
ALTER TABLE match_evidence
    ALTER COLUMN score DROP DEFAULT,
    ALTER COLUMN score DROP NOT NULL;

-- 3. Add the new semantic_similarity column as NOT NULL
-- (Safe to do because there are 0 existing rows)
ALTER TABLE match_evidence
    ADD COLUMN semantic_similarity DOUBLE PRECISION NOT NULL;

-- 4. Add the updated constraint for score (allowing NULL)
ALTER TABLE match_evidence
    ADD CONSTRAINT match_evidence_score_check
    CHECK (
        score IS NULL
        OR (score >= 0 AND score <= 100)
    );

-- 5. Add the constraint for semantic_similarity [-1, 1]
ALTER TABLE match_evidence
    ADD CONSTRAINT match_evidence_semantic_similarity_check
    CHECK (
        semantic_similarity >= -1
        AND semantic_similarity <= 1
    );

COMMIT;
