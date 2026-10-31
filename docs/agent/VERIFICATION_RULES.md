# CVFlow Verification Rules

## 1. Purpose

This document defines how AI coding agents must verify their implementation before declaring a task complete.

Verification must be based on actual evidence whenever practical.

Source-code inspection alone is not sufficient for claims about runtime behavior.

The agent must distinguish between:

- Implemented
- Verified
- Unverified
- Failed

These states must not be treated as equivalent.

---

## 2. Core Verification Principle

The agent must prove behavior rather than assume behavior.

Preferred workflow:

Implement
→ Build
→ Test
→ Execute
→ Inspect Result
→ Fix
→ Re-verify
→ Report Evidence

The agent must not declare success merely because:

- code looks correct
- the compiler accepts the code
- an expected response was inferred
- a method exists
- a database column exists
- an interface has been implemented

Actual behavior should be verified whenever practical.

---

## 3. Evidence-Based Verification

Every completion claim should be supported by appropriate evidence.

Examples of evidence:

- successful build output
- test execution results
- HTTP response from an actual API request
- database query result
- application runtime output
- integration test result
- concurrency test result
- worker state transition
- external integration response

The evidence must correspond to the claim being made.

Example:

A successful build proves compilation.

It does not by itself prove:

- API correctness
- database correctness
- authorization correctness
- AI output correctness
- concurrency correctness
- external integration correctness

---

## 4. Verification Levels

Use the lowest sufficient level for simple changes and stronger verification for higher-risk changes.

### Level 1 — Static Verification

Inspect:

- source code
- project structure
- dependencies
- configuration
- architecture boundaries

Use this level for low-risk structural changes.

Static verification alone should not be used to claim runtime correctness.

---

### Level 2 — Build Verification

Run the appropriate build command.

Verify:

- compilation succeeds
- dependency resolution succeeds
- no relevant build errors remain

Build success proves that the code compiles.

It does not prove business behavior.

---

### Level 3 — Unit Verification

Run relevant unit tests.

Use unit tests for:

- business rules
- validation
- calculations
- state transitions
- isolated services

Record:

- tests executed
- passed
- failed
- skipped when relevant

---

### Level 4 — Integration Verification

Run integration tests when behavior crosses component boundaries.

Examples:

- Application → Infrastructure
- EF Core → PostgreSQL
- API → Application
- worker → database
- webhook → business operation

Integration verification is preferred for behavior that cannot be reliably proven with isolated unit tests.

---

### Level 5 — Runtime Verification

Run the application and exercise the relevant workflow.

Examples:

- authenticate
- create Job
- analyze JD
- upload CV
- run screening
- review candidate
- book interview slot

Inspect the actual result rather than assuming it.

---

### Level 6 — External Integration Verification

Use when the feature depends on external services.

Examples:

- Gemini
- n8n
- Gmail
- Google Calendar
- webhook provider

Verify the actual integration behavior where practical.

If the external service cannot be exercised, report the integration as UNVERIFIED rather than claiming it works.

---

## 5. Risk-Based Verification

Verification depth must match implementation risk.

Low-risk example:

Rename a private method.

Appropriate verification:

- build
- relevant tests if affected

Higher-risk example:

Interview slot booking.

Required stronger verification:

- build
- relevant tests
- database behavior
- concurrency behavior
- HTTP 409 conflict behavior

High-risk example:

AI processing worker.

Required stronger verification:

- build
- worker tests
- persistent state transitions
- retry behavior
- claim ownership
- stale worker behavior
- finalization behavior

Do not use the same verification depth for every type of change.
## 6. Feature-Specific Verification

Verification must be appropriate for the feature being implemented.

Different CVFlow features have different correctness risks.

---

## 7. Authentication Verification

For authentication changes, verify:

- valid credentials can authenticate successfully
- invalid credentials are rejected
- protected endpoints reject unauthenticated requests
- authenticated users receive the expected authorization context
- unauthorized resource access is rejected

Do not consider the existence of an authentication middleware sufficient evidence that authentication works.

---

## 8. Job and Requirement Verification

For Job Management changes, verify:

