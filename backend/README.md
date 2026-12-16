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
dotnet ef database update --project src/DogFinderApi
docker compose exec -T sql sh -c 'SQLCMDPASSWORD="$MSSQL_SA_PASSWORD" /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -C -b -d DogFinder' < scripts/local-trackers.sql
dotnet run --project src/DogFinderApi
```

EF creates the database if needed. Repeating the commands applies only pending
migrations and adds only missing synthetic trackers. The local script assigns
`TRK-001` to `local-owner-1` for the map and `TRK-002` to `local-owner-2` for
isolation checks. It never replaces existing owners or inserts measurements.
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
Keep owner checks in the read and ingestion slices.

The SQL in `scripts/review/` is a review snapshot of both migration directions.
Use EF for local setup. To reproduce the SQL with the connection string exported, run

```sh
dotnet ef migrations script 0 CreateTracking --project src/DogFinderApi
dotnet ef migrations script CreateTracking 0 --project src/DogFinderApi
dotnet ef migrations has-pending-model-changes --project src/DogFinderApi
```

The reverse script drops Positions before Trackers and **deletes all tracking
data**. Only test rollback on a disposable database. Do not apply migrations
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

See [ADR 0001](../docs/adr/0001-backend-architecture.md) for the architecture.
