#!/usr/bin/env bash
set -euo pipefail

GATEWAY="${GATEWAY:-http://localhost:5000}"
KEYCLOAK="${KEYCLOAK:-http://localhost:8080}"
REALM="${REALM:-DevRealmDrivers}"
CLIENT="${CLIENT:-postman}"
CLIENT_SECRET="${CLIENT_SECRET:-postman_secret}"
PASSWORD="${DEMO_PASSWORD:-Passw0rd!}"

declare -A USERS=(
  [admin]=alice
  [manager]=bob
  [user]=carol
  [guest]=dave
)

declare -A RESULTS=()

token_for() {
  curl -fsS -X POST "$KEYCLOAK/realms/$REALM/protocol/openid-connect/token" \
    -H 'Content-Type: application/x-www-form-urlencoded' \
    -d "grant_type=password&client_id=$CLIENT&client_secret=$CLIENT_SECRET&username=$1&password=$PASSWORD&scope=openid" \
    | jq -r .access_token
}

rpt_for() {
  curl -s -X POST "$KEYCLOAK/realms/$REALM/protocol/openid-connect/token" \
    -H "Authorization: Bearer $1" \
    -H 'Content-Type: application/x-www-form-urlencoded' \
    -d "grant_type=urn:ietf:params:oauth:grant-type:uma-ticket&audience=$2" \
    | jq -r '.access_token // empty'
}

request() {
  local method=$1
  local path=$2
  local token=$3
  local body=${4:-}
  local args=(-s -o /tmp/lab09-response.json -w '%{http_code}' -X "$method" "$GATEWAY$path" -H "Authorization: Bearer $token")

  if [ -n "$body" ]; then
    args+=(-H 'Content-Type: application/json' -d "$body")
  fi

  local code
  code=$(curl "${args[@]}")

  if [ "$code" -ge 400 ]; then
    rm -f /tmp/lab09-response.json
  fi

  printf '%s' "$code"
}

token_or_rpt() {
  local user=$1
  local audience=$2
  local access
  access=$(token_for "$user")
  local rpt
  rpt=$(rpt_for "$access" "$audience")
  if [ -n "$rpt" ]; then
    printf '%s' "$rpt"
  else
    printf '%s' "$access"
  fi
}

record() {
  RESULTS["$1|$2"]=$3
}

for role in admin manager user guest; do
  user=${USERS[$role]}
  enroll_token=$(token_or_rpt "$user" enrollments-api)
  catalog_token=$(token_or_rpt "$user" catalog-api)
  payments_token=$(token_or_rpt "$user" payments-api)

  record "$role" "GET /api/enrollments" "$(request GET '/api/enrollments?studentId=1' "$enroll_token")"
  record "$role" "POST /api/enrollments" "$(request POST '/api/enrollments' "$enroll_token" '{"studentId":1,"items":[{"courseId":101,"units":1}]}')"

  admin_probe_token=$(token_or_rpt alice enrollments-api)
  approve_id=$(curl -fsS -X POST "$GATEWAY/api/enrollments" \
    -H "Authorization: Bearer $admin_probe_token" \
    -H 'Content-Type: application/json' \
    -d '{"studentId":1,"items":[{"courseId":101,"units":1}]}' \
    | jq -r .id)
  record "$role" "POST /api/enrollments/{id}/confirm" "$(request POST "/api/enrollments/$approve_id/confirm" "$enroll_token")"

  cancel_id=$(curl -fsS -X POST "$GATEWAY/api/enrollments" \
    -H "Authorization: Bearer $admin_probe_token" \
    -H 'Content-Type: application/json' \
    -d '{"studentId":1,"items":[{"courseId":101,"units":1}]}' \
    | jq -r .id)
  record "$role" "POST /api/enrollments/{id}/cancel" "$(request POST "/api/enrollments/$cancel_id/cancel" "$enroll_token")"
  record "$role" "PUT /api/enrollments/{id}" "$(request PUT '/api/enrollments/1' "$enroll_token" '{"note":"matrix","preferredSchedule":"Пн"}')"

  delete_id=$(curl -fsS -X POST "$GATEWAY/api/enrollments" \
    -H "Authorization: Bearer $admin_probe_token" \
    -H 'Content-Type: application/json' \
    -d '{"studentId":1,"items":[{"courseId":101,"units":1}]}' \
    | jq -r .id)
  record "$role" "DELETE /api/enrollments/{id}" "$(request DELETE "/api/enrollments/$delete_id" "$enroll_token")"

  record "$role" "GET /api/courses" "$(request GET '/api/courses' "$catalog_token")"
  record "$role" "POST /api/courses" "$(request POST '/api/courses' "$catalog_token" "{\"title\":\"Lab 09 probe $role\",\"slug\":\"lab09-probe-$role-$RANDOM\",\"price\":100,\"instructorId\":1,\"categoryIds\":[1]}")"
  record "$role" "PUT /api/courses/{id}/price" "$(request PUT '/api/courses/101/price' "$catalog_token" '{"price":1500}')"
  record "$role" "DELETE /api/courses/{id}" "$(request DELETE '/api/courses/999999' "$catalog_token")"
  record "$role" "POST /api/courses/{id}/publish" "$(request POST '/api/courses/101/publish' "$catalog_token" '')"
  record "$role" "GET /api/payments" "$(request GET '/api/payments' "$payments_token")"
  record "$role" "POST /api/payments/process" "$(request POST '/api/payments/process' "$payments_token" '{"enrollmentId":1,"amount":100,"currency":"UAH"}')"
  record "$role" "POST /api/payments/refund" "$(request POST '/api/payments/refund' "$payments_token" '{"paymentId":"missing"}')"
done

printf '| Endpoint | admin | manager | user | guest |\n'
printf '| --- | --- | --- | --- | --- |\n'

for endpoint in \
  "GET /api/enrollments" \
  "POST /api/enrollments" \
  "POST /api/enrollments/{id}/confirm" \
  "POST /api/enrollments/{id}/cancel" \
  "PUT /api/enrollments/{id}" \
  "DELETE /api/enrollments/{id}" \
  "GET /api/courses" \
  "POST /api/courses" \
  "PUT /api/courses/{id}/price" \
  "DELETE /api/courses/{id}" \
  "POST /api/courses/{id}/publish" \
  "GET /api/payments" \
  "POST /api/payments/process" \
  "POST /api/payments/refund"; do
  printf '| %s | %s | %s | %s | %s |\n' \
    "$endpoint" \
    "${RESULTS["admin|$endpoint"]}" \
    "${RESULTS["manager|$endpoint"]}" \
    "${RESULTS["user|$endpoint"]}" \
    "${RESULTS["guest|$endpoint"]}"
done