- Job creation works
- Job retrieval works
- Job update follows the approved rules
- JD validation behaves correctly
- AI analysis result is validated before persistence
- requirements are persisted correctly
- Recruiter review behavior works
- requirement changes preserve historical requirements

For requirement versioning, verify that a requirement already used by a historical ScreeningRun is not overwritten.

When a new version is created, verify that the new screening can use the intended version.

---

## 9. CV Processing Verification

For CV processing changes, verify:

- valid CV files are accepted
- invalid files are rejected
- file storage succeeds
- Resume is associated with the correct Candidate
- CV processing reaches the expected state
- AI extraction produces the expected structured data
- invalid AI output is rejected
- parsed data is persisted correctly

Where possible, test both:

Success path
and
Failure path

Do not verify CV processing only by checking that the upload endpoint returns success.

---

## 10. Screening Verification

For screening changes, verify the actual pipeline:

Run Candidate Screening
→ Apply Hard Filters
→ Perform Semantic Matching
→ Generate Candidate Match Result
→ Rank Candidates
→ Recruiter Review

Verify that:

- hard-filter logic behaves correctly
- semantic matching produces the expected result
- scores are persisted correctly
- ranking is generated correctly
- MatchEvidence is associated with the correct requirement
- requirement gaps are represented correctly
- screening results belong to the correct ScreeningRun

Verify that AI output does not directly create Shortlist, OnHold, or Reject decisions.

---

## 11. Screening History Verification

When screening is executed more than once, verify:

First Run
→ ScreeningRun A

Second Run
→ ScreeningRun B

Verify that:

- ScreeningRun A remains unchanged
- ScreeningRun B contains the new results
- historical MatchEvidence remains associated with the requirements used by Run A
- results from different runs are not mixed

Do not accept a test that only verifies the newest screening run.

---

## 12. Candidate Decision Verification

For CandidateDecision changes, verify:

- Recruiter can create an approved decision
- decision belongs to the correct Job
- decision belongs to the correct Candidate
- decision records the correct authenticated Recruiter
- only approved decision types are accepted
- AI screening results remain separate from CandidateDecision

Verify the allowed decision types:

- Shortlist
- OnHold
- Reject

Verify that unsupported decision types are rejected.

Verify that Candidate.status is not incorrectly used as the source of truth for a job-specific decision.

---

## 13. Recruiter Copilot Verification

For Copilot changes, verify that:

- Copilot can access only the data it is intended to read
- generated responses are grounded in available project data
- Copilot does not modify CandidateDecision
- Copilot does not automatically Shortlist candidates
- Copilot does not automatically place candidates OnHold
- Copilot does not automatically Reject candidates

Copilot verification must test both:

Allowed assistive behavior
and
Forbidden decision-making behavior

---

## 14. Interview Verification

For interview changes, verify:

- Interview belongs to the correct Job
- Interview belongs to the correct Candidate
- InterviewSlot belongs to the correct Interview
- InterviewSlot does not require candidate_id
- start_time is before end_time
- approved Interview statuses are respected
- Rescheduled is not introduced into the current workflow

---

## 15. Interview Slot Concurrency Verification

Concurrency verification is required for booking behavior.

At minimum, verify the following scenario:

Two booking requests
→ same InterviewSlot
→ same expected version

Expected result:

Request A
→ Booked successfully

Request B
→ no row updated
→ HTTP 409 Conflict

The final database state must show:

- exactly one successful booking
- slot status = Booked
- version incremented once

Do not consider sequential single-request testing sufficient proof of concurrency safety.

---

## 16. AI Worker Verification

For AIProcessingJob changes, verify the actual state machine.

Success path:

Pending
→ Processing
→ Completed

Retry path:

Processing failure
→ retry_count increment
→ Pending

Exhausted retry path:

Processing failure
→ max_retries reached
→ DLQ

Verify that retry_count persists across worker restarts.

---

## 17. AI Worker Ownership Verification

Test competing or stale workers where practical.

Verify:

Worker A
→ claims Job
→ claim_token = A

Worker B
→ cannot claim the same active Job

If Job becomes stale:

Stale Job
→ reclaimed
→ new claim_token = B

If Worker A later resumes:

Worker A
→ attempts finalization
→ ownership check fails
→ stale result is not committed

