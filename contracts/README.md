# Tracking contract

Edit [openapi.yaml](openapi.yaml) first. It defines the tracking operations
from Story #6, account authentication for Story #21, tracker visibility for Story #22 and the administrative operations specified in #29.

## Regenerate and verify

Run from the repository root. Tested with Node 24.15.0, npm 11, Java 25,
Git, curl and rsync. The commands require access to npm and Maven Central.
The script pins Redocly CLI 2.94.0 and verifies the SHA-256 of OpenAPI
Generator 7.28.0 before running its typescript-angular generator for Angular
22.3.3. No global installation of either CLI is needed.

```sh
node contracts/client.mjs generate
node contracts/client.mjs check
cd frontend
npm ci
npm run lint
npm run test:ci
npm run build
```

Both modes lint the contract, validate embedded examples and run the
generator validator. Invalid examples fail lint. The local server URL
and missing license metadata produce two expected recommendations.
The repository has no declared API license.

Generation replaces the contents of `frontend/generated/tracking/` with
TypeScript only, normalizing whitespace. Keep handwritten files elsewhere.
Commit the contract and client together. Use `check` alone to compare
a fresh generation with the working tree without updating it.
The Angular build includes the generated source. Tests exercise its HTTP
requests against a mock transport, including the device-only POST.
The map will use GET through the development proxy with `provideApi('')`
in #9. Keep full UTC strings to preserve sub-millisecond precision.

## Local access and implementation handoff

Device writes remain restricted to synthetic Development data and a trusted
server-side device binding. Browser tracker reads require an application
cookie and current membership on every page, including metadata. Unknown,
detached and foreign IDs share the 404 response. A cursor only carries paging
state. Users and Admins have identical history scope.
The generated administrative account, tracker and assignment operations are
the contract for #37–39. They require Admin authorization and CSRF validation
on PUT and DELETE. Their backend and UI arrive in those tasks. The development
proxy continues to block those mutations until they are implemented. The
current branch provides the own-tracker listing and authenticated history.

| Task | Checks beyond schema validation |
| --- | --- |
| #15 | Preserve UTC precision, enforce the unique tracker/time key and generate createdAt in SQL Server. |
| #7 | Exercise first, retry and conflict examples in sequence. Check 201, 200 and 409, including concurrent submissions and delayed fixes. |
| #8 | Test [from, to), the seven-day limit, cursor binding, order, scope and both empty states. |
| #9 | Use the generated read operation and retain an unchanged range throughout pagination. |
| #16 | Verify the integrated flow against the real API and isolated SQL Server. |
| #41 | Check anonymous access, exact assignment membership and revocation on every history page. |
| #42 | Use the generated assigned-tracker listing and clear private route state on session and tracker changes. |

## Authentication contract

Registration, login, logout and session operations are consumed through the
generated AuthenticationService. Browser POSTs obtain the antiforgery token
from the CSRF endpoint first. Provider start and callback operations are
browser redirects. Do not fetch provider start using the generated AJAX method.
The API returns only a session summary and sets the HttpOnly cookie. See
[ADR 0002](../docs/adr/0002-authentication-and-tracker-access.md).
