# 0001 – Authentication: ASP.NET Core Identity cookie

Status: Accepted · Date: 2026-12-03 · Owner: Tom

## Context

Our documentation disagreed on how users authenticate: the Canvas analysis describes an HttpOnly Identity cookie, `docs/security/dev-rules.md` describes JWT, and `main` uses `MapIdentityApi`, which can issue either an opaque bearer token or a cookie. The Angular app does not call the API yet, so this is the cheapest moment to choose. The Angular app and the API are served from the same origin (in development via `proxy.conf.js`).

Related risks and tests: R03 (session theft), R08 (CSRF), R11 (secrets in GitHub), SAT 8 (logout), SAT 10 (unauthenticated access).

## Options considered

- **A. Identity cookie (HttpOnly)**
  For: JavaScript cannot read the cookie, so XSS cannot steal the session; no signing key to manage; matches the Canvas analysis.
  Against: the browser sends the cookie automatically, so we need CSRF protection.
- **B. `MapIdentityApi` bearer tokens (opaque, with `/refresh`)**
  For: already on `main`; no CSRF risk, because the browser never attaches the token by itself.
  Against: Angular must store the token (XSS exposure); a token already issued cannot be revoked at logout, so SAT 8 fails; exposes endpoints we don't need (`/forgotPassword`, `/manage/*`, …).
- **C. Our own JWT**
  For: full control over claims and lifetime.
  Against: most work; a signing key to manage (R11); token storage in Angular; cannot be revoked at logout.

## Decision

We use ASP.NET Core Identity with an HttpOnly cookie. Angular never stores a token.

- **Interim (now, until the MVP):** keep `MapIdentityApi` and log in with `POST /login?useCookies=true`. Add cookie hardening, 401/403 responses instead of a redirect, and a default-deny `FallbackPolicy`.
- **Target (separate card):** our own `POST /api/auth/login` and `POST /api/auth/logout`; logout updates the security stamp. `MapIdentityApi` is removed.

## Consequences

### Server

Interim (hardening PR):
- Cookie options: `HttpOnly = true`, `SecurePolicy = CookieSecurePolicy.Always`, `SameSite = SameSiteMode.Strict`, short `ExpireTimeSpan` with `SlidingExpiration`.
- Override `Events.OnRedirectToLogin` and `Events.OnRedirectToAccessDenied` to return 401 and 403. By default Identity redirects to `/Account/Login`, so the API would answer with HTML instead of a status code (SAT 10).
- `FallbackPolicy` that requires an authenticated user; `[AllowAnonymous]` only on register and login.

Trello cards:
- **Antiforgery:** `AddAntiforgery(o => o.HeaderName = "X-XSRF-TOKEN")`, issue a JavaScript-readable `XSRF-TOKEN` cookie, validate on POST/PUT/PATCH/DELETE (R08).
- **Own login and logout:** login with `PasswordSignInAsync(..., lockoutOnFailure: true)`. Logout calls `SignOutAsync()` and `UpdateSecurityStampAsync(user)`, with a short `SecurityStampValidatorOptions.ValidationInterval`, so a copied cookie is rejected after logout (SAT 8, R03). `SignOutAsync()` alone only deletes the cookie in the browser.
- **Remove `MapIdentityApi`** once the own endpoints exist (smaller attack surface).
- **Rate limiting** on login and register (R01, R02).

### Frontend

- No token storage; no `AuthService` that keeps a token.
- Angular `HttpClient` reads the `XSRF-TOKEN` cookie and sends the `X-XSRF-TOKEN` header on relative, non-GET requests by itself. Do not write a custom interceptor for this.

### Docs to update

- `docs/security/dev-rules.md`: rules 1–4 (login and access).
- `.github/pull_request_template.md`: security checklist.
- Canvas analysis: 10.3 (C1, C4, C6), 10.6 (R03, R08), 12 (API documentation), 13 (technical feasibility).
