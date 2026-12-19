# DogFinderApi

Run the following commands from `backend/` with the .NET 10 SDK, Docker
and Docker Compose v2. Use a local Docker engine with Linux containers.
SQL Server 2022 requires amd64. On Apple Silicon the local engine must
be able to run amd64 images under emulation.
Check `docker context show` before starting Compose. If your default context
is remote, run `export DOCKER_CONTEXT=desktop-linux` in the current shell
when using Docker Desktop for Mac.

## Local development

The Compose service uses SQL Server Developer for development and testing.
Starting it accepts the [SQL Server container license terms](https://aka.ms/useterms).
It binds only to 127.0.0.1:14333. Keep the same password for the lifetime
of the local volume. Use a unique strong password instead of the placeholder.
The following shell example assumes a password without semicolons or quotes.

```sh
export MSSQL_SA_PASSWORD='<replace-with-local-password>'
docker compose up -d --wait
export ConnectionStrings__DogFinder="Server=127.0.0.1,14333;Database=DogFinder;User Id=sa;Password=$MSSQL_SA_PASSWORD;Encrypt=True;TrustServerCertificate=True"
dotnet tool restore
dotnet restore
dotnet ef database update --project src/DogFinderApi.Infrastructure --startup-project src/DogFinderApi.Application
docker compose exec -T sql sh -c 'SQLCMDPASSWORD="$MSSQL_SA_PASSWORD" /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -C -b -d DogFinder' < scripts/local-trackers.sql
export LocalDevice__TrackerId=TRK-001
export LocalDevice__OwnerId=local-owner-1
dotnet run --project src/DogFinderApi.Application
```

EF creates the database if needed. Repeating the commands applies only pending
migrations and adds only missing synthetic trackers. The local script preserves
device bindings `TRK-001` to `local-owner-1` and `TRK-002` to `local-owner-2`.
It never replaces existing bindings or inserts measurements. User assignments
are initially empty and require explicit stable account IDs.
Run it only against the local Compose database. No fixtures or migrations run
on application startup.

The Development profile verifies connectivity before listening on
http://localhost:5255. Look for `DogFinder database connection verified.`
A missing connection string or an unreachable database stops development
startup. There are no routes yet, so GET / returns 404. Stop with Ctrl+C
and run `docker compose down` to keep the data volume.

Use the administrator login and self-signed certificate trust only for
isolated local development. Never commit credentials. Outside Development,
supply ConnectionStrings__DogFinder through deployment secrets with a
least-privilege account and a trusted certificate.

## Submit a synthetic device measurement

Only Development registers the POST operation. Use loopback with synthetic
data only. The server requires both LocalDevice settings above and checks
the development device binding in SQL Server on every submission. Missing bindings,
unknown trackers and mismatches return the same 404. Any local caller can
simulate the assigned device. This is not authentication. Never expose the
development host through a public interface or proxy.

From another terminal, submit a synthetic fix using the [OpenAPI contract](../contracts/openapi.yaml).

```sh
curl -i http://localhost:5255/api/trackers/TRK-001/positions \
  -H 'Content-Type: application/json' \
  -d '{"latitude":0,"longitude":0,"recordedAt":"2026-01-01T10:00:00.1234567Z"}'
```

A new measurement returns 201. Repeating it returns 200. Omitting speed
is equivalent to sending null. Changing coordinates or speed at the same
instant returns 409 and preserves the original. Invalid input returns 400.
Use UTC with a Z suffix and at most seven fractional digits. Submit delayed
fixes with their original device timestamps. SQL Server serializes writes
per tracker using a transactional EF Core update during the device binding and retry checks.

## Assign synthetic trackers locally

Register synthetic accounts through the Angular UI. Obtain each account's
immutable GUID from its authenticated `GET /api/auth/session` response or the
local database. Verify the account through a trusted channel, since the email
address is unconfirmed. Then explicitly choose which account receives all
history belonging to each legacy local owner label.

From `backend/`, export the actual synthetic account GUIDs and run the local
mapping script. Either variable may be empty to leave that label unmapped.

```sh
export OWNER1_USER_ID='<stable-account-guid>'
export OWNER2_USER_ID=''
docker compose exec -T sql sh -c 'SQLCMDPASSWORD="$MSSQL_SA_PASSWORD" /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -C -b -d DogFinder -v Owner1UserId="$1" Owner2UserId="$2"' sh "$OWNER1_USER_ID" "$OWNER2_USER_ID" < scripts/map-local-owners.sql
```

The script verifies the account IDs, creates each missing pair and leaves
other assignments intact. Unmapped trackers remain unassigned to accounts.
Run the script only with synthetic local data. The admin API and UI for
individual grant and revocation are delivered in #37–39.

## Read assigned tracker history

Sign in with the application cookie. GET `/api/trackers` lists only the
current account's tracker IDs in order. With no assignments it returns an
empty array. GET `/api/trackers/{trackerId}/positions` requires the same
session and current membership. Anonymous or expired sessions receive 401.
Unknown, detached and foreign tracker IDs receive identical 404 responses.
Admins have the same route visibility as Users. Development remains
loopback-only and external environments require HTTPS.

For direct diagnostics, use a cookie jar obtained from the authentication
API and request the route without exposing credentials or tokens in logs.

```sh
curl -b /path/to/local-session-cookies -G http://localhost:5255/api/trackers/TRK-001/positions \
  --data-urlencode 'from=2026-01-01T00:00:00Z' \
  --data-urlencode 'to=2026-01-02T00:00:00Z' \
  --data-urlencode 'limit=100'
```

Supply UTC timestamps with a Z suffix. The interval includes `from`, excludes
`to` and must be positive and at most seven days. The default and maximum
page size is 5000. Results follow device time, then internal ID. An empty
`positions` array with `hasRecordedPositions: true` means the tracker has
history outside the returned page. A false flag means it has never reported.

Pass each non-null `nextCursor` as `cursor` with the same tracker and bounds.
ASP.NET Core Data Protection protects the continuation key. Invalid queries
and mismatched cursors return 400 for currently assigned trackers. Each page
rechecks membership before calculating positions or metadata. Pages do not
share a database snapshot. Refresh without a cursor to include delayed
measurements earlier than the last returned point.

## Tracking schema and SQL review

Tracker identifiers use the OpenAPI alphabet and case-sensitive comparisons.
Both Trackers.Id and Positions.TrackerId reject whitespace, including trailing
spaces that SQL Server can otherwise ignore during foreign key comparisons.
Positions store WGS84 degrees and optional speed in m/s. SQL Server assigns
CreatedAt in UTC. RecordedAt is the device timestamp. Both retain seven
fractional digits. The unique (TrackerId, RecordedAt) index supports equality
on tracker and a time range ordered by RecordedAt, then Id. The clustered Id
is already available as the row locator and timestamps cannot tie within a
tracker. There is no separate index for the foreign key or the ordering.
Check the development device binding for writes and current account membership for reads.

The `SharedTrackerAssignments` migration creates a unique pair of stable user
ID and exact tracker ID. It preserves all existing trackers, positions and
legacy device labels, and starts with empty membership. The labels are renamed
to `LocalDeviceOwnerId` and can be null for trackers without a local device
binding. The reverse migration drops membership data and restores the original
binding column, refusing rollback if a tracker has no legacy binding. Verify
rollback only on a disposable database.

The SQL in `scripts/review/` is a review snapshot of both migration directions.
Use EF for local setup. To reproduce the SQL with the connection string exported, run

```sh
dotnet ef migrations script 0 CreateTracking --project src/DogFinderApi.Infrastructure --startup-project src/DogFinderApi.Application
dotnet ef migrations script CreateTracking 0 --project src/DogFinderApi.Infrastructure --startup-project src/DogFinderApi.Application
dotnet ef migrations script ExactProviderIdentity SharedTrackerAssignments --project src/DogFinderApi.Infrastructure --startup-project src/DogFinderApi.Application
dotnet ef migrations script SharedTrackerAssignments ExactProviderIdentity --project src/DogFinderApi.Infrastructure --startup-project src/DogFinderApi.Application
dotnet ef migrations has-pending-model-changes --project src/DogFinderApi.Infrastructure --startup-project src/DogFinderApi.Application
```

The original CreateTracking reverse script drops Positions before Trackers
and **deletes all tracking data**. Only test rollback on a disposable database. Do not apply migrations
automatically in production.

## Validation

Tests start a disposable SQL Server instance. No Compose service or local
password is required. Allow time for the first image download. With older
Docker engines reporting a maximum API version of 1.43, run
`export DOCKER_API_VERSION=1.43` in the test shell before testing.

```sh
dotnet restore
dotnet build
dotnet test
```

See [ADR 0003](../docs/adr/0003-layered-backend.md) for the current architecture and [ADR 0001](../docs/adr/0001-backend-architecture.md) for its history.

## Application authentication

The account migrations add ASP.NET Core Identity accounts, roles, external
login keys and database-backed session expiry. Existing tracking tables
remain unchanged. Use the standard `dotnet ef database update` command.
Reviewed forward and reverse scripts for the new migration are in
`scripts/review/CreateAccounts.sql` and `scripts/review/UndoCreateAccounts.sql`.
The reverse account migration deletes account, login, role and application session
data. The subsequent `ExactProviderIdentity` migration uses a binary collation
and a non-space key suffix to preserve case and trailing spaces in provider
subjects. It upgrades existing login keys in place. Its reverse migration
restores the original keys and refuses rollback if identities would collide
under the previous database collation. Review both directions in
`scripts/review/ExactProviderIdentity.sql` and
`scripts/review/UndoExactProviderIdentity.sql`. Use a disposable database
when verifying rollback.

Run the Angular application and use **Sign in / Account** on the landing
page. Register with a synthetic email and a 15–128 character password.
Browser mutations require antiforgery tokens. Sessions expire after eight
hours and logout invalidates the session in SQL Server. Password failures
atomically update the account lockout counter. Successful provider sign-in
rotates the previous session captured in protected OIDC state, including Apple's
cross-site POST. Provider failures produce only fixed diagnostics without
callback contents. Email confirmation
and password recovery are outside this release.

Provider sign-in is disabled until the following server settings are supplied
through a trusted local environment or secret manager:

- `Authentication__Google__ClientId` and `Authentication__Google__ClientSecret`.
- `Authentication__Apple__ClientId` (Services ID), `Authentication__Apple__TeamId`,
  `Authentication__Apple__KeyId` and `Authentication__Apple__PrivateKey` (PEM).

Register the actual browser-origin callback URLs
`/api/auth/google/callback` and `/api/auth/apple/callback` with the respective
provider. The Apple web flow requires a registered HTTPS domain and associated
developer app. Local tests use fake providers and do not require live credentials.
Provider keys and secrets belong on the server and must never be committed
or logged. Production deployment requires patched .NET runtimes, HTTPS,
trusted host configuration, protected/persistent Data Protection keys and
the remaining tracker access and device authentication tasks. See
[ADR 0002](../docs/adr/0002-authentication-and-tracker-access.md).

For review, regenerate the account migration SQL with the connection string
exported:

```sh
dotnet ef migrations script CreateTracking CreateAccounts --project src/DogFinderApi.Infrastructure --startup-project src/DogFinderApi.Application
dotnet ef migrations script CreateAccounts CreateTracking --project src/DogFinderApi.Infrastructure --startup-project src/DogFinderApi.Application
dotnet ef migrations script CreateAccounts ExactProviderIdentity --project src/DogFinderApi.Infrastructure --startup-project src/DogFinderApi.Application
dotnet ef migrations script ExactProviderIdentity CreateAccounts --project src/DogFinderApi.Infrastructure --startup-project src/DogFinderApi.Application
```
