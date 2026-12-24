#!/usr/bin/env bash
# Creates the Deed PostgreSQL role and database, enables citext and applies the EF migrations.
# Idempotent: running it again only creates what is missing. Needs psql and, for the migrations,
# dotnet-ef (dotnet tool install --global dotnet-ef).
#
# With --for-tests only the role is prepared (login + CREATEDB), because the integration tests drop,
# create and migrate their own database (deed_integration_tests) on every run.
#
# Examples:
#   bash scripts/setup-database.sh --port 5432 --admin-password 'postgres-superuser-password'
#   bash scripts/setup-database.sh --admin-user deed --admin-password "$POSTGRES_PASSWORD" --for-tests
set -euo pipefail

host=localhost
port=8003
database=deed
user=deed
password=deed
admin_user=postgres
admin_password=
for_tests=0
skip_migrations=0

usage() {
  cat <<USAGE
Usage: bash scripts/setup-database.sh [options]
  --host <host>              default: localhost
  --port <port>              default: 8003
  --database <name>          default: deed
  --user <role>              default: deed
  --password <password>      default: deed (avoid ';' and '=' because it goes into a connection string)
  --admin-user <role>        default: postgres (needs CREATEROLE and CREATEDB)
  --admin-password <secret>  default: none (PGPASSWORD or ~/.pgpass also work)
  --for-tests                only create the role with CREATEDB for the integration tests
  --skip-migrations          do not run dotnet ef database update
USAGE
}

while [[ $# -gt 0 ]]; do
  case "$1" in
    --host) host=$2; shift 2 ;;
    --port) port=$2; shift 2 ;;
    --database) database=$2; shift 2 ;;
    --user) user=$2; shift 2 ;;
    --password) password=$2; shift 2 ;;
    --admin-user) admin_user=$2; shift 2 ;;
    --admin-password) admin_password=$2; shift 2 ;;
    --for-tests) for_tests=1; shift ;;
    --skip-migrations) skip_migrations=1; shift ;;
    -h|--help) usage; exit 0 ;;
    *) echo "Unknown option: $1" >&2; usage >&2; exit 64 ;;
  esac
done

command -v psql >/dev/null 2>&1 || { echo "psql was not found. Install the PostgreSQL client (for example: sudo apt install postgresql-client)." >&2; exit 1; }

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"

if [[ -n "$admin_password" ]]; then
  export PGPASSWORD="$admin_password"
fi

literal() { local v=${1//\'/\'\'}; printf "'%s'" "$v"; }
identifier() { local v=${1//\"/\"\"}; printf '"%s"' "$v"; }

admin_psql() {
  psql -h "$host" -p "$port" -U "$admin_user" -d "$1" -v ON_ERROR_STOP=1 -tA -c "$2"
}

echo "Using psql on $host:$port as $admin_user"

createdb_option=
if [[ $for_tests -eq 1 ]]; then
  createdb_option=" CREATEDB"
fi

role_exists=$(admin_psql postgres "SELECT 1 FROM pg_roles WHERE rolname = $(literal "$user")")

if [[ "$role_exists" != "1" ]]; then
  admin_psql postgres "CREATE ROLE $(identifier "$user") LOGIN$createdb_option PASSWORD $(literal "$password")" >/dev/null
  echo "Created role $user"
elif [[ $for_tests -eq 1 ]]; then
  admin_psql postgres "ALTER ROLE $(identifier "$user") CREATEDB" >/dev/null
  echo "Role $user can create databases"
else
  echo "Role $user already exists"
fi

connection="Host=$host;Port=$port;Database=$database;Username=$user;Password=$password"

if [[ $for_tests -eq 1 ]]; then
  echo "Integration tests create their own database; nothing else to prepare."
  echo "DatabaseConnection in tests/Deed.Tests.Integration/appsettings.Testing.json:"
  echo "  $connection"
  exit 0
fi

database_exists=$(admin_psql postgres "SELECT 1 FROM pg_database WHERE datname = $(literal "$database")")

if [[ "$database_exists" != "1" ]]; then
  admin_psql postgres "CREATE DATABASE $(identifier "$database") OWNER $(identifier "$user")" >/dev/null
  echo "Created database $database"
else
  echo "Database $database already exists"
fi

admin_psql "$database" "CREATE EXTENSION IF NOT EXISTS citext" >/dev/null
echo "citext is enabled"

if [[ $skip_migrations -eq 0 ]]; then
  dotnet ef --version >/dev/null 2>&1 || { echo "dotnet-ef is missing. Install it with: dotnet tool install --global dotnet-ef" >&2; exit 1; }

  (
    cd "$root"
    DEED_DESIGN_CONNECTION="$connection" dotnet ef database update \
      --project src/Deed/Deed.Infrastructure.Postgres \
      --startup-project src/Deed/Deed.Infrastructure.Postgres
  )
  echo "Migrations applied"
fi

echo "Connection string:"
echo "  $connection"
