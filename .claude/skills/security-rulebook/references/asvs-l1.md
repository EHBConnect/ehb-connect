# Tailored ASVS 5.0 Level 1 checklist — EhB Connect

*Owner: Tom · imported 2026-12-05 from the Notion draft (65 rows, all reviewed 2026-11-14) · from this commit on, this file is the team's copy*

**Legend**

- **Check:** `Review` = check the diff against it · `Verify` = the framework does it by default; confirm with a test or Burp, flag only if the diff turns the default off · `Level?` = applied anyway, ASVS level still to confirm
- **⚠ 0001** = row changed on import because decision 0001 (Identity cookie, 2026-12-03) replaced the bearer-token plan the Notion draft was written for. Tom confirms each one; until then, treat the new text as the rule.
- **(L1?)** = level not marked in Tom's notes; confirm in the ASVS PDF.

## Active requirements

### V1 Encoding and Sanitization

| ID | Requirement | In EhB Connect | Risks | Owner | Check |
|---|---|---|---|---|---|
| 1.2.1 | Context-correct output encoding (HTML, attributes, headers) | Angular `{{ }}` and the JSON API encode by default. Nobody builds HTML by hand. | R07 | Devs | Verify |
| 1.2.2 | Encode untrusted data in URLs; allow only safe protocols (no `javascript:` or `data:`) | User-provided links in profiles and project calls: accept only `https:`, validated on the server. | R07, R16 | Devs | Review |
| 1.2.3 | Encode when building JavaScript or JSON dynamically | `System.Text.Json`; never build JSON by string concatenation. | R07 | Devs | Verify |
| 1.2.4 | Parameterized queries / ORM against SQL injection | EF Core LINQ only; no `FromSqlRaw`/`ExecuteSqlRaw` with concatenation or interpolation; dynamic ORDER BY via an allowlist of column names. | R06 | Devs | Review |
| 1.3.2 | No `eval()` or other dynamic code execution | No `eval`/`new Function` in Angular, no dynamic code in C#. | R07 | Devs | Review |

### V2 Validation and Business Logic

| ID | Requirement | In EhB Connect | Risks | Owner | Check |
|---|---|---|---|---|---|
| 2.1.1 | Document input validation rules | Tom documents validation rules per request DTO (types, lengths, formats) in `docs/security`. | R06 | Tom | Review |
| 2.2.1 | Validate input against business expectations (allowlists, ranges, structure) | Validation attributes on request DTOs. L1 focus: fields used for business or security decisions. | R06, R16 | Devs | Review |
| 2.2.2 | Validation enforced at a trusted service layer, not only client-side | Angular validation is UX only; the API validates everything again. | R06 | Devs | Review |
| 2.3.1 | Business flows processed in order, no skipped steps | Contact request: send → accept → e-mail visible; no jumping straight to "accepted". Same for joining a project. | R04, R10 | Devs | Review |

### V3 Web Frontend Security

| ID | Requirement | In EhB Connect | Risks | Owner | Check |
|---|---|---|---|---|---|
| 3.2.1 | Prevent browsers rendering responses in the wrong context | `X-Content-Type-Options: nosniff` on all responses + CSP (security headers code). | R07, R14 | Tom | Review |
| 3.2.2 | Show text with safe rendering functions, not as HTML | Angular interpolation; no `[innerHTML]` with user content (SAT 6). | R07 | Devs | Review |
| 3.3.1 ⚠ 0001 | Cookies have `Secure` + `__Host-` or `__Secure-` name prefix | **Now applies (was Later):** the auth cookie (0001) is `HttpOnly`, `SecurePolicy = Always`, `SameSite = Strict`. 0001 doesn't set a name prefix yet: give the Identity cookie a `__Host-` name (requires `Path=/`, no `Domain`). | R03, R08 | Tom | Review |
| 3.4.1 | HSTS on all responses, max-age at least 1 year | ASP.NET Core's default HSTS max-age is 30 days: set it to 365 days. | R09 | Tom | Review |
| 3.4.2 | CORS `Allow-Origin` fixed or validated against an allowlist | Same-origin setup (dev proxy, API serves the Angular build); if CORS is ever enabled, allow only the Angular origin. | R14 | Tom | Level? |
| 3.5.1 ⚠ 0001 | Anti-forgery (CSRF) validation if not relying on CORS preflight | **Now applies (was N/A):** the browser sends the auth cookie automatically. Antiforgery with header `X-XSRF-TOKEN`, a JS-readable `XSRF-TOKEN` cookie, validated on POST/PUT/PATCH/DELETE (0001). Angular `HttpClient` sends the header itself; no custom interceptor. | R08 | Tom | Review |
| 3.5.3 | Sensitive functionality never via GET, HEAD or OPTIONS | All state changes via POST/PUT/PATCH/DELETE (dev rule 11). | R08 | Devs | Review |

