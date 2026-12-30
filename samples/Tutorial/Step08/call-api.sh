#!/usr/bin/env bash
# Calls the JSON-RPC endpoint of the running site as the user named in $1 (default: viewer): lists the categories,
# then asks to delete one that does not exist. A role without Delete is refused before the row is looked for.
# Needs curl and jq. The password is read from POLHEM_USER_PASSWORD.
set -euo pipefail

API=http://localhost:5180/api
USER_ID=${1:-viewer}

# Sends one JSON-RPC request: $1 is the method, $2 the arguments, $3 the access token (empty for an anonymous call).
call() {
  local method=$1 arguments=$2 token=${3:-}
  curl -s "$API" \
    -H 'Content-Type: application/json' \
    -H 'X-Api-Key: tutorial' \
    ${token:+-H "Authorization: Bearer $token"} \
    -d "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"$method\",\"params\":{\"format\":0,\"value\":$arguments}}"
}

TOKEN=$(call System.Login \
  "{\"companyId\":\"northwind\",\"userId\":\"$USER_ID\",\"password\":\"$POLHEM_USER_PASSWORD\",\"clientPublicKey\":\"\"}" \
  | jq -r '.result.value.accessToken')

# #region calls
echo "Categories:"
call Category.GetList '{}' "$TOKEN" | jq -c ".error // .result.value.table.rows[].current"

echo "Delete:"
call Category.Delete '{"rowId":"00000000-0000-0000-0000-000000000001"}' "$TOKEN" | jq -c ".error // .result.value"
# #endregion
