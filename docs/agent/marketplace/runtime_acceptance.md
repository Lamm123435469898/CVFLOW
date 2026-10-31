# Separately authorized runtime acceptance
No steps in this document were executed as part of source/demo implementation.
1. Confirm exact Development server/database/schema/principal and private auth; preserve cvflow_test and existing credentials.
2. Review/backup; inspect the canonical users_role_check before applying schema_001.sql as admin. Confirm three tables and exact four CRUD privileges; no ownership/elevated/default grants. Application role remains cvflow_dev_app.
3. Start an explicitly approved synthetic-only API with Workers:Enabled=false, N8n:IsEnabled=false, Marketplace:Enabled=true, Marketplace:EnableSelfChecks=false. No API-as-postgres.
4. Fictional Recruiter A/B: A publishes only its own Job with confirmed requirements; B sees only snapshot, gets404 on private operations, can clone to private Draft. Candidate role gets403 on all recruiter mutations.
5. Fictional Candidate A/B: cross-user check lookup/apply denied; public output excludes identity/storage/PII. Provider-consent=false and feature-off return before provider/storage.
6. Authorized fake evaluator/provider harness: real PostgreSQL persistence checks remain synthetic. Do not send real CVs or enable real AI merely to pass.
7. Concurrent publish/unpublish/close/apply: shared Job lock and unique constraints produce one application/Resume/queue row per user/Job; stale revision409; blocked/failed transactions leave no partial submitted data. This requires independent DbContexts and durable fresh-context assertions (LEARN-007/008/009).
8. Simulate persistence timeout after file save: committed file must not be blindly deleted. Review an orphan reconciliation/retention/deletion plan before enabling public uploads.
9. Only after queue-fencing defects from the audit are fixed and workers separately authorized: submitted Resume parses, screening uses confirmed historical requirements, reviewer sees submitted CV only. No self-check scores/evidence copied into recruiter evaluation.
10. Review registration email verification/account recovery, abuse/cost limits, parser isolation, safe logging, CSP/HTTPS, consent policy and retention; public deployment remains gated.