### V4 API and Web Service

| ID | Requirement | In EhB Connect | Risks | Owner | Check |
|---|---|---|---|---|---|
| 4.1.1 | Correct Content-Type with charset on every response with a body | ASP.NET Core returns `application/json; charset=utf-8`. Verify with Burp. | R14 | Tom | Verify |

### V6 Authentication

| ID | Requirement | In EhB Connect | Risks | Owner | Check |
|---|---|---|---|---|---|
| 6.1.1 | Document anti-automation controls (rate limiting, lockout) and how malicious lockout is prevented (L1?) | Tom documents lockout + rate limits. | R01 | Tom | Review |
| 6.2.1 | Passwords at least 8 characters (15 recommended) | Our policy is 12 (risk assessment): Identity `RequiredLength = 12`. | R01 | Tom | Review |
| 6.2.2 | Users can change their password | Change-password endpoint in F1. | R01 | Devs | Review |
| 6.2.3 | Password change requires current and new password | Use Identity `ChangePasswordAsync` (needs the current password). | R01 | Devs | Review |
| 6.2.4 | Check new passwords against at least the top 3000 common passwords | Not built into Identity: custom password validator with a common-password list. | R01 | Tom | Review |
| 6.2.5 | No composition rules (no forced digits, uppercase or symbols) | Identity's defaults DO require digit, upper, lower and symbol: switch these off. | R01 | Tom | Review |
| 6.2.6 | Password fields use `type=password` | Angular login and register forms; a show-password toggle is allowed. | R01 | Devs | Review |
| 6.2.7 | Paste and password managers allowed | No paste blocking; correct `autocomplete` attributes. | R01 | Devs | Review |
| 6.2.8 | Password verified exactly as entered (no truncation or case change) | Identity hashes the full input; don't trim passwords in Angular. | R01 | Devs | Verify |
| 6.3.1 | Brute-force and credential-stuffing controls implemented as documented | Identity lockout (`PasswordSignInAsync(..., lockoutOnFailure: true)`, 0001) + rate limiting on login and register. SAT 11. | R01, R02 | Tom | Review |
| 6.3.2 | No default accounts (admin, root, sa) | No seeded admin with a fixed password outside Development; SQL `sa` disabled on the DB VM. | R05, R19 | Tom | Review |
| 6.4.1 | Initial passwords / activation codes random, short-lived, single use | E-mail confirmation and reset tokens via Identity token providers with short lifetimes. | R01 | Devs | Review |
| 6.4.2 | No password hints or secret questions | Simply don't build them. | R01 | Devs | Review |

### V7 Session Management

