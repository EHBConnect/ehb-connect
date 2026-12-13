# EhB Connect — Risk register and security acceptance tests

*Owner: Tom (security officer) · v1.0 · 2026-12-05 · English working copy of the Canvas analysis, section 10.5–10.7 ("EhB Connect - Analyse")*

**Two copies, one rule.** Canvas section 10 is the Dutch hand-in version; this file is the team's working copy, with the **Status** and **Evidence** columns that become the signed-off risk register (D7). When a risk, score or control changes, change it here first (in a PR), then update Canvas in the same week.

## Scoring (Canvas 10.5)

Inherent risk = impact (I) × frequency (F), each 1–5, before controls. Residual risk = the same calculation after the controls are in place.

| Score | Impact | Frequency |
|---|---|---|
| 1 | Negligible | Very rare |
| 2 | Limited | Rare |
| 3 | Moderate | Possible |
| 4 | Serious | Likely |
| 5 | Very serious | Very likely |

| Level | Score | Follow-up |
|---|---|---|
| Low | 1–4 | Acceptable |
| Medium | 5–9 | Acceptable with follow-up |
| High | 10–14 | Controls needed before use |
| Very high | 15–25 | Not acceptable; controls mandatory before use in the applicable scenario (local MVP or external rollout) |

## Risk register (Canvas 10.6)

Components (C…) and attack vectors (AV…) refer to Canvas 10.3–10.4. Status: *open* · *verified* (control in place and tested; evidence linked) · *accepted* (residual risk signed off by Tom) · *N/A*.

