-- PROPOSAL ONLY. Not installed by the application. No backfill of existing users.
-- Separate target/schema/backup/privilege approval and metadata review required before execution.
BEGIN;
DO $$ BEGIN
    IF current_database() <> 'cvflow_verify_mp_cae2e0a47aa84e918782a13037d73883'
       OR current_user <> 'postgres'
       OR current_setting('server_version_num')::int / 10000 <> 16
       OR NOT EXISTS (SELECT 1 FROM pg_database WHERE datname=current_database()
           AND pg_get_userbyid(datdba)='postgres'
           AND shobj_description(oid,'pg_database')='cvflow-verify-session:cae2e0a47aa84e918782a13037d73883') THEN
        RAISE EXCEPTION 'Owned synthetic schema target required';
    END IF;
END $$;
CREATE TABLE public.account_verification (
    user_id uuid PRIMARY KEY REFERENCES public.users(id) ON DELETE RESTRICT,
    email_snapshot text NOT NULL,
    email_verified_at timestamptz NULL
);
CREATE TABLE public.account_action_tokens (
    id uuid PRIMARY KEY,
    user_id uuid NOT NULL REFERENCES public.users(id) ON DELETE RESTRICT,
    purpose text NOT NULL CHECK (purpose IN ('VerifyEmail','ResetPassword')),
    digest bytea NOT NULL CHECK (octet_length(digest)=32),
    email_snapshot text NOT NULL,
    version_snapshot timestamptz NOT NULL,
    created_at timestamptz NOT NULL,
    expires_at timestamptz NOT NULL,
    consumed_at timestamptz NULL,
    CHECK (expires_at > created_at),
    CHECK (consumed_at IS NULL OR consumed_at >= created_at)
);
CREATE INDEX account_action_tokens_user_time ON public.account_action_tokens(user_id,created_at);
-- No grants, password changes, deletes, scheduled cleanup or automatic installation.
COMMIT;
