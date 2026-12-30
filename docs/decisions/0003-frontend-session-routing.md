# 0003 – Frontend route protection and expired-session handling

Status: Proposed · Date: 2026-12-28 · Owner: Greet · Depends on PR #64 for the actual login/logout UI

## Context

Decision 0001 uses an HttpOnly ASP.NET Core Identity cookie. Angular cannot inspect
that cookie. Direct navigation to a private view must therefore not rely on a
client-side authentication flag. API access and ownership checks remain enforced
on the server (dev rules 1–3, SAT 10).

## Decision

- Add authenticated, read-only `GET /api/auth/session`: 204 for a valid session,
  401 for a missing/invalidated session. No response body or identity data;
  no-store caching policy.
- Place every private Angular view inside a single `canActivateChild` route
  group. The guard checks the server on activation, without caching session
  state. Any non-204 result (including network errors and timeout) blocks the
  view. Distinguish an unauthenticated session from an unavailable service.
- Register one HTTP interceptor for the entire Angular HttpClient. Redirect
  protected root-relative `/api/...` requests on 401 to login; deduplicate
  simultaneous redirects, and rethrow the original error to the caller.
- Login, registration, logout and the guard's session probe handle their own
  authentication errors. Do not treat 403, 400, network errors, server errors
  or external API failures as expired sessions. No automatic replay of requests.
- No tokens, IDs, persistent client session state, custom Authorization header
  or custom XSRF interceptor. The login URL contains only a fixed UI reason,
  not session data. Existing cookie authentication and ownership rules stand.

## Consequences

All current private pages (overview, find projects, skill exchange, project
matches, messages, profile) are protected. New private routes must be added to
the guarded group; new API services should use the existing relative URL convention.
The guard is a navigation/UX control, not an authorization boundary. Every backend
controller must still check authentication and ownership, and components must
handle non-401 errors appropriately. The session check makes one additional API
request on activation of a private child route. A 401 on a later API call still
handles expiry after navigation. Automatic polling, custom login endpoints,
antiforgery, role-specific route guards and replay/return-to-original-page are
out of scope.

## Verification

- Unit tests for route coverage, the guard and interceptor.
- With a local database, register/login (PR #64), open every protected route,
  refresh a private route, logout and revisit it. Test a valid cookie (204),
  missing/expired/copy invalidated on logout (401), and server unavailability.
- Verify the cookie is still HttpOnly; backend endpoints return 401 without a
  session even if Angular is bypassed. Test 403 separately and check the
  original HTTP failure still reaches the calling component.
