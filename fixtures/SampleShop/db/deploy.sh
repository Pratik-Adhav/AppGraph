#!/usr/bin/env bash
# Deploys SampleShopDb to a SQL Server 2022 Docker container and creates the read-only login AppGraph uses.
#
# Required environment variables:
#   MSSQL_SA_PASSWORD     sa password of the container (used only by this script)
#   APPGRAPH_SQL_PASSWORD password to set for the read-only login 'appgraph_reader' (used by AppGraph and its tests)
# Optional:
#   SQLSERVER_CONTAINER   container name; default: the first running container whose image is mcr.microsoft.com/mssql/server
#
# Uses the sqlcmd inside the container, so nothing needs to be installed on the host.
set -euo pipefail

here="$(cd "$(dirname "$0")" && pwd)"
: "${MSSQL_SA_PASSWORD:?Set MSSQL_SA_PASSWORD to the sa password of the container}"
: "${APPGRAPH_SQL_PASSWORD:?Set APPGRAPH_SQL_PASSWORD to the password for the appgraph_reader login}"

find_container() { docker ps --format '{{.Names}} {{.Image}}' | awk '$2 ~ /mssql\/server/ {print $1; exit}'; }
container="${SQLSERVER_CONTAINER:-}"
if [[ -z "$container" ]]; then container="$(find_container)"; fi
if [[ -z "$container" ]]; then
  echo "No running SQL Server container found. Start it (docker start <name>) or set SQLSERVER_CONTAINER." >&2
  exit 1
fi

sqlcmd=""
for candidate in /opt/mssql-tools18/bin/sqlcmd /opt/mssql-tools/bin/sqlcmd; do
  if docker exec "$container" test -x "$candidate"; then sqlcmd="$candidate"; break; fi
done
if [[ -z "$sqlcmd" ]]; then
  echo "sqlcmd not found inside container '$container'." >&2
  exit 1
fi

run() { # file, extra sqlcmd args...
  local file="$1"; shift
  docker cp "$here/$file" "$container:/tmp/$file" >/dev/null
  # -b: abort on error; -C: trust the container's self-signed certificate; -I: QUOTED_IDENTIFIER ON
  docker exec -e SQLCMDPASSWORD="$MSSQL_SA_PASSWORD" "$container" "$sqlcmd" -S localhost -U sa -C -b -I -i "/tmp/$file" "$@"
  docker exec -u 0 "$container" rm -f "/tmp/$file" # docker cp writes the file as root
}

echo "Deploying SampleShopDb to container '$container'..."
run SampleShopDb.sql
run create-reader.sql -v ReaderPassword="$APPGRAPH_SQL_PASSWORD"
echo "Done. AppGraph connects as appgraph_reader to localhost,1433 / SampleShopDb."
