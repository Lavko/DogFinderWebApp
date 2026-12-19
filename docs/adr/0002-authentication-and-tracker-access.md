# ADR 0002 — Authentication and tracker access

Accepted for #27 under #19, supporting #21–24.

## Identity and credentials

Use ASP.NET Core Identity with EF Core and SQL Server. Accounts have immutable GUIDs, a normalized unique email, a confirmation flag and an application role. Use Identity's versioned password hasher and UserManager, configured for 210,000 PBKDF2 iterations. Never store plaintext passwords. Accept passwords of 15–128 characters without composition rules. Apply rate limits and Identity lockout to credential attempts. SQL Server updates the lockout counter and threshold atomically, and successful password verification resets the counter only while the account is unlocked. Credential failure returns a generic response.

Public registrations, including external sign-in, receive User. Email/password signup signs in immediately and leaves email unconfirmed. Email confirmation, recovery and account linking are deferred.

Google and Apple use server-side OpenID Connect authorization code flows. Google uses PKCE, Apple uses its signed client secret and form POST callback. Validate provider signatures, issuer, audience, expiration, nonce and correlation using the framework handler. Match the provider and immutable subject before considering email. Store the subject with a binary collation and a non-space suffix so SQL equality preserves case and trailing spaces. A first external sign-in needs a valid verified email. On email collision return a fixed error suggesting the original sign-in method. Never attach a login to an account solely by email. Repeat sign-in works with no email claim and never silently replaces the stored address. Provider tokens, codes, client keys and callback payloads must not be logged or sent to Angular. Suppress raw OIDC handler diagnostics and emit a fixed provider failure message. Cancellation and invalid callbacks create no account or session.

## Sessions and API surface

Use same-origin Angular and API communication with an HttpOnly application authentication cookie. The cookie contains a protected ticket with the stable account ID and random session ID. Persist the session ID, account and absolute expiry in SQL Server. Recheck session validity, expiry and current role on each request. Login rotates the session. Logout invalidates that session in storage and deletes its cookie. Capture the previous session in the framework-protected OIDC state and revoke it only after successful sign-in, even when the cross-site Apple callback omits the application cookie. Default absolute lifetime is eight hours with no sliding extension. A reload obtains current session state from the API. Angular keeps session data in memory and clears it on a 401 or logout. Do not store credentials or tokens in browser storage.

Use Secure cookies and HTTPS except for the explicitly local Development HTTP environment. SameSite=Lax protects the application cookie; provider nonce and correlation cookies follow the framework's secure cross-site callback policy. Use ASP.NET antiforgery with a JavaScript-readable request token cookie and a matching Angular XSRF header for all browser state changes, including anonymous signup and sign-in. Provider callbacks instead validate protocol state and nonce. Limit auth responses to generic ProblemDetails or fixed same-origin redirects. Disable caching of auth responses.

## Roles and tracker visibility

| Operation | Anonymous | User | Admin |
| --- | --- | --- | --- |
| Public registration and login | Allowed | Allowed | Allowed |
| Session and logout | 401 | Own session | Own session |
| Tracker listing and history (#41) | 401 | Current assignments only | Current assignments only |
| Account listing and assignment management (future #34–39) | 401 | 403 | Allowed |

Grant Admin outside the app by stable account ID through an operator-controlled procedure (#34). Never accept a role in public registration, external claims or browser data. For administration show stable ID, email and confirmation status, and verify identity through a trusted channel before granting sensitive access to an unconfirmed address. A matching unverified email proves nothing about the person. No in-app role editing.

The #36 migration creates the many-to-many TrackerAssignments table and keeps existing synthetic owner labels as nullable local device bindings. Membership starts empty. A local operator maps known labels to explicitly verified stable account IDs, leaving unmapped trackers unassigned. Unique pair membership allows concurrent independent grants and idempotent repeats. The membership check must be applied on every listing and history page, before calculating history metadata. A cursor only encodes paging state. Unknown and inaccessible tracker IDs return identical 404 responses. Grant shares all historical data and requires confirmation in the admin UI. Revocation affects the next request for that member only. Regrant restores full history. On logout, switch or access loss cancel reads and clear the rendered route. The #41 read boundary requires an application session and assignment in every environment. Development is loopback-only and external environments require HTTPS. The synthetic device POST retains its Development-only binding independently from account membership. Administrative API operations are specified in #29 and implemented in #37–39. Device authentication and public rollout remain separate.

## Configuration and verification

Keep secrets server-side in local user secrets or deployment secret storage. Google requires an OAuth client ID, secret and registered callback URL. Apple needs a Services ID, Team ID, key ID, signing key and registered HTTPS domain callback. The Apple private key signs short-lived ES256 client-secret JWTs. Neither provider is enabled without its configuration. The application uses fixed callback and return paths; no caller-supplied return URLs.

Local tests use isolated SQL Server, fake signed provider tokens, synthetic accounts and loopback browsers. Live provider smoke checks depend on separately supplied developer credentials and callback configuration. Apple does not support a localhost return URL. Record these checks separately before rollout.

Duplicate signup fails even with different casing; a Google subject with the same email as a password account is refused; an existing Apple subject without a repeat email resolves to its original account; an Admin without membership cannot read a route; sharing a tracker with B leaves A's membership intact on B's revocation.

## References
- [ASP.NET Core Identity configuration](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/identity-configuration?view=aspnetcore-10.0)
- [ASP.NET Core OIDC](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/configure-oidc-web-authentication?view=aspnetcore-10.0)
- [ASP.NET Core antiforgery](https://learn.microsoft.com/en-us/aspnet/core/security/anti-request-forgery?view=aspnetcore-10.0)
- [Google OpenID Connect](https://developers.google.com/identity/openid-connect/openid-connect)
- [Apple developer web configuration](https://developer.apple.com/documentation/signinwithapple/configuring-your-environment-for-sign-in-with-apple)
- [Apple authorization](https://developer.apple.com/documentation/signinwithapplerestapi/request-an-authorization-to-the-sign-in-with-apple-server.)
- [OWASP session management](https://cheatsheetseries.owasp.org/cheatsheets/Session_Management_Cheat_Sheet.html)
