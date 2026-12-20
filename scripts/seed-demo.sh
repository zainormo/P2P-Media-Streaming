#!/usr/bin/env bash
set -euo pipefail

TRACKER_URL="${TRACKER_URL:-http://localhost:5000}"
DEMO_EMAIL="${DEMO_EMAIL:-demo-admin@local.test}"
: "${DEMO_PASSWORD:?Set DEMO_PASSWORD to a local demo password before running this script}"
export DEMO_EMAIL DEMO_PASSWORD
CATALOG="$(cd "$(dirname "$0")/.." && pwd)/src/Tracker/Seed/catalog.json"

register_payload="$(python -c 'import json,os; print(json.dumps({"username":"Demo User","email":os.environ["DEMO_EMAIL"],"password":os.environ["DEMO_PASSWORD"]}))')"
register_status="$(curl -sS -o /dev/null -w '%{http_code}' -H 'Content-Type: application/json' -d "$register_payload" "$TRACKER_URL/api/auth/register")"
if [[ "$register_status" != "200" && "$register_status" != "409" ]]; then
  echo "Demo registration failed with HTTP $register_status" >&2
  exit 1
fi

login_payload="$(python -c 'import json,os; print(json.dumps({"email":os.environ["DEMO_EMAIL"],"password":os.environ["DEMO_PASSWORD"]}))')"
token="$(curl -fsS -H 'Content-Type: application/json' -d "$login_payload" "$TRACKER_URL/api/auth/login" | python -c 'import json,sys; print(json.load(sys.stdin)["token"])')"

python - "$CATALOG" <<'PY' | while IFS= read -r item; do
import json, sys
with open(sys.argv[1], encoding="utf-8") as source:
    for row in json.load(source):
        if row.get("videoId"):
            print(json.dumps(row, separators=(",", ":")))
PY
  id="$(python -c 'import json,sys; print(json.load(sys.stdin)["id"])' <<< "$item")"
  status="$(curl -sS -o /dev/null -w '%{http_code}' -X PUT \
    -H "Authorization: Bearer $token" -H 'Content-Type: application/json' \
    --data "$item" "$TRACKER_URL/api/media/$id")"
  if [[ "$status" != "200" ]]; then
    echo "Could not seed catalog item $id (HTTP $status). Confirm tracker Catalog__AdminEmail matches DEMO_EMAIL." >&2
    exit 1
  fi
done

echo "Demo user ready: $DEMO_EMAIL; free-video catalog items registered."
echo "Sign in at http://localhost:5173."
