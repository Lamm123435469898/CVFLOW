# Public recruitment and private CV checking — approved extension
Date: 2026-10-28. Authority: user approved the proposed public Job / private self-check / explicit application design and requested implementation. This addendum extends the original recruiter-only MVP; existing creator-only access remains in force.

## Delivery order
1. Public listing snapshots and creator-controlled publish/unpublish; clone public JD to a new private Draft.
2. Candidate account role, registration, private self-check ownership and explicit consent boundary.
3. Bounded PDF/DOCX validation, private storage, reuse existing parsing, hard filtering, embedding and score calculation. No invented AI scores.
4. Consent-only submission into the existing recruiter Resume/ProcessResume pipeline.
5. React MVP: public search/detail, login/register, self-check/history/apply, recruiter jobs/requirements/results/publication/applications.
6. Offline security regression, API compilation and frontend production build. Database installation/runtime acceptance is a separate gate.

## Invariants
Existing jobs are private by default: no public projection exists until explicit publication. Only Published Jobs with a confirmed requirement snapshot can publish. Public DTOs exclude creator/user IDs, CVs, contacts, decisions, tokens and storage paths. Unpublish or Closed/Archived immediately removes public availability. Publication revision binds a self-check; obsolete checks cannot be submitted to a revised JD. Recruiter access to a candidate's self-check does not exist. Application requires an explicit consent action; only the selected original CV is shared, not the private result/history. Recruiter copying a public JD gets a new private Draft with unconfirmed requirements, no original applicants.

## Execution boundary
New schema is supplied as a transactional, versioned SQL script; NOT applied by application startup or by this implementation task. New API feature is disabled by default until schema/grants are installed. AI self-check separately disabled by default; provider consent is required. No credentials, HBA, WSL, database connections, live providers, deployment or original canonical DDL rewrite. Existing queue risks from the audit remain separate blockers for production. Synthetic frontend demo is explicitly labelled and has no live effects.

## Acceptance
Tests: ownership before side effects, Candidate cannot use recruiter APIs, unpublished/Closed jobs absent, public DTO privacy, explicit consent/revision checks, private self-check isolation, idempotent submission and file validation. PostgreSQL concurrency/constraints and provider behaviour require later runtime verification. Apply LEARN-001/002/003/004/005/006; do not report mocks as PostgreSQL acceptance.

