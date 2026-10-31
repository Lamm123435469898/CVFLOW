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
   migrations at startup. Do not deploy the API against an uninitialized or
   partially initialized database.
4. In Render, create a Blueprint from this repository's `main` branch and
   review the planned service and free plan before applying it.
5. Enter the staging database's internal PostgreSQL URL directly in Render as
   `DATABASE_URL`. Do not paste it into source, logs, or chat. The API converts
   PostgreSQL URL credentials into an SSL-required Npgsql connection string in
   memory.
6. Keep `Workers__Enabled=false` and `N8n__IsEnabled=false` for the first
   deployment. No interview events will be dispatched until a separate,
   durable n8n receiver is deployed and explicitly configured.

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

## Manual verification

After deployment, verify `https://<service>.onrender.com/healthz` returns HTTP
200, load the frontend, and confirm API requests remain same-origin. Exercise
only synthetic staging data until database initialization, durable receiver,
and callback behavior are independently accepted.
