SELECT column_name, data_type, is_nullable, column_default 
FROM information_schema.columns 
WHERE table_name = 'job_requirements' AND column_name = 'evaluation_rule';

SELECT column_name, data_type, is_nullable, column_default 
FROM information_schema.columns 
WHERE table_name = 'candidate_screening_results' AND column_name IN ('overall_score', 'hard_requirement_result');

SELECT pg_get_constraintdef(oid)
FROM pg_constraint
WHERE conrelid = 'candidate_screening_results'::regclass
AND contype = 'c';
