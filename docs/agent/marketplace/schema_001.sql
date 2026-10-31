-- Marketplace extension 001 — SOURCE ONLY, NOT APPLIED.
-- Historical header above describes initial delivery. Applied to cvflow_dev on
-- 2026-10-28; see sprint02_result_2026-10-28.md. Keep fail-closed rerun guards.
-- Apply only after target/schema/backup/grants review. Never run against cvflow_test.
-- Expected existing schema: canonical public.users/jobs/resumes, no extension tables.
BEGIN;
SET LOCAL lock_timeout = '3s';
SET LOCAL statement_timeout = '15s';
DO $gate$
BEGIN
 IF current_database() <> 'cvflow_dev' THEN RAISE EXCEPTION 'Expected cvflow_dev'; END IF;
 IF to_regclass('public.job_publications') IS NOT NULL
 OR to_regclass('public.private_cv_checks') IS NOT NULL
 OR to_regclass('public.job_applications') IS NOT NULL THEN
  RAISE EXCEPTION 'Extension already exists or partial installation requires review';
 END IF;
END $gate$;
-- Exact canonical constraint name; unexpected naming/drift fails instead of guessing.
ALTER TABLE public.users DROP CONSTRAINT users_role_check;
ALTER TABLE public.users ADD CONSTRAINT users_role_check
 CHECK (role IN ('Recruiter','Admin','Candidate'));
CREATE TABLE public.job_publications (
 id uuid PRIMARY KEY,
 job_id uuid NOT NULL UNIQUE REFERENCES public.jobs(id) ON DELETE RESTRICT,
 revision integer NOT NULL CHECK (revision > 0),
 is_public boolean NOT NULL,
 snapshot_json text NOT NULL,
 published_at timestamptz NOT NULL
);
CREATE INDEX ix_job_publications_visible ON public.job_publications(is_public,published_at DESC);
CREATE TABLE public.private_cv_checks (
 id uuid PRIMARY KEY,
 user_id uuid NOT NULL REFERENCES public.users(id) ON DELETE RESTRICT,
 job_id uuid NOT NULL REFERENCES public.jobs(id) ON DELETE RESTRICT,
 publication_revision integer NOT NULL CHECK (publication_revision > 0),
 file_name varchar(200) NOT NULL,
 storage_key text NOT NULL,
 file_hash text NOT NULL,
 result_json text NOT NULL,
 created_at timestamptz NOT NULL
);
CREATE INDEX ix_private_cv_checks_owner ON public.private_cv_checks(user_id,created_at DESC);
CREATE TABLE public.job_applications (
 id uuid PRIMARY KEY,
 user_id uuid NOT NULL REFERENCES public.users(id) ON DELETE RESTRICT,
 job_id uuid NOT NULL REFERENCES public.jobs(id) ON DELETE RESTRICT,
 check_id uuid NOT NULL REFERENCES public.private_cv_checks(id) ON DELETE RESTRICT,
 resume_id uuid NOT NULL UNIQUE REFERENCES public.resumes(id) ON DELETE RESTRICT,
 publication_revision integer NOT NULL CHECK (publication_revision > 0),
 consented_at timestamptz NOT NULL,
 UNIQUE(user_id,job_id)
);
-- Same runtime principal; no role/password/ownership/default-privilege change.
GRANT SELECT,INSERT,UPDATE,DELETE ON public.job_publications,public.private_cv_checks,public.job_applications TO cvflow_dev_app;
COMMIT;
-- Rollback is deliberately not automated: removing Candidate accounts or tables with
-- private checks/applications is destructive. Disable feature first; review/export
-- owned data privately before proposing a separately authorized reverse migration.

