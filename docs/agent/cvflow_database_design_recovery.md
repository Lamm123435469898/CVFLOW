# Milestone 10 — existing database design recovery

Date: 2026-10-04. Read-only investigation; only the four Milestone 10 reports may be authored. Design recovery is **PARTIAL for original history**, with the current canonical schema recovered. No schema redesign or SQL execution.

## Authority and recovered artifacts

| Existing absolute path | Purpose / version evidence | Authority and limits |
|---|---|---|
| `D:\CVFlow\docs\source-of-truth\DDL.sql` | Header line 2: v3.1.2, PostgreSQL 16+; full schema and indexes. No revision date supplied. | Canonical schema under [master prompt:62](D:/CVFlow/docs/agent/ANTIGRAVITY_MASTER_PROMPT.md:62) and [FEATURE_MAP:916](D:/CVFlow/docs/agent/FEATURE_MAP.md:916). Current body incorporates later additions; header is not a deployment/version ledger. |
| `D:\CVFlow\docs\source-of-truth\ARCHITECTURE.md` | v3.1.2 at line 1; textual entity responsibilities/relationships, pipeline, security. | Canonical architecture; [Job responsibilities:192](D:/CVFlow/docs/source-of-truth/ARCHITECTURE.md:192), [historical requirement linkage:238](D:/CVFlow/docs/source-of-truth/ARCHITECTURE.md:238), [resource access:925](D:/CVFlow/docs/source-of-truth/ARCHITECTURE.md:925). |
| `D:\CVFlow\docs\source-of-truth\PRD.MD` | Product use cases, Recruiter decision authority, security/business requirements. | Product authority, not physical schema proof. Case-insensitive Windows path resolves the master prompt's PRD.md reference. |
| `D:\CVFlow\docs\source-of-truth\migrations\v3.2_hard_filter.sql` | Adds evaluation_rule, makes overall_score nullable, changes hard result to PASS/FAIL/UNKNOWN, lines 4–25. | Existing SQL evolution artifact; intended changes now represented in canonical DDL. No execution record obtained here. |
| `D:\CVFlow\docs\source-of-truth\migrations\v3.3_match_evidence.sql` | Task016, lines 2–3; nullable score, semantic_similarity and checks, lines 13–39. | Its lines 5–7 mix “no historical rows” with “unreachable/clean”; that comment is insufficient proof of safe physical migration or zero rows. Do not execute. |
| `D:\CVFlow\docs\source-of-truth\migrations\v3.4_candidate_requirement_evaluations.sql` | Task020P, lines 2–3; evaluation table and result/requirement uniqueness, lines 8–29. | Recorded design evolution, not proof of deployment. |
| `D:\CVFlow\docs\source-of-truth\migrations\v3.5_users.sql` | users table and candidate_decisions.user_id FK, lines 4–18. | Current DDL already includes both. Not an authorization ownership FK for jobs. |
| `D:\CVFlow\docs\source-of-truth\migrations\verify_schema.sql` and `db_info.sql` | Existing catalog/identity SQL drafts. | Source text only; neither file is a captured execution result. verify_schema is not schema-qualified throughout and is not a substitute for the approved bounded inspection. |
| `D:\CVFlow\docs\agent\cvflow_creator_only_phase00_contract.md` | Approved Creator-only policy and schema gate; [creator attribution:36](D:/CVFlow/docs/agent/cvflow_creator_only_phase00_contract.md:36). | Governs approved access semantics; not permission to implement or evidence of physical compatibility. |
| `D:\CVFlow\docs\agent\cvflow_creator_only_phase01a_implementation.md` | Identity/authorizer/filter implementation and historical 73 selected unit passes. | Existing implementation history; no mapped creator or endpoint enforcement. No tests rerun. |
| `D:\CVFlow\docs\agent\overnight\durable_ledger_schema_proposal.sql` | Later automation ledger proposal. | Proposal only, not canonical deployed schema or authorization to create an automation database. |

Search covered repository artifact filenames and targeted docs/src directories, excluding generated/vendor outputs. **No standalone ERD, draw.io, DBML, Mermaid diagram file, PlantUML or Visio artifact found in this search.** Architecture contains textual diagrams/relationships. No earlier ERD version proving NOT NULL creator was found; do not manufacture one or claim it existed. No EF migration class/model snapshot found in inspected application source. Plain SQL migrations **do exist**, as listed above; absence of EF migrations must not be generalized to absence of all migration artifacts. Git history was not reconstructed; provenance beyond these surviving files remains unknown.

## Recovered canonical structure

Every table below has `id UUID PRIMARY KEY DEFAULT gen_random_uuid()` at its definition. PK implies non-null ID. Required FK means NOT NULL; nullable references are identified explicitly. These are **DDL facts**, not deployed observations.

