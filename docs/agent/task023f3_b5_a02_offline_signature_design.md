# TASK023F.3 — B5-A02 offline signature trust design

2026-10-03 (Asia/Bangkok). **Conditional design; positive offline trust assessment remains BLOCKED.** No implementation, trust API invocation, certificate-store inspection, network request or test was executed. Current fail-closed Phase 1 behavior is retained. A02 acceptance is unresolved; A03 BLOCKED; B5 runtime NOT VERIFIED.

## 1. Existing requirements versus policy still unspecified

The fixed target is `C:\Windows\System32\wsl.exe`. The pre-Phase-1 assessment intended:

- Valid Authenticode status from Windows/PowerShell trust assessment.
- A non-null signer certificate with subject organization matching the existing Microsoft Corporation predicate.
- TrustedInstaller ownership and no reparse target/ancestors, independent of cryptographic trust.
- Actual ADMIN/pinned host, source/helper integrity, policy and command-origin prerequisites.

Phase 1 deliberately replaces unavailable offline signature verification with SIGNATURE_OFFLINE_UNVERIFIED; it does not emit a successful environment-ready marker. The latest operator's reported signature success is not a reusable trusted result.

The earlier `Status=Valid` predicate did **not explicitly define** chain engine, revocation scope/freshness, root policy, timestamp semantics, embedded-versus-catalog handling or multiple-signature selection. This report cannot present those as recovered exact business requirements. The current authorization explicitly prohibits disabling revocation, accepting stale evidence silently, weakening the Microsoft signer requirement or network requests. These are controlling constraints for any future implementation.

A supported chain/time/revocation policy must be reviewed explicitly before positive acceptance is implemented. Proposed refinements below are not newly approved policy. In particular, no Microsoft-only root pin, certificate thumbprint pin, new maximum-age interval or private trust anchor is silently imposed.

## 2. Five independent questions

| Question | Required evidence | What is insufficient |
|---|---|---|
| File signature integrity | Authenticode-aware binding of the selected signature to the exact PE file bytes/hashed regions, or catalog member binding under an approved catalog policy | Merely parsing a certificate or verifying a CMS blob without the file binding |
| Signer identity | Certificate from the **verified selected signature**, retaining the existing Microsoft organization check and reviewed identity semantics | Subject-name substring on an untrusted certificate; claimed publisher text |
| Certificate-chain/trust policy | Approved Windows code-signing policy, trusted anchor, certificate constraints/usages, algorithms and valid timestamp treatment where applicable | A standalone cryptographic signature; a plain generic chain build alone |
| Revocation/freshness | Authenticated, applicable and sufficiently current evidence for each certificate in the approved revocation scope, including timestamp signer where required | Cache entry existence, a prior signature PASS or unknown/offline status ignored |
| No network | Explicit no-retrieval behavior throughout the provider/chain path, supported by source/documentation and separately approved observation | Timeout=0, no observed application HTTP calls or network failure interpreted as good trust |

An embedded signature is not automatically available; the actual target's signature format has not been examined here. Catalog-only Windows signing must either be supported with verified catalog/file membership and equivalent chain policy, or reported UNSUPPORTED/BLOCKED. Do not label a catalog-signed system binary unsigned merely because embedded extraction failed. Do not auto-fallback between formats without an approved selection policy.

## 3. Local API/documentation investigation

Read-only filesystem metadata confirms installed native libraries:

- `C:\Windows\System32\wintrust.dll`, file version 10.0.19041.3271.
- `C:\Windows\System32\crypt32.dll`, file version 10.0.19041.1.

This establishes library presence only, not exported entry-point compatibility, safe flags, provider behavior or actual trust success. No native library was loaded/called for verification. No local wintrust.h, wincrypt.h, softpub.h or mscat.h was found by the targeted Windows Kits filename search. Native flag/structure semantics therefore remain documentation-validation prerequisites.

Installed Microsoft reference documentation was read directly:

- `C:\Program Files\dotnet\packs\Microsoft.NETCore.App.Ref\8.0.29\ref\net8.0\System.Security.Cryptography.xml`.
- `C:\Program Files\dotnet\packs\Microsoft.WindowsDesktop.App.Ref\8.0.29\ref\net8.0\System.Security.Cryptography.Pkcs.xml`.

Relevant documented distinctions:

