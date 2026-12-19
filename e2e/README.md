# DogFinder browser tests

Use Node.js 24 and npm 11. The integrated suite also requires the .NET 10 SDK,
Bash and a running local Docker engine with support for Linux amd64 containers.
On Apple Silicon, enable amd64 emulation in Docker Desktop.

From the repository root, install the dependencies and Chromium:

```sh
npm --prefix frontend ci
npm --prefix e2e ci
cd e2e
npx playwright install chromium --only-shell
```

## Run the suites

Run these commands from `e2e/`.

```sh
npm test -- landing.spec.ts
npm test
npm run test:integrated
```

The first command verifies the API-independent landing page. The second checks output directory isolation and runs
the landing and mock map suites. They need no running backend or database.
The integrated command runs real-stack authentication and tracker scenarios on desktop and mobile. You can pass Playwright flags, such as `-- --project desktop`.
The two suites write to sibling directories under `test-results/`.
The default suite uses `mock/` and the real-stack suite uses `integrated/`.

The runner selects the local Docker Desktop context on macOS and the default
local socket context elsewhere. Set `DOGFINDER_E2E_DOCKER_CONTEXT` to choose
another Unix-socket context. The runner rejects remote context URLs.
It creates a separate SQL Server Developer container with a generated
password and a temporary loopback port, applies the EF Core migrations, and
loads synthetic tracker bindings, registers synthetic accounts and runs the explicit assignment mapping by stable account ID. It starts the Development API and
Angular on separate temporary loopback ports. Direct device submissions go
to the API, while the browser reads tracker history through Angular's proxy.
Only explicit account authentication POST paths are forwarded.
On exit, the runner stops its own processes and container and removes its
temporary logs. It does not use or remove the regular development database.

## Evidence for story #6

The runner prints the Git revision, host, Node, .NET and Docker versions
before running the tests. The browser uses Chromium at 1440×900 and 390×844
with a fixed synthetic clock and the Europe/Warsaw time zone.

| Criterion | Check | Source |
| --- | --- | --- |
| AC-01 | Landing works without the API. Keyboard navigation opens the first assigned tracker and renders the stored route. | Landing suite and live API/SQL Server |
| AC-02 | The signed-in user's second tracker has no recorded measurements. | Live API/SQL Server |
| AC-03 | A failed read clears loading. Retry reuses the bounds and restores results. | Injected HTTP 503 followed by a live API response |
| AC-04 | All six presets, custom UTC bounds, range validation and cancellation are verified. | Live API/SQL Server with one real response held by Playwright |
| AC-05 | The timestamp list preserves device order and the latest label shows local time with fractional seconds. | Live API/SQL Server |
| AC-06 | The five-minute filter and a custom range show a single marker. | Live API/SQL Server |
| AC-07 | Empty interval and no history differ. Both an unknown tracker and a tracker assigned to a different owner are unavailable. | Live API/SQL Server |
| AC-08 | Delayed POST is retained, an identical retry returns 200, and a conflicting retry returns 409. Two cursor pages preserve the original fixes in order. | Live API/SQL Server. Playwright requests a page size of two. |
| AC-09 | Check keyboard navigation, attribution and no horizontal overflow on desktop and mobile. | Local tile fixture. The mock map suite also injects tile failure. |
| AC-10 | Device POST flows through SQL Server, GET and Angular to Leaflet vertices, endpoint markers and timestamps. The geometry is compared with the fixture coordinates projected from a rendered tile. | Live API/SQL Server |

The integrated suite submits fixes through POST and gives the second owner
a separate fixture row in SQL to make the access check meaningful. It verifies
that an unauthorized device cannot write and that changing the viewed tracker
clears the previous route. The suite checks API and Angular logs for the
synthetic coordinate values. Tile requests use a local image fixture and the
integrated browser blocks other external traffic.

The browser suites also exercise the account screens. Mock tests cover
provider navigation and cancellation, signup errors and logout. The isolated
suite checks real email registration, session restoration after reload, logout
and sign-in through the Angular read/write allowlist and SQL Server.
Signed mock Google and Apple protocol callbacks are covered by the backend
authentication integration tests. Live provider checks require developer
configuration.

## Evidence for Story #22

The real-stack setup rejects anonymous list/history requests and verifies
that separate signed-in accounts see only their own tracker IDs and histories.
The map tests cover assignment selection, no assignments, anonymous direct
access, account changes, logout, revoked continuation pages and regrant.
The xUnit SQL Server suite verifies sharing, full pre-grant history and
independent revocation. Administration operations and the complete Epic #19
workflow remain in #37–39 and #43.
