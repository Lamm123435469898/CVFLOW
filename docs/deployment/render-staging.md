# Render staging deployment

This blueprint deploys the React frontend and ASP.NET API together as one Docker
web service. The browser uses same-origin `/api` requests. It references an
existing PostgreSQL database through the `DATABASE_URL` secret; it does not
create a database or apply schema changes.

## Before deploying

1. Create a dedicated, empty staging database in the same Render region
   (Singapore). Never use a development or production database.
2. Confirm that the database supports the PostgreSQL `vector` extension used by
   CVFlow.
3. Review the current database schema against
   `docs/source-of-truth/DDL.sql` and the ordered migrations in
   `docs/source-of-truth/migrations/`. The project does not currently run EF
   migrations at startup. For a database initialized from the prior DDL, apply
   `v3.7_marketplace.sql` after verifying the target and that its three
   marketplace tables are absent. Do not deploy the API against an
   uninitialized or partially initialized database.
4. In Render, create a Blueprint from this repository's `main` branch and
   review the planned service and free plan before applying it.
5. Enter the staging database's internal PostgreSQL URL directly in Render as
   `DATABASE_URL`. Do not paste it into source, logs, or chat. The API converts
   PostgreSQL URL credentials into an SSL-required Npgsql connection string in
   memory.
6. Keep `Workers__Enabled=false` and `N8n__IsEnabled=false` for the first
   deployment. No interview events will be dispatched until a separate,
   durable n8n receiver is deployed and explicitly configured.
7. Recruiter accounts must be provisioned through a private, controlled
   operation. Do not add a public recruiter-registration endpoint for staging
   administration. Use synthetic accounts and credentials only.

## Interview automation staging preparation

The current Blueprint deploys only the CVFlow web service. It does not deploy
n8n or an automation receiver. The source-only receiver is under
`tools/n8n/receiver`; its PostgreSQL inbox schema is
`integrations/n8n/postgres/001_inbox.sql`. Neither has been deployed or applied.

### Temporary synthetic demo on the existing Free database

For a short teacher demo only, a separate PostgreSQL logical database can be
created inside the existing `CVFlow` Render Postgres instance. Render documents
creating additional databases with `CREATE DATABASE`; this does not create an
independent instance. It shares the same CPU, memory, availability, and Free
expiry. The dashboard currently reports that the Free instance expires on
November 30, 2026. Do not use this arrangement for production or real
candidate/provider data.

For the approved temporary demo, the local helper
`tools/n8n/provision-render-demo-db.cjs` creates the dedicated database and
login, applies the inbox schema, seeds the two synthetic fixtures, applies
function-only demo grants, and verifies the resulting permissions. Run it from
an interactive terminal with `node tools/n8n/provision-render-demo-db.cjs`.
Copy the external connection URL from Render directly into its hidden prompt;
choose a unique 32-character-or-longer printable-ASCII demo-role password and
enter it at the second hidden prompt. The helper accepts only the Render host and source
database currently confirmed in the dashboard, requires database/role creation
privileges, uses verified TLS, and prints no credentials or plaintext password
in SQL. It stops rather than overwriting an existing target database or role.
If it reports that a target was created before a later step failed, inspect
that database before retrying.

Configure n8n with the internal database host in Render, database
`cvflow_automation_staging`, user `cvflow_automation_demo`, and the same
password; do not use CVFlow's application credential.

Configure the receiver with the same isolated database and set
`AUTOMATION_DATABASE_SSL_VERIFY=false` for Render's self-signed internal
PostgreSQL certificate. TLS remains enabled; this setting only disables
certificate verification for this isolated staging endpoint.

### Render n8n demo service

The temporary manual-only demo is deployed as the image-backed Render web
service `cvflow-n8n-demo` using the pinned `n8nio/n8n:2.22.6` image in
Singapore on the Free plan. It stores n8n state in the isolated logical
database above; the database encryption key is configured as a Render-managed
secret. For this Render internal Postgres endpoint, TLS is enabled with
`DB_POSTGRESDB_SSL_ENABLED=true` and
`DB_POSTGRESDB_SSL_REJECT_UNAUTHORIZED=false` because Render's internal
Postgres certificate is self-signed. This requires TLS while accepting that
internal certificate; do not turn TLS off or use this configuration for an
untrusted external database.

The service is public at `https://cvflow-n8n-demo.onrender.com`; complete the
n8n owner-account setup directly in the browser with a unique, strong
password. Do not share that password or n8n session cookies. This account is
the editor login, not a workflow activation approval. Free instances can sleep
after inactivity and have only 512 MB RAM; no ping keep-alive is configured.
The deployment is a short synthetic demo, not an always-on or production
automation service.

If provisioning reports that the database or role already exists, do not rerun
the create mode. Run
`node tools/n8n/provision-render-demo-db.cjs --inspect` and provide only the
external source URL at its hidden prompt. This mode is read-only and prints
only existence, fixture readiness, and permission booleans; it never prints
connection details or event payloads.

If inspection shows `demoRoleCanCreateN8nTables: false` while the schema,
fixtures, function execution, and no-direct-table-read checks pass, run
`node tools/n8n/provision-render-demo-db.cjs --grant-n8n-schema`. It grants
only `USAGE, CREATE` on `public` to the demo runtime role and verifies the role
still cannot read the automation inbox tables directly.

If the demo-role password is unavailable, run
`node tools/n8n/provision-render-demo-db.cjs --reset-demo-password`. Enter a
new unique printable-ASCII password twice at the hidden prompts, then enter
that same password directly into Render's `DB_POSTGRESDB_PASSWORD` environment
field. The helper validates the source and target names, requires role-admin
privileges, and stores a SCRAM verifier rather than plaintext.