- X509ChainPolicy.DisableCertificateDownloads disables AIA issuer-certificate discovery; this description does not establish a blanket prohibition on every trust-provider network operation.
- X509RevocationMode.Offline uses cached CRL evidence; NoCheck performs no revocation check and is unacceptable here.
- RevocationStatusUnknown and OfflineRevocation represent unavailable/inconclusive evidence; Revoked represents invalid trust. None should be ignored to obtain a PASS.
- RevocationFlag permits endpoint-only, entire-chain or exclude-root scope; choosing scope is an explicit trust-policy decision, not an incidental implementation default.
- UrlRetrievalTimeout describes online retrieval timing. Its zero value means unlimited duration, **not network disabled**.
- VerificationFlags include flags that ignore time, unknown revocation and unknown authorities; these are not acceptable substitutes for missing evidence.
- SignedCms.CheckSignature can verify CMS signatures with or without certificate validation. Its documentation does not establish PE Authenticode digest/catalog/timestamp policy equivalence.

These are .NET 8 reference documents. The previously observed PowerShell host used .NET 10; its exact implementation/provider behavior was not inspected or executed here. No online documentation was fetched because network requests are prohibited. Native WinVerifyTrust/CryptoAPI candidates below are conditional architectural recommendations, not claims of locally verified SDK semantics.

## 4. Compared approaches

| Approach | Benefit | Trust/network limitations | Recommendation |
|---|---|---|---|
| Get-AuthenticodeSignature as-is | Existing Windows Authenticode/certificate selection behavior | No locally established end-to-end no-network control; platform defaults may retrieve evidence | Keep unavailable under strict offline contract |
| Native WinVerifyTrust with explicitly documented cache-only retrieval and revocation policy | Closest to Windows Authenticode trust semantics; can retain OS file/signature policy | Exact structures/action/provider flags, chain/revocation behavior, timestamp handling and catalog support must be validated; cached evidence may be absent/stale | Preferred conditional implementation direction |
| Managed X509Chain with Offline revocation and DisableCertificateDownloads | Useful explicit chain-policy/evidence diagnostics from installed APIs | Does not independently verify Authenticode PE/catalog binding or all native provider/network paths; timestamp evaluation adds complexity | Diagnostic/supplementary path, not sole replacement |
| Managed CMS plus bespoke PE/catalog/time verifier | Potentially explicit control of inputs | Large security-sensitive parser and policy implementation; easy divergence from Windows trust; no proof from installed CMS API alone | Avoid for minimal B5 scope |
| Trusted offline evidence bundle | Can provide applicable intermediates/revocation material with documented provenance | Provisioning, evidence authenticity/freshness/selection and provider integration require approval; supplying certs is not making them trusted anchors | Only if existing cache cannot meet policy |
| Previously reported PASS or binary digest permit | Easy reuse | Does not establish current chain/revocation or no-network behavior | Reject as trust substitute |

Do not perform online refresh and call the overall procedure offline. Separately provisioned evidence, if necessary, is a distinct approved operation with an explicit origin and validity window; not part of assessment.

## 5. Preferred conditional verifier design

### Native policy and no-retrieval requirements

Investigate WinVerifyTrust with the appropriate Windows Authenticode policy action, explicit no-UI behavior, fixed target and cache-only URL retrieval. Candidate controls to validate against authoritative SDK documentation include WTD_CACHE_ONLY_URL_RETRIEVAL and corresponding CryptoAPI cache-only chain/revocation controls. Evaluate whether authenticated-root automatic updates or other provider retrieval must also be disabled **for this evaluation** without changing machine policy.

These names are investigation targets, not sufficient proof by themselves. Do not implement literal flag values based on memory. Confirm ABI/layout for the actual 64-bit host, selected provider, revocation scope, timestamp behavior and state cleanup. Preserve revocation checking while prohibiting fetch; do not use “no revocation,” ignore-unknown flags, ignored expiry, custom untrusted roots or a network timeout as a workaround.

Chain-building APIs such as CertGetCertificateChain/CertVerifyCertificateChainPolicy and provider-state signer extraction may be needed for diagnostics and evidence matching. Their flags, store access, allocation lifetimes and additional network paths must be reviewed. The certificate inspected for Microsoft identity must come from the same successfully verified signature, not a separately extracted certificate which could refer to a different signature.

Keep target file identity stable during assessment using read-only handles/metadata where the supported API allows. Retain no-reparse/owner checks, and avoid selecting a different path after verification. Handle pinning may reduce some replacement races; it does not automatically prove CreateProcess later uses the same file. Any safe handle/share-mode change needs review for compatibility with Windows-serviced binaries.

If the exact Windows trust-provider route cannot enforce the prohibited retrieval behavior, **do not invoke it**. Keep SIGNATURE_OFFLINE_UNVERIFIED. Do not install another verifier or alter firewall/registry/root stores to make a test pass.