| Table / DDL anchor | Parent links / deletion | Unique constraints and important intent |
|---|---|---|
| [users:76](D:/CVFlow/docs/source-of-truth/DDL.sql:76) | No parent. | Unique required email; required password_hash column (no values read), role Recruiter/Admin, active flag. |
| [jobs:104](D:/CVFlow/docs/source-of-truth/DDL.sql:104) | **No FK from created_by to users**. | Required title/status; created_by UUID nullable, no creator default; timestamps. |
| [job_requirements:154](D:/CVFlow/docs/source-of-truth/DDL.sql:154) | Required job_id → jobs, RESTRICT. | Required category/requirement, positive version, confirmation flag; nullable evaluation_rule. No unique version-set key declared. Historical rows preserved. |
| [candidates:198](D:/CVFlow/docs/source-of-truth/DDL.sql:198) | No direct job_id or owner. | Required name/email/JSON arrays; email indexed, **not UNIQUE**. Candidate is shared through job-specific resources. |
| [resumes:248](D:/CVFlow/docs/source-of-truth/DDL.sql:248) | Required job_id → jobs; nullable candidate_id → candidates, both RESTRICT. | Required storage_key/file_hash/parsing state; candidate may be unassigned before parsing. file_hash index is nonunique. |
| [resume_embeddings:298](D:/CVFlow/docs/source-of-truth/DDL.sql:298) | Required resume_id → resumes, CASCADE. | UNIQUE(resume_id, chunk_index); nonnegative chunk; vector(768), required content. |
| [screening_runs:343](D:/CVFlow/docs/source-of-truth/DDL.sql:343) | Required job_id → jobs, RESTRICT. | Positive requirement_version, Pending default; nullable created_by without user FK. Version number is snapshot metadata, not a requirement-set FK. |
| [candidate_screening_results:381](D:/CVFlow/docs/source-of-truth/DDL.sql:381) | Required screening_run_id → runs, CASCADE; candidate_id → candidates, RESTRICT. | UNIQUE(run,candidate); nullable bounded overall_score/rank; required PASS/FAIL/UNKNOWN hard result. |
| [match_evidence:430](D:/CVFlow/docs/source-of-truth/DDL.sql:430) | Required result_id → results, CASCADE; job_requirement_id → requirements, RESTRICT. | UNIQUE(result,requirement); nullable bounded score; required bounded semantic_similarity. Same-job/version requirement eligibility still needs application validation. |
| [candidate_requirement_evaluations:478](D:/CVFlow/docs/source-of-truth/DDL.sql:478) | Required candidate_screening_result_id → results, CASCADE; job_requirement_id → requirements, RESTRICT. | UNIQUE(result,requirement); PASS/FAIL/UNKNOWN status. |
| [candidate_decisions:522](D:/CVFlow/docs/source-of-truth/DDL.sql:522) | Required candidate_id/job_id/user_id → candidates/jobs/users, RESTRICT. | Shortlist/OnHold/Reject, required JSON evidence snapshot; no unique job/candidate constraint preventing history. Latest decision is job-specific truth. |
| [interviews:571](D:/CVFlow/docs/source-of-truth/DDL.sql:571) | Required candidate_id/job_id → candidates/jobs, RESTRICT. | Nullable created_by (no user FK), approval state; external calendar/meeting metadata. |
| [interview_slots:634](D:/CVFlow/docs/source-of-truth/DDL.sql:634) | Required interview_id → interviews, CASCADE. | Positive concurrency version, end > start; candidate inherited from interview, no candidate_id column. |
| [ai_processing_jobs:700](D:/CVFlow/docs/source-of-truth/DDL.sql:700) | Polymorphic required entity_type/entity_id; **no generic entity FK**. | Durable status/retries/claim token/timing; nonnegative retry limits. |
| [interview_outbox:755](D:/CVFlow/docs/source-of-truth/DDL.sql:755) | Required interview_id → interviews, CASCADE. | UNIQUE idempotency_key; payload, durable status/attempt/claim/lease metadata. |
| [processed_webhook_events:811](D:/CVFlow/docs/source-of-truth/DDL.sql:811) | No business FK. | UNIQUE idempotency_key; event/payload/processed_at; retention requires implementation, not a DDL timer. |
| [audit_logs:832](D:/CVFlow/docs/source-of-truth/DDL.sql:832) | Nullable user_id; entity_name/entity_id polymorphic; no declared user/entity FK. | Required action/entity/JSON changes; infrastructure audit intent. |

Indexes: [DDL:860](D:/CVFlow/docs/source-of-truth/DDL.sql:860) HNSW embedding index; 875–918 indexes the Job/Candidate/Resume/run/result/requirement/interview links; 927/936/946 queue and booking indexes; [958](D:/CVFlow/docs/source-of-truth/DDL.sql:958) jobs.created_by; 961 candidate email, 964 resume file hash, 967 AI entity lookup. Unique constraints also provide their own indexes. Do not infer unique candidate email/file hash from ordinary indexes.

## Evolution, ownership and discrepancies

1. **Count/version drift:** header advertises 12 core/2 technical tables and retains v3.1.2, while the current script contains **17 CREATE TABLE definitions**. User, evaluation and outbox additions make the header/list counts stale. Actual current definitions govern inventory; no header was corrected here.
2. The numbered SQL scripts document intended hard-filter → semantic evidence → evaluation → user evolution. Current canonical body includes those results. Numerical order and task comments establish an intended sequence, not exact execution dates, rollback history or deployed migration state. Reapplying these scripts to the current definition can duplicate columns/constraints; no execution is proposed.
3. Current nullable jobs.created_by is consistent with approved Admin-only legacy-null policy. An earlier NOT NULL ownership design is **NOT FOUND**. No evidence supports a creator-nullability migration history or legacy backfill.
4. Job→User ownership is a semantic GUID relationship in the approved policy, **not a declared jobs FK**. CandidateDecision.user_id does have a user FK. Do not silently add a Job/User FK or owner-transfer workflow.
5. Canonical DDL lacks creator auto-attribution. JobConfiguration's comment that omitted columns are handled by defaults cannot establish creator attribution; its comment differs from the current DDL and approved creation policy. Current application gap is documented in the reconciliation report.

Pipeline recovered from actual links: Job → versioned requirements and resumes → screening run → candidate results/evidence/evaluations → job-specific recruiter decision → interview → slots/outbox. A candidate's appearance in another Job grants no global candidate permission. AI supports evidence; Recruiter decides. No tenant/grant database design is introduced.

All physical relation/constraint/index/extension/deployment facts remain UNVERIFIED. LEARN-001/006: design recovery and historical reports do not constitute executed database acceptance. No source, DDL or historical artifact modified.