| ID | Threat (component) | Frameworks | I | F | Inherent | Controls | Residual | Status | Evidence |
|---|---|---|---|---|---|---|---|---|---|
| R01 | Brute force, password spraying or credential stuffing on login (C4 · AV1) | STRIDE S · T1110 · CAPEC-49/565/600 · A07:2025 | 4 | 4 | **16 Very high** | Account lockout; rate limiting; passwords ≥ 12 characters; generic error message; later SSO with MFA | 4 × 2 = 8 Medium (F limited if not reachable externally) | open | |
| R02 | Account enumeration via registration or login messages (C4 · AV1) | STRIDE I · T1589.002 · CAPEC-575 · A07:2025 | 2 | 4 | 8 Medium | Identical generic messages and response times; rate limiting | 2 × 2 = 4 Low | open | |
| R03 | Theft or reuse of session/token (C1 · AV4) | STRIDE S · T1539, T1550.001 · CAPEC-593/60 · A07:2025 | 4 | 3 | **12 High** | HttpOnly, Secure and SameSite=Strict cookie; short lifetime; security stamp renewed at logout so an old cookie becomes invalid; session invalid after logout | 4 × 2 = 8 Medium | open | |
| R04 | Broken access control (IDOR) (C3 · AV2) | STRIDE T, I, E · T1190 · CAPEC-1/122 · A01:2025 | 4 | 4 | **16 Very high** | Deny by default; server-side ownership check; user ID from validated Identity claims; negative integration tests | 4 × 2 = 8 Medium | open | |
| R05 | Privilege escalation via mass assignment (C3, C4 · AV2) | STRIDE E · T1068, T1098 · CAPEC-122/233 · A01:2025 | 5 | 3 | **15 Very high** | Request DTOs with allowed fields only; role set by an admin only; separate policy; minimal number of admins | 5 × 1 = 5 Medium | open | |
| R06 | SQL injection via search or filter parameters (C3, C5 · AV2) | STRIDE T, I · T1190 · CAPEC-66 · A05:2025 | 5 | 3 | **15 Very high** | EF Core/LINQ with parameterized queries; no string concatenation; input validation; minimal database rights | 5 × 1 = 5 Medium | open | |
| R07 | Stored XSS via project description, profile or message (C1, C3 · AV3) | STRIDE T, I, S · T1059.007, T1189 · CAPEC-592/63 · A05:2025 | 4 | 3 | **12 High** | Angular escaping; no unsafe innerHTML; CSP; length and format validation | 4 × 1 = 4 Low | open | |
| R08 | Cross-site request forgery with cookies (C1, C3 · AV2) | STRIDE T · CAPEC-62 · A01:2025 | 3 | 2 | 6 Medium | HttpOnly, Secure and SameSite=Strict cookie via ASP.NET Core Identity; antiforgery token (`X-XSRF-TOKEN`) required on state-changing requests; no changes via GET | 3 × 1 = 3 Low | open | |
| R09 | Eavesdropping on or tampering with traffic (DF1–DF3 · AV5) | STRIDE I, T · T1557, T1040 · CAPEC-94 · A04:2025 | 4 | 3 | **12 High** | HTTPS only; HSTS; Secure cookies; encrypted database connection; no sensitive data in URLs | 4 × 1 = 4 Low (F limited if not reachable externally) | open | |
| R10 | Data leak or scraping via overly broad responses (C3, C5 · AV2) | STRIDE I · T1213 · CAPEC-54/116 · A01:2025 | 4 | 4 | **16 Very high** | Minimal response DTOs; e-mail only after acceptance; pagination; rate limiting; hidden profiles | 4 × 2 = 8 Medium (F and I limited if not reachable externally and no real data) | open | |
| R11 | Secrets end up in GitHub (C6, C8 · AV7) | STRIDE I, E · T1552.001, T1593.003 · CAPEC-37 · A02:2025, A04:2025 | 5 | 4 | **20 Very high** | User Secrets; environment variables/key vault; `.gitignore`; push protection; rotation after a leak. The repository is public: a published secret must be treated as leaked immediately. gitleaks scans the full Git history on every pull request | 5 × 1 = 5 Medium | open | |
| R12 | Vulnerable or malicious npm and NuGet packages (C8, C11 · AV8) | STRIDE T, E · T1195.001 · CAPEC-538 · A03:2025, A08:2025 | 4 | 3 | **12 High** | Stable versions; lockfile; Dependabot active for npm, NuGet and GitHub Actions; security workflow; review alerts; minimal dependencies | 4 × 2 = 8 Medium | open | |
| R13 | Known vulnerabilities in outdated software (C2, C3, C5, C10) | STRIDE T, E · T1190 · CAPEC-310 · A03:2025, A02:2025 | 5 | 3 | **15 Very high** | Supported LTS versions; patches; managed hosting; unused features disabled | 5 × 1 = 5 Medium | open | |
| R14 | Insecure hosting configuration: errors, ports, CORS (C3, C5, C10 · AV6) | STRIDE I, E · T1595.002, T1190 · CAPEC-169/310 · A02:2025 | 4 | 3 | **12 High** | Per-environment config: Swagger/OpenAPI and detailed errors in development only; generic error handling without stack traces; restricted CORS; security headers. Database shielded, only necessary ports open (relevant when hosted) | 4 × 1 = 4 Low | open | |
| R15 | API overload (C3, C5 · AV2) | STRIDE D · T1499.003, T1498 · CAPEC-125/130 · A06:2025 | 3 | 3 | 9 Medium | Rate limiting; maximum request size; pagination; timeouts; DDoS protection | 3 × 2 = 6 Medium (F limited if not reachable externally) | open | |
| R16 | Abuse: spam, phishing, harassment, fake profiles (C1, C3 · AV9) | STRIDE S, R · T1566.003 · CAPEC-98/212 · A06:2025 | 3 | 3 | 9 Medium | Daily limit; limited message length; links not clickable; block/report; account deactivation; later SSO | 3 × 2 = 6 Medium (F limited if not reachable externally) | open | |
| R17 | Actions not traceable or abuse not detected (C7) | STRIDE R · T1070 · CAPEC-93/268 · A09:2025 | 3 | 3 | 9 Medium | Log security events; no secrets/PII in logs; encode log input; restrict access; basic alerts | 3 × 1 = 3 Low | open | |
| R18 | Loss or corruption of data (C5) | STRIDE T, D · T1485, T1486 · A08:2025 | 4 | 2 | 8 Medium | Daily encrypted backups; restore test; migration review; soft delete; environment separation | 4 × 1 = 4 Low | open | |
| R19 | Compromised developer account or laptop (C8, C9 · AV7) | STRIDE S, T, E · T1078, T1195.002 · CAPEC-444 · A03:2025, A08:2025 | 5 | 2 | **10 High** | `Protect Main` active: pull request required, deletion and force-push blocked. Also: 2FA, review, least privilege, updated laptops with endpoint protection | 5 × 1 = 5 Medium | open | |
| R20 | Non-compliance with GDPR (C5, C9) | STRIDE I · A06:2025 | 4 | 3 | **12 High** | Data minimisation; privacy statement; deletion; retention periods; fictitious test data; involve the DPO | 4 × 1 = 4 Low (I limited if no real data) | open | |

