#!/usr/bin/env bash
# Cases for ghcr-tag-state.sh with sample `docker buildx imagetools inspect` answers (run by CI's infra job and locally
# with bash). The stub prints STUB_OUTPUT and exits with STUB_STATUS.
set -uo pipefail
script="$(dirname "$0")/ghcr-tag-state.sh"
stub=$(mktemp)
trap 'rm -f "$stub"' EXIT
printf '%s\n' 'printf "%s\n" "$STUB_OUTPUT"; exit "$STUB_STATUS"' > "$stub"
failed=0

expect() {
  local want=$1 label=$2 status=$3 output=$4
  local got
  got=$(STUB_STATUS=$status STUB_OUTPUT=$output IMAGETOOLS="bash $stub" bash "$script" ghcr.io/owner/finguard-api:abc 2> /dev/null)
  local code=$?
  [ "$code" -ne 0 ] && got=error
  if [ "$got" != "$want" ]; then
    echo "FAIL: ${label} (expected ${want}, got ${got})"; failed=1
  else
    echo "ok: ${label}"
  fi
}

expect exists  'tag found'                0 'Name:      ghcr.io/owner/finguard-api:abc'
expect missing 'buildx: not found'        1 'ERROR: ghcr.io/owner/finguard-api:abc: not found'
expect missing 'registry: manifest unknown' 1 'ERROR: failed to resolve: MANIFEST_UNKNOWN: manifest unknown'
expect error   'denied'                   1 'ERROR: unexpected status from HEAD request to https://ghcr.io/v2/owner/finguard-api/manifests/abc: 403 Forbidden'
expect error   'unauthorized'             1 'ERROR: failed to authorize: failed to fetch oauth token: 401 Unauthorized'
expect error   'network'                  1 'ERROR: dial tcp: lookup ghcr.io on 127.0.0.53:53: no such host'
expect error   'buildx missing'           127 'bash: docker-buildx: command not found'
expect error   'unknown command'          1 "docker: 'buildx' is not a docker command."
expect error   'empty error'              1 ''

exit $failed
