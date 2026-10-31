# TASK023F.3 — B5-A02 trust-policy feasibility gate

2026-10-03 (Asia/Bangkok). **Technical recommendation: BLOCKED for native verifier implementation.** Available evidence does not yet justify a complete strictly offline Windows Authenticode contract. This is implementation-readiness advice, not execution permission. A02 is unresolved; A03 remains BLOCKED; B5 runtime NOT VERIFIED.

Only this report was created. No source/configuration change, compilation, test, trust API invocation, certificate-store operation, network request or operational process launch was performed. Source/documentation reads used the existing tool shell.

## 1. Evidence reviewed

Read the offline signature design and Phase 1 implementation report under `D:\CVFlow\docs\agent\`, current `D:\CVFlow\scratch\task023f3-credential-handoff\B5WslTransport.cs`, applicable master prompt/implementation rules/learnings and architecture security invariants.

Fresh source inspection confirms ENV_SIGNATURE_OFFLINE_UNVERIFIED, both complete gate call sites and the sole native Start. The informational API still returns no authority. Prior Phase 1 29/0/3 results are historical, not rerun. Operator-reported ADMIN/signature observations are not complete independent trust acceptance.

A targeted Windows Kits search found no local wintrust.h, wincrypt.h, softpub.h, mscat.h or matching native API HTML documentation. This does not prove such documentation is absent from all possible locations. It means the required native source documentation was **not recovered in the inspected locations**. No internet access was attempted.

Available authoritative local managed API reference:

`C:\Program Files\dotnet\packs\Microsoft.NETCore.App.Ref\8.0.29\ref\net8.0\System.Security.Cryptography.xml`.

It documents Offline revocation as cached CRL evaluation; DisableCertificateDownloads as AIA issuer download control; RevocationStatusUnknown as inability to determine revocation; and zero UrlRetrievalTimeout as unlimited retrieval duration. Those facts do not establish full Authenticode policy, provider catalog behavior or universal absence of network. The reference targets .NET 8, not proof of the currently installed .NET 10 provider implementation.

## 2. Required authoritative Windows documentation

The following **exact API/structure documentation and corresponding SDK definitions** form the bounded evidence inventory. No native semantics below are treated as established merely because an API/flag name is known. Each item is currently BLOCKED where the native documentation has not been recovered.

| Required documentation / SDK area | Question it must settle | Current status |
|---|---|---|
| WinVerifyTrust function; WinVerifyTrustEx if selected; wintrust.h | Action/provider dispatch, success versus error interpretation, UI, state/resource lifetime, version compatibility | BLOCKED |
| WINTRUST_DATA structure | fdwRevocationChecks versus dwProvFlags, union choice, UI/state actions, handle/resource cleanup and interactions | BLOCKED |
| WINTRUST_FILE_INFO and WINTRUST_CATALOG_INFO structures | Exact target/handle binding; catalog member and file association | BLOCKED |
| WINTRUST_SIGNATURE_SETTINGS structure | Signature enumeration/index selection and multiple/nested signature behavior | BLOCKED |
| WINTRUST_ACTION_GENERIC_VERIFY_V2 policy; softpub.h; Authenticode policy documentation | PE digest binding, code-signing trust, timestamp interpretation, algorithm/policy behavior | BLOCKED |
| WTD_CACHE_ONLY_URL_RETRIEVAL and applicable revocation/cache provider flags | Whether retrieval is prohibited for every selected trust-provider path while revocation remains enforced; no numeric flag guesses | BLOCKED |
| WTHelperProvDataFromStateData; WTHelperGetProvSignerFromChain; CRYPT_PROVIDER_DATA/SGNR/CERT structures | Recover the signer/chain for the same verified signature, including time signer and chain errors | BLOCKED |
| CryptCATAdminAcquireContext2, CryptCATAdminCalcHashFromFileHandle2, CryptCATAdminEnumCatalogFromHash; catalog release functions; mscat.h | Approved local catalog discovery/hash algorithm/member binding, enumeration and lifetime; whether discovery/retrieval can remain local | BLOCKED |
| CertGetCertificateChain; CERT_CHAIN_PARA, CERT_CHAIN_ENGINE_CONFIG and chain contexts; wincrypt.h | Cache-only certificate/revocation retrieval, root-update interactions, chain engine/store scope and per-chain status | BLOCKED |
| CertVerifyCertificateChainPolicy; CERT_CHAIN_POLICY_PARA/STATUS and Authenticode/timestamp policies | Code-signing/time policy equivalence and error propagation | BLOCKED |
| CertVerifyRevocation; CERT_REVOCATION_PARA/STATUS and applicable cache-only flags | Which certificate set is evaluated, evidence freshness/status mapping and no-retrieval limits | BLOCKED |
| CRL/OCSP encoding/verification and chain revocation-freshness fields | Authenticated issuer/responder, applicability, validity/freshness and absent-nextUpdate behavior | BLOCKED |
| CryptoAPI chain/root update and URL-retrieval documentation | Whether implicit root/issuer/revocation retrieval remains possible with proposed flags; unsupported settings must deny | BLOCKED |

Documentation must be the Microsoft API reference plus SDK definitions applicable to the actual Windows build/provider, with provenance/version recorded. Headers establish declarations/constants, not all behavioral guarantees; DLL presence establishes neither. Reading offline authoritative material is sufficient for this design stage; obtaining it by network or installation needs separately permitted scope. Do not substitute a blog or generated roadmap for the provider contract.

### Established versus assumed

| Statement | Evidence class |
|---|---|
| Current implementation blocks signature readiness and gates Run twice | Confirmed current source |
| Managed Offline revocation uses cached CRLs; AIA control is narrower than universal networking control | Confirmed local Microsoft reference documentation |
| A native cache-only Authenticode route may be appropriate | Conditional design hypothesis, not implementation evidence |
| Known cache-only provider flags prohibit every relevant retrieval path on this target | NOT ESTABLISHED / BLOCKED |
| Current wsl.exe is embedded-signed or catalog-signed and its applicable evidence is fresh | NOT INSPECTED / BLOCKED |
| Existing certificate stores/caches supply a complete chain/current revocation evidence | NOT INSPECTED / BLOCKED |
| No-network provider behavior can be demonstrated with existing unprivileged observation facilities | NOT ESTABLISHED / BLOCKED |

## 3. Proposed trust policy for approval

This is a proposed policy, not a recovered complete original policy. Existing requirements remain: valid Windows Authenticode trust, Microsoft Corporation signer predicate, fixed target and TrustedInstaller/no-reparse provenance. No revocation relaxation or replacement of signer requirements is proposed.

### File and signature binding

Verify the selected Windows-supported signature against the exact fixed PE file. If catalog-only signing is supported, prove the exact file digest/member binding to a locally identified catalog and verify its signing trust. Embedded parsing failure must not silently become either unsigned-file acceptance or unrestricted catalog fallback. Unsupported format/selection is BLOCKED.

Approve whether the initial verifier supports both formats or deliberately supports one and blocks the other. The target's real format must subsequently be observed under read-only verification scope before deciding compatibility. No alternative executable or copied target is accepted.

### Microsoft identity and chain

Obtain the publisher certificate from the same verified selected signature and retain the existing Microsoft Corporation organization requirement. Its text alone is insufficient without trusted file/chain binding. Approve canonical subject interpretation so string formatting is not confused with trust. Do not replace the current requirement with a merely similar display name or a timestamp signer's identity.

Use the approved Windows Authenticode code-signing policy and existing trusted anchors; validate usage/constraints/algorithms and applicable disallowed trust. No custom root import, trust-store write, unknown-authority exemption or automatically selected Microsoft-only root pin. A stricter publisher/key/issuer allowlist would be a separate hardening decision, not an inferred original requirement.

### Revocation and freshness

Propose explicit checking of the selected publisher chain's applicable non-root certificates, with separately specified trust-anchor/disallowed-root handling, plus the timestamp signer chain when timestamp policy requires it. This proposed scope requires approval; endpoint-only checking is not an automatic fallback. Do not require an issuer CRL for a self-trusted anchor without defining the anchor policy.

Every required evidence item must be authentic, applicable and valid for the approved evaluation semantics. Cached does not mean current. Review thisUpdate/nextUpdate, issuer/responder authority, distribution-point scope and base/delta relationships where relevant. Reject unknown/offline status, missing evidence, expired material or mismatched evidence. Evidence not having a usable expiry/freshness bound remains BLOCKED until an explicit policy exists.

Maximum permitted age, clock tolerance and handling of absent nextUpdate are **not specified by current source**. Do not invent numbers in code. Operator approval must resolve them or explicitly choose an established provider policy whose documented guarantees meet the requirement. Offline verification cannot know revocations occurring after its latest evidence; any accepted evidence latency must be disclosed, not marketed as live revocation knowledge.

### Trusted timestamps

Use the documented Windows Authenticode timestamp policy for the selected signature and verify timestamp integrity, signer chain and applicable revocation. File-claimed signing time is not a trusted clock input. Do not silently ignore signer expiry or validate a generic chain at an arbitrary claimed historical time. Approve the timestamp/expiry/revocation semantics before implementation, including missing/invalid timestamp cases. Unknown semantics are BLOCKED.

### Multiple signatures

Propose deterministic Windows-supported enumeration/selection with the exact verified signer tied to the chosen signature. Do not extract one certificate and apply another signature's success result. Approve selection policy: which acceptable Microsoft signature may be chosen, whether any additional invalid signature disqualifies the file, and what unsupported nested signatures mean. Do not assume “all signatures must pass” or “first signature wins” was an existing requirement.

### Outcomes

- Affirmative signature trust requires all binding, identity, chain, policy, freshness and no-retrieval prerequisites established.
- Known tampering, wrong publisher, revoked certificate or invalid trust: refuse.
- Missing/stale/inconclusive evidence, unsupported policy/format, unknown provider status or unverified no-network behavior: BLOCKED/refuse launch, never READY.
- No network fallback, disabled revocation, ignored unknown/time errors, cached application permit or operator-reported signature PASS as substitute.

## 4. No-network demonstration within future narrow scope

No-network proof requires both an authoritative no-retrieval configuration argument and suitable observation. Application source lacking HTTP calls does not prove native provider behavior. A disconnected interface proves no successful egress but not absence of attempted retrieval. A warm cache success alone does not prove cold/missing-cache behavior.

Without policy changes or external processes, the plausible observation route is an **already available** approved in-process/native trace subscription or preexisting independent capture facility, recording categorical/time-correlated retrieval/connection attempts and any brokered trust-service activity. Review permissions and visibility before use; no current availability is established. A trust provider may perform work through OS components, so process-only socket observations may be incomplete.

If tracing needs starting a service/process, elevating, altering logging/firewall policy or installing tools, it cannot be done in that narrow acceptance scope. Seek a separately approved already prepared observation environment, or keep no-network acceptance BLOCKED. No new monitor is created here. Existing root/cache/store contents must not be changed to manufacture test cases.

Later test fixtures should compile in-process and replace the sole transport sink unconditionally before compilation; real identity and verifier remain intact. Test valid, unavailable, stale, revoked, wrong-signer, tampered, partial-chain, timestamp and multi-signature cases in an already prepared isolated evidence environment. No callback/boolean/result may stand in for a trusted assessment. Simulated negative status tests establish decoder behavior only, not native trust or network absence.

## 5. Proportionality to B5

B5 is a local synthetic transport harness invoked by a trusted fixed ADMIN; it is not an arbitrary executable validator or a hostile-process sandbox. Exact executable/source paths, SID, reparse/owner checks and supported invocation intent are useful controls, but do not prevent a malicious ADMIN from changing source or independently starting WSL.

A full custom Authenticode parser, catalog resolver, timestamp/revocation engine, evidence provisioner and monitoring subsystem is disproportionate to this narrow scope and expands security-sensitive code. Prefer a small native wrapper only if authoritative documentation establishes a suitable existing Windows policy/provider path, with minimal explicit status/identity/evidence handling. A generic managed chain or pinning a binary hash instead would not satisfy the existing trust requirements.

Do not resolve disproportionate complexity by weakening revocation or publisher checks. The proportionate outcome **now** is to retain the fail-closed blocker and stop implementation until the bounded evidence gate is satisfied. Technical plausibility is not sufficient to authorize implementation.

## 6. GO/BLOCKED recommendation and reopening criteria

**BLOCKED.** Four independent gaps prevent GO:

1. Authoritative native provider/structure/cache-only behavior documentation not recovered.
2. Exact signature selection, chain/time/revocation/freshness policy not approved.
3. Sufficient authentic current offline evidence on the target not established; no permitted provisioning plan if it is absent.
4. A no-policy-change/no-external-process observation method with adequate visibility not established.

A later GO for implementation requires a complete referenced API matrix, explicit approved policy choices, a fixed-target/evidence compatibility plan and an auditable no-network observation plan. It need not claim runtime trust success before code exists, but it must justify that the proposed mechanisms can meet the constraints. Unknown flags or provider guarantees must remain blockers. Source changes, compilation and verification still require separately explicit authorization even after a GO recommendation.

## 7. Bounded stopping point and independent work

Leave current Phase 1 source unchanged with SIGNATURE_OFFLINE_UNVERIFIED. Record A02 signature/positive assessment unresolved and A03/runtime blocked. Do not produce successive equivalent feasibility spikes without new authoritative evidence or approved policy decisions. No verifier prototype, fixture, store/cache preparation, registry change, network or transport operation follows this report.

Resume this work only when the operator supplies an authoritative offline documentation/evidence packet or explicitly authorizes obtaining it, approves the missing policy choices, and identifies the approved observation environment. The bounded next deliverable would be one completed API/policy/evidence matrix and a small implementation scope decision, rather than another unverified general design.

Independent backend security work does not inherently depend on offline wsl.exe trust acceptance. Examples for **separate authorization**: read-only reconciliation of the existing recruiter-resource access policy against architecture §33; source/test design for resource authorization with fictional identities; review of dispatcher eligibility/unknown-outcome contracts; read-only credential/HBA recovery documentation reconciliation. Do not invent an owner/tenant model, change credentials/HBA, connect PostgreSQL, or assign these tasks to C/D/E1–E3. Runtime remediation remains governed by its own approvals and environment prerequisites.

This task authorizes none of that follow-on work. Holding this B5 boundary prevents an unresolved local transport prerequisite from becoming a reason to claim the entire backend secure or to block unrelated source-level analysis.

## 8. Approval decisions and final boundary

Explicit approval is needed for: signature-format coverage/selection; Microsoft identity interpretation or any stronger pins; chain anchor/revocation scope; timestamp policy; freshness/time tolerance and absent-expiry behavior; fixed evidence sources/provisioning; native verifier/new-test source scope; observation setup and actual assessment execution. Source custody or cache-managed host migration is separate and not silently added.

Current assessment API stays informational; both complete launch gates stay mandatory; no assessment result permits Run. No tests executed, no fabricated PASS. Only this report was written.

AGENT LEARNINGS APPLIED: LEARN-001/002/006 — separate source/local documentation facts, unverified provider assumptions and blocked runtime evidence; LEARN-004 — existing local documentation only. No rule file edited or new learning claimed.

**STOP — technical feasibility gate BLOCKED; no implementation or execution.**