This behavior must be verified rather than inferred from the existence of claim_token in the database.

---

## 18. AI Finalization Verification

When AI processing modifies business data and AIProcessingJob state:

Verify that the approved transaction boundary prevents inconsistent completion.

Test failure scenarios where practical:

- business write fails
- job finalization fails
- ownership verification fails
- transaction is rolled back

The system must not report:

Completed

when the required business result was not successfully persisted.

A stale worker must not commit results after losing ownership.

---

## 19. Webhook Verification

For webhook changes, verify:

- valid signature is accepted
- invalid signature is rejected
- stale timestamp is rejected when timestamp protection applies
- duplicate event is detected
- duplicate event does not repeat the business operation

Verify idempotency using:

processed_webhook_events

Do not consider signature verification code alone sufficient proof of webhook security.

---

## 20. External Integration Verification

For integrations with:

- Gemini
- n8n
- Gmail
- Google Calendar

verify actual responses where practical.

Test relevant failure behavior.

Examples:

External service available
→ expected success

External service unavailable
→ controlled failure

Timeout
→ controlled failure

Invalid external response
→ validation failure

Do not report an external integration as verified if the service could not actually be exercised.

Mark it:

UNVERIFIED

when appropriate.

---

## 21. Authorization Verification

Authorization must be tested at the API boundary.

At minimum, verify:

Authenticated Recruiter with permission
→ allowed

Authenticated user without permission
→ rejected

Unauthenticated request
→ rejected

Do not verify authorization only through frontend behavior.

---

## 22. Database Integrity Verification

When database-related functionality changes, verify the relevant constraints.

Examples:

- foreign keys
- unique constraints
- check constraints
- version/concurrency behavior
- required fields
- cascade/restrict behavior
- relevant indexes when query behavior is part of the requirement

Do not assume that a valid migration file proves that the deployed database has the expected structure.

---

## 23. Regression Verification

After implementing a feature, verify affected existing behavior.

At minimum:

- build succeeds
- relevant tests pass
- affected API behavior remains correct

For changes to shared components, perform broader regression verification when practical.

Examples of shared components include:

- authentication
- database infrastructure
- AI service abstractions
- persistence
- worker infrastructure
- API middleware
## 24. Evidence Requirements

Verification evidence must be specific enough to support the claim being made.

Good evidence:

- exact build command and successful result
- exact test command and test result
- actual HTTP request and response
- actual database query result
- actual worker state transition
- actual integration response
- actual concurrency test result

Weak evidence:

- source code appears correct
- method exists
- interface is implemented
- migration file looks correct
- "should work"
- "looks good"
- "no obvious issue found"

Weak evidence must not be presented as proof of runtime correctness.

---

## 25. Claim-to-Evidence Rule

Every verification claim must match the strength of its evidence.

Examples:

"Build passes"
→ requires an actual successful build.

"Unit tests pass"
→ requires actual test execution.

"API works"
→ requires actual API execution or an appropriate automated integration test.

"Database constraint works"
→ requires actual database verification or an appropriate integration test.

"Concurrency is safe"
→ requires concurrency-focused verification.

"Gemini integration works"
→ requires an actual integration test or successful real integration execution.

Do not make a stronger claim than the evidence supports.

---

## 26. Verification Status

Use one of the following statuses:

### PASS

Use PASS only when the requested behavior has been implemented and the relevant verification succeeded.

### PASS WITH LIMITATIONS

Use when the implementation works for the verified scope but some relevant areas could not be fully verified.

The limitations must be explicitly stated.

### UNVERIFIED

Use when implementation exists but the relevant behavior could not be sufficiently tested or observed.

UNVERIFIED is not equivalent to PASS.

### FAIL

Use when the implementation or verification does not satisfy the required behavior.

Do not hide a failure by changing the status to PASS WITH LIMITATIONS unless the remaining limitation is genuinely non-critical and the verified behavior is still acceptable.

---

## 27. Build Verification Evidence

When reporting build verification, include:

- project or solution built
- build command used
- result
- relevant warnings/errors if important

Example:

Build:
- Target: CVFlow.sln
- Result: PASS
- Errors: 0

Do not report build success if the command was not actually executed.

---