### Evidence/time policy needing explicit approval

Propose requiring current authenticated evidence, not a prior application PASS. For CRLs, review signature/issuer/applicability, distribution point/scope, base/delta relationships and validity interval. For supported OCSP evidence, review response signature/authorized responder, target certificate, producedAt/thisUpdate/nextUpdate and freshness. An unexpired blob unrelated to the chain is insufficient.

Require trusted evaluation time and reject future-dated evidence beyond the approved clock tolerance. If nextUpdate is absent, the implementation must not invent a lifetime; keep BLOCKED until the approved policy specifies a defensible maximum age. Maximum age, tolerance and permissible evidence format remain undefined here and require approval.

Authenticode timestamp handling requires Windows policy, not simply setting generic VerificationTime to a timestamp claimed in the file. A cryptographically trusted timestamp can affect signer-expiry/revocation interpretation; its own signer chain/evidence must be verified under the approved policy. Current evidence collection time and historical signing validation time are different concepts. Do not silently accept expired revocation material because the binary has a timestamp, nor invent stricter expiry behavior and claim it was the original contract.

Roots are trust anchors with their own policy/denial/update semantics; a root often does not have a conventional issuer CRL. Decide explicitly whether the intended revocation scope excludes the root, alongside separate anchor trust checks. Do not downgrade to leaf-only checking or demand impossible root-CRL proof merely to avoid defining policy. Missing policy is a blocker.

### Outcomes

| Condition | Proposed outcome |
|---|---|
| Verified file binding, approved Microsoft signer, trusted policy-valid chain, all applicable current revocation evidence and proved no-retrieval path | Internally SIGNATURE_TRUSTED; environment evaluator may become ready only if every other prerequisite also passes |
| Signature mismatch, explicitly revoked cert, known untrusted chain, wrong signer or invalid policy | Refused; no launch |
| Missing cache/intermediate/revocation material | BLOCKED: evidence unavailable; no network fallback |
| Expired/stale evidence, future-dated/inapplicable response, unsupported freshness semantics | BLOCKED or explicit evidence-invalid refusal; never readiness |
| Unknown/offline revocation, partial chain, inconclusive provider status | BLOCKED: trust not established |
| Unsupported signature/catalog/time policy or unverified no-network controls | BLOCKED: unsupported/unverified method; do not invoke unsafe provider path |

Only a narrowly defined affirmative trust outcome can pass. Native return codes must be mapped without collapsing unknown/evidence failures into success. Provider success alone should not replace required freshness/evidence diagnostics where the chosen policy requires them. Never interpret a nonzero return merely through GetLastError or treat a code as an HRESULT without validating the API contract.

## 6. Integration: preserve the security split

Future implementation scope should be minimal:

1. `D:\CVFlow\scratch\task023f3-credential-handoff\B5WslTransport.cs`: add a private fixed-target offline verifier and safe native resource wrappers; replace only the current unavailable-signature outcome when an approved affirmative verdict is obtained. Keep strict environment output cardinality/type validation, actual SID/runspace/helper/policy checks and immutable informational result.
2. Same directory, `b5-wsl-tests.ps1`: revision compatibility update only if required. No alternative host, assessment-result launch argument or new automatic transport action.
3. Clearly named new isolated offline trust tests in that directory, approved separately. Preserve existing tests/evidence and Handoff.psm1. Native interop could remain in the permitted C# file; splitting it into another implementation file requires explicit additional scope.

Environment assessment must not accept certificates/evidence/policy from a caller as trusted verification results. Any approved evidence source must be fixed and independently authenticated/validated by the verifier, never a user-supplied READY marker, certificate thumbprint or file path that bypasses trust.

Read-only API success remains informational and LaunchAuthorized=false. Run reevaluates all environment prerequisites plus genuine operator transport authorization at entry and immediately before the sole Start, synchronously before first await. No cached assessment permit is introduced. A03 is unaffected.

## 7. Non-network acceptance plan — not executed

### Before calling any verifier

- Review authoritative SDK/provider documentation and relevant installed implementation/metadata; confirm every potential retrieval path, error semantics and resource lifetime. If not established, keep verification BLOCKED.
- Review the entire fixture call graph. Replace the sole transport Start unconditionally before compiling its isolated copy. No child PowerShell, signtool, WSL, installers or test services. Use in-process verification only after approval.
- Establish a separately approved observation environment. This task authorizes no monitoring execution, firewall change, process launch or capture setup.