| ID | Requirement | In EhB Connect | Risks | Owner | Check |
|---|---|---|---|---|---|
| 7.2.1 | Session tokens verified by a trusted backend | The API validates the cookie, never Angular. | R03 | Tom | Review |
| 7.2.2 | Dynamically generated session tokens, no static API keys | A fresh cookie per login; no shared static keys for users. | R03 | Tom | Review |
| 7.2.3 ⚠ 0001 | Reference tokens from a CSPRNG with at least 128 bits of entropy | The cookie ticket and the security stamp come from the framework (Data Protection, Identity); never generate them ourselves. | R03 | Tom | Verify |
| 7.2.4 | New session token at login; old one terminated | Identity issues a new cookie at sign-in. Verify in Burp. | R03 | Tom | Verify |
| 7.4.1 ⚠ 0001 | After logout or expiry the session can't be used again | Logout calls `SignOutAsync()` **and** `UpdateSecurityStampAsync(user)`, with a short `SecurityStampValidatorOptions.ValidationInterval`, so a copied cookie is rejected (0001). `SignOutAsync()` alone only deletes the cookie in the browser. **Not met in the interim** (`MapIdentityApi`, no own logout yet). SAT 8. | R03 | Tom | Review |
| 7.4.2 ⚠ 0001 | All sessions terminated when an account is disabled or deleted (L1?) | Deactivate/delete also updates the security stamp, so existing cookies stop working (same mechanism as 7.4.1). Today deactivation only sets a lockout. | R03, R16 | Tom | Review |

### V8 Authorization

| ID | Requirement | In EhB Connect | Risks | Owner | Check |
|---|---|---|---|---|---|
| 8.1.1 | Document authorization rules (function and data level) | Tom writes who may read/edit what, per endpoint and role. | R04, R05, R10 | Tom | Review |
| 8.2.1 | Function-level access only with explicit permission | Global "authenticated" `FallbackPolicy` + separate admin policy; `[AllowAnonymous]` only on register and login (dev rule 1). SAT 10. | R04, R05 | Tom | Review |
| 8.2.2 | Data-level access restricted (no IDOR / BOLA) | User ID from the session; resource-ownership authorization handler (dev rule 2). SAT 1, 2. | R04, R10 | Tom | Review |
| 8.3.1 | Authorization enforced at a trusted service layer, not client-side | Angular route guards are UX only; the API enforces. | R04 | Devs | Review |

### V9 Self-contained Tokens

| ID | Requirement | In EhB Connect | Risks | Owner | Check |
|---|---|---|---|---|---|
| 9.2.1 ⚠ 0001 | Check token validity period (exp, nbf) | The cookie ticket carries its own expiry: short `ExpireTimeSpan` with `SlidingExpiration` (0001); the framework enforces it. Was: bearer-token lifetime. | R03 | Tom | Verify |

### V11 Cryptography

| ID | Requirement | In EhB Connect | Risks | Owner | Check |
|---|---|---|---|---|---|
| 11.3.1 | No insecure block modes (ECB) or weak padding | Only matters if we write our own encryption; the framework uses approved modes. | R09 | Tom | Verify |
| 11.3.2 | Only approved ciphers and modes (e.g. AES-GCM) | No home-made crypto (A4). | R09 | Tom | Verify |
| 11.4.1 | Only approved hash functions; never MD5 for crypto | No MD5/SHA-1 anywhere (tokens, IDs). | R09 | Devs | Review |

### V12 Secure Communication

| ID | Requirement | In EhB Connect | Risks | Owner | Check |
|---|---|---|---|---|---|
| 12.1.1 | Only TLS 1.2 and 1.3, latest preferred (L1?) | Kestrel/reverse proxy and SQL Server TLS config; never `TrustServerCertificate=True` (A4). | R09 | Tom | Review |

### V13 Configuration

| ID | Requirement | In EhB Connect | Risks | Owner | Check |
|---|---|---|---|---|---|
| 13.3.1 (L2, adopted) | Secrets in a secrets manager, never in source code or build artifacts | A2 exception (R11 = 20). User Secrets locally, env vars/vault elsewhere (dev rule 13). gitleaks enforces this in J1, so only report what gitleaks can't see (e.g. a secret read from a committed config file at runtime). | R11 | Tom | Review |

### V14 Data Protection

