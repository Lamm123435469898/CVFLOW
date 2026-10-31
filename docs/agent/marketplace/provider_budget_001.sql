-- PROPOSAL ONLY. No execution authorized. Account schema is independent of this table.
BEGIN;
DO $$ BEGIN
    IF current_database() <> 'cvflow_verify_mp_cae2e0a47aa84e918782a13037d73883'
       OR current_user <> 'postgres'
       OR NOT EXISTS (SELECT 1 FROM pg_database WHERE datname=current_database()
         AND pg_get_userbyid(datdba)='postgres'
         AND shobj_description(oid,'pg_database')='cvflow-verify-session:cae2e0a47aa84e918782a13037d73883') THEN
        RAISE EXCEPTION 'Owned synthetic schema target required';
    END IF;
END $$;
CREATE TABLE public.provider_request_budgets (
    utc_day date PRIMARY KEY,
    request_limit integer NOT NULL CHECK (request_limit > 0),
    used integer NOT NULL DEFAULT 0 CHECK (used >= 0 AND used <= request_limit)
);
-- Proposed runtime privilege, separately approved: SELECT, INSERT, UPDATE only; no DELETE.
COMMIT;