### Substantiate network absence

Use two kinds of evidence: documented/inspected API no-retrieval configuration **and** observation of the actual trust path. Observation should cover attempted DNS/HTTP/other connection/retrieval activity, not only successful outbound packets. Account for any OS trust service acting on behalf of the verifier and avoid attributing all unrelated host traffic to it.

An already approved isolated test environment with independent egress observation can provide a stronger test boundary. A disconnected environment prevents successful egress but does not prove the verifier attempted no retrieval. Conversely, a quiet trace in one cached run is not a general guarantee. Combine process/time correlation and provider/chain diagnostic observations with an external or already established monitor appropriate to the approved environment; report visibility gaps explicitly.

If capture requires privileges, a new service, firewall rules or installed monitoring tools, stop for separate approval. Do not elevate or modify the running machine. A positive cryptographic result without sufficient no-network evidence remains BLOCKED for this acceptance contract.

### Proposed matrix

| Test | Required assertion / evidence |
|---|---|
| Valid fixed Microsoft file with complete current cache/evidence | Affirmative binding/chain/identity/revocation/freshness; zero attempted retrieval under approved observation; assessment still informational |
| Missing/empty relevant cache | BLOCKED without retrieval/fallback; never populate/clear current stores or cache to construct this case |
| Expired/future/inapplicable evidence | BLOCKED/refused; no ignore flags or invented interval |
| Revoked leaf/intermediate/time signer | Refused; no freshness/status downgrade |
| Unknown/offline revocation status | BLOCKED, even if the file signature mathematics passes |
| Wrong publisher or self-issued lookalike Microsoft organization | Refused; identity is tied to verified trusted signature |
| Tampered file/CMS digest or altered catalog membership | Refused by file binding, not merely a certificate check |
| Missing intermediate/untrusted root/disallowed usage | BLOCKED/refused without AIA/root-update retrieval |
| Timestamp and multiple-signature cases | Approved selection/time policy used; no independent signer extraction mismatch |
| Unsupported/no signature format, unknown native result | Categorical blocked/refused; never fallback to online verification |
| Source/provenance change or provider initialization error | Refused, all handles/state cleaned up; zero transport sink calls |
| Repeat assessment / Run attempt outside real authorization | No reuse of report as permit; Run denies; no forged frame |

Negative metadata/interop tests can use isolated models, but model results are not actual native verification evidence. Real cached/missing/stale/revoked cases require separately approved synthetic artifacts and a disposable **already prepared** evidence environment. No current certificate-store/cache mutation is authorized. Certificate fixture creation/import, evidence provisioning and capture setup require their own approval.

## 8. Feasibility and blockers

The native cache-only Authenticode direction is plausible with installed Windows trust libraries. Its exact safe configuration is **not established by this report's local documentation**. Managed API documentation substantiates limited cached-revocation/AIA controls but not full PE/catalog trust or universal no-network behavior. Do not claim positive feasibility has been experimentally demonstrated.

Offline positive verification is impossible when the necessary applicable current evidence is missing and policy forbids retrieval. A trusted chain alone cannot establish current revocation. No amount of retries, cache inspection or a previous operator signature report supplies absent evidence. Existing caches may suffice under an approved freshness policy; their contents/freshness were not read here.

Next design prerequisites: authoritative native API documentation; approved chain/time/revocation/freshness/signature-selection policy; fixed evidence-source/provisioning plan if needed; reviewed non-network observation plan. Until those are established, the present unconditional signature blocker should remain intact.

## 9. Approval and stop conditions

Separate approval is required for native verifier source/interop and new test files; any trusted-evidence provisioning; chain/freshness/time policy choices; actual in-process verification/capture in a real ADMIN session; and any later production acceptance. No approval implies certificate-store/registry/security-policy changes, installers or service/network changes.

Stop if implementation needs revocation suppression, ignored unknown statuses, unavailable evidence treated as success, unauthorized trust anchors, online fallback, source-scope expansion or altered helper/runner authorization. Stop before executing a provider whose retrieval behavior is unverified. A03 containment and real B5 transport remain separately blocked and require their own future authorization.

Executed trust tests: **0**. Design/documentation inspection only. No A02/A03/B5 PASS claim. No source/configuration/certificate store was modified; only this report was created.

AGENT LEARNINGS APPLIED: LEARN-001/002/006 — distinguish local documentation, conditional native design and unexecuted trust/runtime evidence; LEARN-004 — installed documentation/tooling only. No learning/rule file edited.

**STOP — offline signature design only; positive verification still BLOCKED.**
