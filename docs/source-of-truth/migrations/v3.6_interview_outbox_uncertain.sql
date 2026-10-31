-- Adds a terminal outbox state for deliveries whose external outcome is ambiguous.
-- Apply only after a separately approved PostgreSQL migration window.
BEGIN;

ALTER TABLE interview_outbox
    DROP CONSTRAINT IF EXISTS interview_outbox_status_check;

ALTER TABLE interview_outbox
    DROP CONSTRAINT IF EXISTS ck_interview_outbox_status;

ALTER TABLE interview_outbox
    ADD CONSTRAINT ck_interview_outbox_status
    CHECK (status IN ('Pending', 'Processing', 'Succeeded', 'Failed', 'Uncertain'));

COMMIT;
