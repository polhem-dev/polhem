#!/usr/bin/env bash
# Starts the test database containers of a CI job and returns without waiting for them to be ready.
# `prepare-test-databases.sh`, run later in the same job, waits for them, creates the databases and exports the
# connection strings. The jobs that run database tests share the two scripts: `build` and `aot` of
# `.github/workflows/build-ci.yml`, and `scan` of `.github/workflows/sonarcloud.yml`.
#
# Run it as early as possible: the containers then get ready in the background while the job sets up and builds
# (an Oracle cold start takes 45-90 seconds).
#
# They are plain containers and not `services:` of the job, because `services:` supports no `if:`: it can neither depend
# on the mode nor be left out when only documents changed.
#
# Input: the `FULL` environment variable, the `full` output of `resolve-db-scope.sh`. `false` starts SQL Server only
# (SQLite needs no container); `true` starts PostgreSQL, MySQL and Oracle as well.
#
# The passwords are those of throwaway containers that only this job can reach.
set -euo pipefail

if [[ "${FULL:-}" != true && "${FULL:-}" != false ]]; then
  echo "::error::FULL must be true or false, got '${FULL:-}'" >&2
  exit 1
fi

SQLSERVER_IMAGE=mcr.microsoft.com/mssql/server:2022-latest
POSTGRESQL_IMAGE=postgres:17
MYSQL_IMAGE=mysql:8.0
ORACLE_IMAGE=gvenzl/oracle-free@sha256:c9803db54238b5be268c7f5916e3c5811ef106e58aeb2f1f9b690c135ed50672

images=("$SQLSERVER_IMAGE")
if [[ "$FULL" == true ]]; then
  images+=("$POSTGRESQL_IMAGE" "$MYSQL_IMAGE" "$ORACLE_IMAGE")
fi
# The pulls run in parallel. `wait` ignores a failed one; `docker run` then pulls that image again and fails the step
# if it still cannot.
for image in "${images[@]}"; do
  docker pull --quiet "$image" &
done
wait

docker run -d --name polhem-sqlserver -p 1433:1433 \
  -e ACCEPT_EULA=Y -e 'MSSQL_SA_PASSWORD=PolhemTest_Password123!' \
  "$SQLSERVER_IMAGE"

if [[ "$FULL" == true ]]; then
  docker run -d --name polhem-pg -p 5432:5432 \
    -e POSTGRES_USER=testuser -e POSTGRES_PASSWORD=testpass -e POSTGRES_DB=common \
    "$POSTGRESQL_IMAGE"
  docker run -d --name polhem-mysql -p 3306:3306 \
    -e 'MYSQL_ROOT_PASSWORD=PolhemTest_Password123!' -e MYSQL_DATABASE=common \
    -e MYSQL_USER=testuser -e MYSQL_PASSWORD=testpass \
    "$MYSQL_IMAGE"
  docker run -d --name polhem-oracle -p 1521:1521 \
    -e 'ORACLE_PASSWORD=PolhemTest_Password123!' -e APP_USER=testuser \
    -e APP_USER_PASSWORD=testpass \
    "$ORACLE_IMAGE"
fi
