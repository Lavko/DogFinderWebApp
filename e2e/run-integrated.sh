#!/usr/bin/env bash
set -euo pipefail

cd "$(dirname "$0")"
root="$(cd .. && pwd)"
context="${DOGFINDER_E2E_DOCKER_CONTEXT:-default}"
if [[ "$(uname -s)" == Darwin && -z "${DOGFINDER_E2E_DOCKER_CONTEXT:-}" ]]; then
  context=desktop-linux
fi
docker_local() { docker --context "$context" "$@"; }

endpoint="$(docker_local context inspect "$context" --format '{{.Endpoints.docker.Host}}')"
if [[ "$endpoint" != unix://* ]]; then
  printf 'Integrated E2E requires a local Docker Unix socket.\n' >&2
  exit 1
fi

scratch="$(mktemp -d "${TMPDIR:-/tmp}/dogfinder-e2e.XXXXXXXX")"
api_pid=
frontend_pid=
cleanup() {
  local result=$?
  trap - EXIT
  for pid in "$frontend_pid" "$api_pid"; do
    if [[ -n "$pid" ]]; then
      kill "$pid" 2>/dev/null || true
      wait "$pid" 2>/dev/null || true
    fi
  done
  if [[ -s "$scratch/sql.cid" ]] && ! docker_local stop "$(cat "$scratch/sql.cid")" >/dev/null; then
    printf 'Could not stop the SQL Server container created by this run.\n' >&2
    result=1
  fi
  # The scratch directory and everything under it belong to this invocation.
  rm -r -- "$scratch"
  exit "$result"
}
trap cleanup EXIT
trap 'exit 130' INT
trap 'exit 143' TERM

printf 'Revision: %s\n' "$(git rev-parse HEAD)"
printf 'Environment: %s %s, Node %s, .NET %s, Docker context %s\n' \
  "$(uname -s)" "$(uname -m)" "$(node -v)" "$(dotnet --version)" "$context"
docker_local version --format 'Docker server: {{.Server.Version}}'

sql_password="E2e!$(node -p "require('node:crypto').randomBytes(18).toString('hex')")"
MSSQL_SA_PASSWORD="$sql_password" docker_local run --detach --rm \
  --cidfile "$scratch/sql.cid" --platform linux/amd64 --publish 127.0.0.1::1433 \
  --env ACCEPT_EULA=Y --env MSSQL_PID=Developer --env MSSQL_SA_PASSWORD \
  mcr.microsoft.com/mssql/server:2022-latest >/dev/null
sql_container="$(cat "$scratch/sql.cid")"
sql_binding="$(docker_local port "$sql_container" 1433/tcp)"
run_test_sqlcmd() {
  SQLCMDPASSWORD="$sql_password" docker_local exec --interactive --env SQLCMDPASSWORD "$sql_container" \
    /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -C -b "$@"
}

ready=false
for (( attempt = 0; attempt < 90; attempt++ )); do
  if run_test_sqlcmd -Q 'SELECT 1' >"$scratch/sql-ready.log" 2>&1; then
    ready=true
    break
  fi
  sleep 2
done
if [[ "$ready" != true ]]; then
  printf 'The disposable SQL Server did not become ready.\n' >&2
  exit 1
fi

export ConnectionStrings__DogFinder="Server=${sql_binding%:*},${sql_binding##*:};Database=DogFinder;User Id=sa;Password=$sql_password;Encrypt=True;TrustServerCertificate=True"
(
  cd "$root/backend"
  dotnet tool restore
  dotnet restore
  dotnet build --no-restore
  ASPNETCORE_ENVIRONMENT=Production DOTNET_ENVIRONMENT=Production \
    dotnet ef database update --no-build --project src/DogFinderApi.Infrastructure --startup-project src/DogFinderApi.Application
)
run_test_sqlcmd -d DogFinder < "$root/backend/scripts/local-trackers.sql"
run_test_sqlcmd -d DogFinder < integrated/trackers.sql

wait_for_address() {
  local pid="$1" log="$2" pattern="$3" address
  for (( attempt = 0; attempt < 60; attempt++ )); do
    address="$(sed -nE "$pattern" "$log" | head -n 1)"
    if [[ -n "$address" ]]; then
      printf '%s\n' "$address"
      return
    fi
    if ! kill -0 "$pid" 2>/dev/null; then break; fi
    sleep 1
  done
  printf 'Server did not report a loopback address in %s.\n' "$(basename "$log")" >&2
  return 1
}

(
  cd "$root/backend/src/DogFinderApi.Application"
  export ASPNETCORE_ENVIRONMENT=Development DOTNET_ENVIRONMENT=Development
  export LocalDevice__OwnerId=local-owner-1 LocalDevice__TrackerId=TRK-001
  exec dotnet bin/Debug/net10.0/DogFinderApi.Application.dll --urls http://127.0.0.1:0
) > "$scratch/api.log" 2>&1 &
api_pid=$!
DOGFINDER_E2E_API="$(wait_for_address "$api_pid" "$scratch/api.log" 's/.*Now listening on: (http:\/\/127\.0\.0\.1:[0-9]+).*/\1/p')"
# Register actual synthetic accounts and explicitly map the old local labels by stable IDs.
owners="$(DOGFINDER_REGISTER_API="$DOGFINDER_E2E_API" node --input-type=module <<'JS'
import { request } from '@playwright/test';
const ids = [];
for (const email of ['tracker-owner-1@example.test', 'tracker-owner-2@example.test']) {
  const api = await request.newContext({ baseURL: process.env.DOGFINDER_REGISTER_API });
  try {
    if ((await api.get('/api/auth/csrf')).status() !== 204) throw new Error('Fixture CSRF failed');
    const token = (await api.storageState()).cookies.find(cookie => cookie.name === 'XSRF-TOKEN');
    if (!token) throw new Error('Fixture CSRF token unavailable');
    const response = await api.post('/api/auth/register', {
      headers: { 'X-XSRF-TOKEN': token.value },
      data: { email, password: 'synthetic long passphrase' }
    });
    if (response.status() !== 201) throw new Error('Fixture registration failed');
    const { id } = await response.json();
    if (!/^[0-9a-f-]{36}$/i.test(id)) throw new Error('Invalid fixture account ID');
    ids.push(id);
  } finally {
    await api.dispose();
  }
}
process.stdout.write(ids.join(' '));
JS
)"
read -r owner1 owner2 <<< "$owners"
run_test_sqlcmd -d DogFinder -v Owner1UserId="$owner1" Owner2UserId="$owner2" < "$root/backend/scripts/map-local-owners.sql"
# Repeat the mapping to exercise idempotence in the disposable database.
run_test_sqlcmd -d DogFinder -v Owner1UserId="$owner1" Owner2UserId="$owner2" < "$root/backend/scripts/map-local-owners.sql"
unset ConnectionStrings__DogFinder sql_password

(
  cd "$root/frontend"
  export DOGFINDER_API_PORT="${DOGFINDER_E2E_API##*:}" FORCE_COLOR=0
  exec node node_modules/@angular/cli/bin/ng.js serve --host 127.0.0.1 --port 0
) > "$scratch/angular.log" 2>&1 &
frontend_pid=$!
DOGFINDER_E2E_FRONTEND="$(wait_for_address "$frontend_pid" "$scratch/angular.log" 's/.*Local:[[:space:]]+(http:\/\/127\.0\.0\.1:[0-9]+).*/\1/p')"

export DOGFINDER_E2E_API DOGFINDER_E2E_FRONTEND DOGFINDER_E2E_API_LOG="$scratch/api.log" DOGFINDER_E2E_ANGULAR_LOG="$scratch/angular.log"
./node_modules/.bin/playwright test --config playwright.integrated.config.ts "$@"
