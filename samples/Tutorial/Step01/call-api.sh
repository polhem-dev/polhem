#!/usr/bin/env bash
# Calls the JSON-RPC endpoint of the running site: signs in, enters the company and lists the categories.
# Needs curl and jq. The password is read from POLHEM_ADMIN_PASSWORD, the variable `db seed-admin` reads.
set -euo pipefail

API=http://localhost:5180/api

# Sends one JSON-RPC request: $1 is the method, $2 the arguments, $3 the access token (empty for an anonymous call).
call() {
  curl -s "$API" \
    -H 'Content-Type: application/json' \
    -H 'X-Api-Key: tutorial' \
    ${3:+-H "Authorization: Bearer $3"} \
    -d "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"$1\",\"params\":{\"format\":0,\"value\":$2}}"
}

TOKEN=$(call System.Login \
  "{\"userId\":\"admin\",\"password\":\"$POLHEM_ADMIN_PASSWORD\",\"clientPublicKey\":\"\"}" \
  | jq -r '.result.value.accessToken')

call System.EnterCompany '{"companyId":"northwind"}' "$TOKEN" > /dev/null

call Category.GetList '{}' "$TOKEN" | jq ".result.value.table.rows[].current"
