#!/usr/bin/env bash
# Waits for the containers `start-test-databases.sh` started, creates the test databases, and writes the connection
# strings to `$GITHUB_ENV`, so every later step of the job runs the tests of those databases.
#
# Only the databases of the mode get a connection string. In lite mode `[DbFact]` skips the tests of the other three
# because their variable is not set (tests/Polhem.Tests.Shared/DbFactAttribute.cs), and SharedDatabaseState leaves
# those databases out, so no test code depends on the mode. `RequiredTestDatabaseGateTests`
# (tests/Polhem.Db.UnitTests) fails when a database the mode requires has no connection string.
#
# Every client runs inside its container, which ships it. Installing sqlcmd on the runner took apt and Ubuntu's package
# mirrors, and a mirror the runner could not resolve failed every build (2026-11-11).
#
# Input: the `FULL` environment variable, as for `start-test-databases.sh`.
set -euo pipefail

if [[ "${FULL:-}" != true && "${FULL:-}" != false ]]; then
  echo "::error::FULL must be true or false, got '${FULL:-}'" >&2
  exit 1
fi

export SA_PASSWORD='PolhemTest_Password123!'
export MYSQL_PWD='PolhemTest_Password123!'

# wait_for <container> <command...>: retries the command until it succeeds, for up to three minutes.
wait_for() {
  local name="$1"; shift
  for _ in $(seq 1 90); do
    if "$@" > /dev/null 2>&1; then
      echo "$name ready"
      return 0
    fi
    sleep 2
  done
  echo "$name did not become ready in time" >&2
  docker logs --tail 50 "$name" >&2 || true
  exit 1
}

sqlserver() {
  local statement="$1"
  docker exec polhem-sqlserver /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$SA_PASSWORD" -C -b -Q "$statement"
}

# Oracle's health check passes once the database is open, before the image has created `testuser`. The image prints
# this line after its whole setup. `grep` reads to the end instead of using `-q`: exiting at the match would fail
# `docker logs` with SIGPIPE, and `pipefail` would report that as "not ready".
oracle_ready() {
  docker logs polhem-oracle 2>&1 | grep -F 'DATABASE IS READY TO USE!'
}

wait_for polhem-sqlserver sqlserver "SELECT 1"
sqlserver "CREATE DATABASE common; CREATE DATABASE company; CREATE DATABASE log;"

# SharedDatabaseState replaces {@DbName} with the category (common, company, log) for each DatabaseItem, which gives
# one physical database per category. SQLite has no server: a shared in-memory cache lets several connections see the
# same database, and leaves nothing to clean up.
{
  echo "POLHEM_TEST_CONNSTR_SQLSERVER=Server=localhost,1433;Database={@DbName};User Id=sa;Password=$SA_PASSWORD;Encrypt=True;TrustServerCertificate=True;"
  echo 'POLHEM_TEST_CONNSTR_SQLITE=Data Source=file:polhem_test_{@DbName}?mode=memory&cache=shared'
} >> "$GITHUB_ENV"

if [[ "$FULL" != true ]]; then
  exit 0
fi

# PostgreSQL and MySQL are asked over TCP. While their images run the first-time setup, a temporary server answers on
# the local socket only, so a check through the socket would pass too early.
wait_for polhem-pg     docker exec polhem-pg pg_isready -h 127.0.0.1 -U testuser
wait_for polhem-mysql  docker exec -e MYSQL_PWD polhem-mysql mysqladmin ping -h 127.0.0.1 -u root
wait_for polhem-oracle oracle_ready

# Both images already created `common`. `testuser` is a superuser in PostgreSQL; in MySQL it needs the grants, and the
# `polhem_%` one lets the database initialization tests create and drop databases of their own.
docker exec polhem-pg createdb -h 127.0.0.1 -U testuser company
docker exec polhem-pg createdb -h 127.0.0.1 -U testuser log
docker exec -e MYSQL_PWD polhem-mysql mysql -h 127.0.0.1 -u root -e \
  "CREATE DATABASE company; \
   CREATE DATABASE log; \
   GRANT ALL PRIVILEGES ON company.* TO 'testuser'@'%'; \
   GRANT ALL PRIVILEGES ON log.* TO 'testuser'@'%'; \
   GRANT ALL PRIVILEGES ON \`polhem_%\`.* TO 'testuser'@'%'; \
   FLUSH PRIVILEGES;"

# Oracle is not separated by {@DbName}: every table lives in the schema of `testuser`.
{
  echo 'POLHEM_TEST_CONNSTR_POSTGRESQL=Host=localhost;Port=5432;Database={@DbName};Username=testuser;Password=testpass'
  echo 'POLHEM_TEST_CONNSTR_MYSQL=Server=localhost;Port=3306;Database={@DbName};User=testuser;Password=testpass;'
  echo 'POLHEM_TEST_CONNSTR_ORACLE=Data Source=localhost:1521/FREEPDB1;User Id=testuser;Password=testpass;'
} >> "$GITHUB_ENV"