**Very high (≥ 15):** R01, R04, R05, R06, R10, R11, R13 · **High (10–14):** R03, R07, R09, R12, R14, R19, R20 · **Medium:** R02, R08, R15, R16, R17, R18.

## Security acceptance tests (Canvas 10.7)

| SAT | Test | Expected result | Risk | Priority (local MVP) | Status | Evidence |
|---|---|---|---|---|---|---|
| 1 | Authorization – another user's object. User A tries to change user B's project call. | 403 Forbidden; B's call is unchanged in the database. | R04 | Essential | open | |
| 2 | Authorization – contact request. User A tries to accept a contact request addressed to user B. | 403 Forbidden; the request's status is unchanged. | R04 | Essential if contact requests are in the MVP | open | |
| 3 | Privacy – hidden profile. A hidden profile is requested directly via the API and via matching. | The hidden profile is not returned and doesn't appear in matching results. | R10 | Essential if profile hiding and matching exist | open | |
| 4 | Roles – unauthorized role assignment. `role=Admin` is added by hand to a registration or profile-update request. | The request is refused or the field is ignored. The account gets only the default role and no admin rights in the database or authorization claims. | R05 | Essential | open | |
| 5 | Privacy – e-mail address. Another user's profile is requested before a contact request is accepted. | The e-mail address and other non-permitted personal data are absent from the response. | R10 | Essential if the contact flow exists | open | |
| 6 | XSS – free-text fields. A harmless XSS test string is stored in e.g. a project description or profile text. | The value is shown as text only; no script runs. | R07 | Essential | open | |
| 7 | Workflow – project capacity. Two users try to take the last free place in a project at the same time. | The configured MaxMembers capacity is not exceeded and the data stays consistent. | R18 / business logic | Useful if team capacity is in the MVP | open | |
| 8 | Session management – logout. A user logs out and then reuses the previously valid Identity cookie on a protected endpoint. | The old session is no longer accepted; the protected endpoint returns 401 Unauthorized. | R03 | Essential | open | |
| 9 | Abuse – many contact requests. One account sends more contact requests in a short time than the configured limit. | After the limit: HTTP 429 Too Many Requests or a documented temporary block. Normal use resumes after the limit period. | R15, R16 | Useful if rate limiting is implemented; otherwise before external rollout | open | |
| 10 | Authorization – anonymous user. An anonymous user requests a protected API endpoint. | 401 Unauthorized; no protected data returned. | R04 | Essential | open | |
| 11 | Authentication – login abuse and account enumeration. Several failed logins for both an existing and a non-existing e-mail address. | A generic error with no visible difference between the two accounts. Lockout or rate limiting after the configured threshold. | R01, R02 | Essential | open | |
| 12 | Input validation – search and filter parameters. Unexpected characters, an overly long value and an invalid parameter are sent to a search or filter endpoint. | Input is handled safely as data or rejected in a controlled way; no unwanted database change, no uncontrolled 500, no technical details in the response. | R06, R14 | Essential | open | |
| 13 | Safe error handling. An unknown endpoint is requested and a request with an invalid body format is sent. | A controlled 4xx response without stack trace, database details, internal file paths, configuration or secrets. | R14 | Essential | open | |

## Automated build checks (Canvas 10.8, summary)

Active on every pull request into `main`: gitleaks (full Git history), `npm audit` (blocks on high/critical), `dotnet list package --vulnerable --include-transitive`. Dependabot checks npm, NuGet and GitHub Actions weekly. Still to add: code scanning (CodeQL) and documenting GitHub push protection. These checks are mainly evidence for R11, R12, R13 and R19. Workflow runs prove the automation is active, not that every application control is implemented.

Scope: both audits cover shipped code only. `npm audit` runs with `--omit=dev`, and `dotnet list` audits `ehb-connect.Server`, including the Matching and Esco libraries it references. The test projects (`*.Tests`) are not audited by J1. Dependabot watches them weekly, and CI runs with read-only permissions (accepted, R12).