The manual-only worker is
`integrations/n8n/03-durable-fake-effect-worker.json`; all effects are fake,
bound to fixed `.invalid` synthetic fixtures, and no Gmail, Calendar, or
callback HTTP request is made. The workflow is inactive by default. Each SQL
file fails closed if run against the wrong database. Import the worker but
leave it inactive; configure its Postgres credential and trigger manually only
after database setup is verified. This demo does not deploy the receiver or
enable CVFlow dispatch, and does not authorize real provider effects.

Before any automation staging rollout:

1. Provision a **separate managed PostgreSQL database** for automation in the
   same approved region. Do not reuse CVFlow's `DATABASE_URL`. Require TLS and
   provider encryption at rest, and confirm provider query logs do not retain
   bound payload values.
2. Apply the automation schema once to the verified automation database using a
   private database session. The schema stores recipient email and invitation
   bearer links temporarily: payloads expire after 30 days and are removed
   after all effects succeed; event identity hashes remain 90 days. Unresolved
   effects require reconciliation and are not automatically resent.
3. Create distinct receiver, n8n runtime, and maintenance database roles. Grant
   the receiver role only schema usage and `EXECUTE` on `accept_event`; grant
   n8n only `claim_next_effect`, `complete_effect`, `mark_effect_uncertain`,
   `fail_effect`, and `recover_expired_effect_leases` as needed. Grant the
   maintenance role only `expire_payloads_and_purge_dedup`. Do not grant direct
   table access.
   The SQL migration intentionally revokes `PUBLIC`; it does not create login
   roles or grant access.
4. Configure a separate Render receiver web service using the service template
   at `tools/n8n/receiver/render-service.yaml`. The template uses
   `tools/n8n` as the Docker context and `receiver/Dockerfile` so the image
   includes the shared event-identity module (or use an equivalent Node 22,
   `npm ci`, `npm start` configuration), and
   `/healthz/readiness`. Store `AUTOMATION_DATABASE_URL`,
   `AUTOMATION_DATABASE_NAME` (must match the dedicated database name),
   `CVFLOW_N8N_WEBHOOK_SECRET`, and `CVFLOW_PUBLIC_BASE_URL` as Render-managed
   secrets/settings. The receiver refuses database names outside the
   `cvflow_automation_<environment>` naming pattern and forces verified TLS.
   Never put their values in source or chat.
5. Configure n8n to use the same dedicated automation database with its
   restricted runtime role. The Gmail and Calendar branches remain fake until
   separate OAuth/mailbox approval. Callback signing and outbound callback
   delivery still require a separately reviewed implementation.
6. Only after database-backed acceptance/recovery tests and staging rehearsal
   pass should the CVFlow API's `N8n__WebhookUrl` point at the receiver. Keep
   `Workers__Enabled=false` and `N8n__IsEnabled=false` until an explicit
   activation approval. This preparation does not authorize applying migrations,
   deploying a receiver/n8n service, or sending email/calendar events.

### Recruiter Automation button path

The recruiter-facing **Phê duyệt và xếp hàng** button in the interview panel is
the automation trigger. It does not call n8n from the browser:

1. The button calls `POST /api/interviews/{interviewId}/approve`.
2. The API authorizes the recruiter, approves the interview, and writes an
   `InterviewApproved` outbox event in the same persistence operation.
3. When workers are enabled, `InterviewOutboxDispatcherWorker` claims the event,
   verifies the candidate is still shortlisted, adds the invitation URL and
   recipient email, then sends the signed envelope to
   `/webhook/cvflow/interview-events` on the staging receiver.
4. The receiver durably accepts or deduplicates the event and returns HTTP 200
   with `accepted: true` and the matching `eventId`. Any ambiguous result is
   recorded as uncertain; the UI must not claim that email or calendar work
   completed.

The root Render blueprint exposes the required `N8n__WebhookUrl`,
`N8n__WebhookSecret`, `N8n__PublicBaseUrl`, and replay-window settings as
managed environment values. Set `N8n__WebhookUrl` to the deployed receiver
endpoint (`https://<receiver-service>/webhook/cvflow/interview-events`) and
`N8n__PublicBaseUrl` to the CVFlow staging origin. Keep both
`Workers__Enabled=false` and `N8n__IsEnabled=false` until the receiver and
database-backed acceptance tests have passed and activation has been
explicitly approved.

The generated JWT and interview-token secrets are independent Render-managed
values. Rotating either invalidates existing sessions or invitation links.

## Staging limitations

- The free web service may sleep when idle. Treat this as a staging/demo
  environment, not an always-on automation worker.
- Uploaded CV files are written under `/tmp/cvflow-storage`. The free service
  filesystem is ephemeral; do not use real candidate documents. Persistent
  uploads need approved object storage or a persistent disk.
- A free Render PostgreSQL instance may have provider-defined expiry, storage,
  and backup limits. Confirm current terms in Render before relying on it.
- The health endpoint checks that the web process is responding; it does not
  prove database schema readiness or n8n delivery.
- A ready receiver health check proves connectivity only; it does not prove
  inbox function privileges, n8n effect processing, Gmail delivery, or callback
  correctness.

## Manual verification

After deployment, verify `https://<service>.onrender.com/healthz` returns HTTP
200, load the frontend, and confirm API requests remain same-origin. Exercise
only synthetic staging data until database initialization, durable receiver,
and callback behavior are independently accepted.
