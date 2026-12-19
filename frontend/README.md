# DogFinderApp

Use Node.js 24.15.0 or a newer 24.x release and npm 11. Run commands from `frontend/`.

## Local development

```sh
npm ci
npm start
```

Open http://localhost:4200/ to see the centered “Welcome to DogFinder!”
heading. The landing page works without an API or database.

## Local tracker history API

Start SQL Server, apply migrations, load synthetic trackers and run the
Development API using the [backend setup](../backend/README.md).
Register a synthetic account and explicitly assign it using the local mapping
script in the backend instructions. In a separate shell, run `npm ci` and `npm start`
from this directory. The Angular development server proxies `/api/**` to
the loopback API on port 5255. Tracking requests through the proxy are read-only.
Authentication permits only the explicitly listed POST paths below.
Other methods receive a local 404. Use the backend URL directly for synthetic
device submissions. Keep both servers local and use synthetic data.

The generated client uses a same-origin base URL. Provide `TrackerHistory`
at the consuming feature's route or component. Call `load(trackerId, range)`
and read its `state` signal. The default range is the last 24 hours. Custom
ranges accept Date values representing the chosen instants. `retry()`
restarts a failed read from page one with the original UTC bounds. Coordinates
are published only after all pages arrive, in server order, with measurement
timestamps preserved as UTC strings. The landing page can run independently
of these services.

## Tracker map

Use **Open tracker map** from the landing or account page. The map verifies
the application session and loads current tracker IDs before requesting
history. The tracker picker offers only current assignments. With no assignments
the page shows an empty state. A direct unavailable tracker URL displays the
same unavailable state as a detached tracker. Use **Refresh trackers** to
recheck assignments and **Refresh route** to start a new page sequence.
Account changes, logout, expiry and detected access loss clear the route,
timestamps and in-flight page requests.
The map defaults to the last 24 hours. Custom ranges use local start and end
times, include the start, exclude the end, and span at most seven days.
The latest fix and the measurement list show local times with the fractional
seconds supplied by the device. The list remains available when map tiles fail.

Development builds use the OpenStreetMap tile service for interactive viewing
with synthetic routes. The browser handles tile caching and sends its normal
origin referrer. See the [tile usage policy](https://operations.osmfoundation.org/policies/tiles/).
To switch the provider, configure the URL, linked attribution and maximum
zoom in `src/app/tracker-map/tile-provider.development.ts`. Production builds
disable external tiles by default.

## Validation

```sh
npm ci
npm run lint
npm run test:ci
npm run build
```

ESLint checks TypeScript and Angular templates. The Angular test builder runs
Vitest with jsdom. The CI command also starts Angular and a disposable
loopback HTTP stub to verify the proxy policy. Run `npm run test:proxy`
to run that check by itself. Use `npm test` for watch mode. The production build writes
static files to `dist/DogFinderApp/browser/`.

## Browser tests

After installing frontend dependencies, run the following from `frontend/`.
Playwright starts the frontend on port 4205 and tests desktop and mobile
Chromium viewports without a backend. The map tests intercept API and tile
requests and use deterministic fixtures.

```sh
cd ../e2e
npm ci
npx playwright install chromium --only-shell
npm test
```

## Local PrimeNG license

For licensed local development, create the ignored file `frontend/prime-license.local.ts`:

```ts
export const primeLicense = 'YOUR_DEVELOPMENT_KEY';
```

Run `npm start -- --configuration local` on localhost. Angular substitutes this
file only for the local configuration. Anyone with access to that development
server can read the key. Never publish its output or commit the file.

The default start, tests and production build do not require this file.
Without a key, PrimeUI may display a license warning. Configure deployment
licensing separately before publishing the application.

## Sign in and account

Open **Sign in / Account** from the landing page. The account screens use the
generated authentication service and keep session state in memory. Refreshing
the account page checks the server session. The development proxy permits
only the authentication POSTs (registration, login, logout and Apple callback)
in addition to GET and HEAD. Browser device writes remain blocked.

Google and Apple links use full-page navigation to the server's OIDC start
endpoint. Redirects and secrets are managed on the backend. See the backend
authentication instructions for provider setup. Tracker reads require current
account membership. Administrative management is specified in the OpenAPI
contract and implemented in subsequent tasks.