## 28. Test Verification Evidence

When reporting tests, include:

- test project
- test command
- number of tests executed when available
- passed/failed result
- important failures if any

Example:

Tests:
- CVFlow.Application.Tests
- Result: PASS
- Passed: 24
- Failed: 0

Do not invent test counts.

If tests were not run, state:

Tests: UNVERIFIED

---

## 29. Runtime Verification Evidence

For runtime verification, record enough information to reproduce the check.

Examples:

- endpoint
- HTTP method
- relevant request
- HTTP status
- relevant response
- observed database state

Do not expose secrets or sensitive candidate information in the verification report.

---

## 30. Database Verification Evidence

For database verification, record:

- database operation tested
- relevant constraint or transaction
- observed result

Examples:

Requirement versioning:
→ historical JobRequirement remained unchanged

Slot booking:
→ one concurrent request succeeded
→ competing request received 409
→ slot version incremented once

AI queue:
→ Pending job claimed once
→ claim_token assigned
→ stale claim reclaimed correctly

Do not claim database behavior based only on DDL inspection.

---

## 31. Failure Verification

Verification must include failure paths for important features.

Examples:

JD Analysis:

Valid JD
→ success

Invalid JD
→ controlled failure

AI provider failure
→ controlled failure

Invalid AI output
→ controlled failure

Interview Booking:

Available slot
→ success

Already-booked slot
→ 409 Conflict

AI Worker:

Successful processing
→ Completed

Retryable failure
→ Pending / retry

Maximum retries reached
→ DLQ

Important failure paths should be tested rather than only the happy path.

---

## 32. Security Verification

For security-sensitive changes, verify both allowed and denied behavior.

Examples:

Authenticated + authorized
→ allowed

Authenticated + unauthorized
→ denied

Unauthenticated
→ denied

Valid webhook signature
→ accepted

Invalid webhook signature
→ rejected

Do not verify security only through source-code inspection when runtime verification is practical.

---

## 33. No False Verification Rule

The agent must never:

- invent test results
- invent API responses
- invent database results
- claim an integration was tested when it was not
- claim concurrency was verified without concurrency testing
- claim security was verified without appropriate checks
- claim external services worked without exercising them

If the agent cannot perform a verification step, state:

UNVERIFIED

and explain why.

---

## 34. Verification Failure Recovery

When verification fails:

1. Preserve the failure information.
2. Inspect the actual error.
3. Identify the likely root cause.
4. Fix the implementation.
5. Re-run the failed verification.
6. Re-run affected regression checks.
7. Report the final evidence.

Do not simply rerun without understanding the failure.

Do not delete or weaken a failing test just to obtain PASS.

---

## 35. Regression After Fixes

A fix can introduce a new regression.

After fixing a meaningful failure, re-run:

- the previously failing verification
- directly affected tests
- relevant regression tests

For changes to shared infrastructure, broaden verification where practical.

---

## 36. Verification Report Template

Use this structure when reporting task completion:

### Implementation
- Feature:
- Main changes:
- Files/components affected:

### Verification
- Build:
- Unit tests:
- Integration tests:
- Runtime/API checks:
- Database checks:
- External integration checks:

### Result
PASS / PASS WITH LIMITATIONS / UNVERIFIED / FAIL

### Evidence
- Actual results observed

### Limitations
- Anything not verified

### Follow-up
- Required next steps, if any

The report must distinguish verified facts from assumptions.

---

## 37. Final Verification Gate

Before declaring a feature complete, check:

[ ] Implementation matches the requested feature
[ ] Architecture boundaries are preserved
[ ] Database model is preserved
[ ] Business rules are preserved
[ ] Security behavior is verified where applicable
[ ] Relevant tests were executed
[ ] Relevant runtime behavior was verified where practical
[ ] Failure paths were considered
[ ] No false verification claims were made
[ ] Limitations are explicitly reported
[ ] No known critical failure remains

If any critical verification requirement is not satisfied:

Do not report the feature as fully verified.

---

## 38. Verification Principle

The agent must prefer:

Evidence over assumption.

Actual execution over speculation.

Small verified steps over large unverified changes.

Honest UNVERIFIED status over unsupported PASS.

Correctness over speed.