| ID | Requirement | In EhB Connect | Risks | Owner | Check |
|---|---|---|---|---|---|
| 14.2.1 | No sensitive data in URLs or query strings | No tokens or e-mail addresses in URLs; IDs only. | R03, R10 | Devs | Review |
| 14.3.1 ⚠ 0001 | Clear authenticated data from client storage after logout (L1?) | Angular stores no token at all (0001, dev rule 3). On logout and on 401, Angular clears any cached user or profile state. | R03, R10 | Devs | Review |

### V15 Secure Coding and Architecture

| ID | Requirement | In EhB Connect | Risks | Owner | Check |
|---|---|---|---|---|---|
| 15.1.1 | Document risk-based remediation timeframes for vulnerable components | Tom sets e.g. critical/high within 7 days, others next sprint, in `docs/security`. | R12, R13 | Tom | Review |
| 15.2.1 | Components stay within those remediation timeframes | Dependabot + J1 dependency audits (enforced by J1; don't report vulnerable packages yourself). | R12, R13 | Tom | Verify |
| 15.3.1 | Return only the required fields, never whole data objects | Response DTOs (dev rule 6, SAT 5). Mass assignment (R05) comes from the risk assessment (SAT 4, dev rule 5), not from this L1 row. | R05, R10 | Devs | Review |

### V16 Logging and Error Handling

*The applicability scan says V16 applies, but the Notion draft has no V16 rows yet. **Gap for Tom.** Until rows are added, report error-handling issues against SAT 13 and dev rule 12, and logging issues as "outside the checklist".*

## Parked requirements (Later): report only when the trigger appears in the diff

When a diff meets a trigger, report it as **"Parked requirement triggered"**. Tom decides whether the row becomes active. Don't treat it as a violation yet.

| ID | Requirement | Trigger | Risks | Owner |
|---|---|---|---|---|
| 1.3.1 | Sanitize HTML from WYSIWYG editors with a well-known library | A rich-text editor or HTML input is added (e.g. project descriptions) | R07 | Devs |
| 4.4.1 | WebSockets only over TLS (WSS) | SignalR or WebSockets are added (e.g. live messaging in F7) | R09 | Devs |
| 5.2.1 | Only accept file sizes the app can process | Any file upload (e.g. profile pictures in F2) | R15 | Devs |
| 5.2.2 | Check file extension and that content matches it | Any file upload | — | Devs |
| 5.3.1 | Uploaded files never executed as server code | Any file upload | — | Devs |
| 5.3.2 | Internally generated file paths, no user-supplied filenames | Any file upload | — | Devs |
| 12.2.2 | External-facing services use publicly trusted TLS certificates | Public hosting config (domain, reverse proxy, Let's Encrypt) | R09 | Tom |
| 13.4.1 | No `.git`/`.svn` metadata in deployments | Deployment or publish config | R11, R14 | Tom |

## Not applicable: report only if the reason stops being true

| ID | Requirement | Why N/A | Revisit when |
|---|---|---|---|
| 1.2.5 | Protect against OS command injection | The app makes no OS or shell calls | `Process.Start` or a shell call appears |
| 1.5.1 | Restrictive XML parsers, XXE disabled | The API uses JSON only | XML input appears |
| 3.5.2 ⚠ 0001 | If relying on CORS preflight, sensitive calls must always trigger it | We use antiforgery tokens (3.5.1), not CORS preflight, as CSRF defence | Antiforgery is removed |
| 9.1.1 ⚠ 0001 | Validate token signature/MAC before trusting its contents | Identity cookie (0001); the framework protects the ticket; no token handling of our own | We issue our own JWT or tokens |
| 9.1.2 ⚠ 0001 | Algorithm allowlist, never `none` | Same as 9.1.1 | Same as 9.1.1 |
| 9.1.3 ⚠ 0001 | Keys only from trusted pre-configured sources (`jku`/`x5u`/`jwk`) | Same as 9.1.1 | Same as 9.1.1 |

*Out of scope for the whole checklist (chapter scan): V10 OAuth & OIDC (no SSO in the MVP), V17 WebRTC (no audio or video).*
