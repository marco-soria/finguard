#!/usr/bin/env bash
# Cases for check-deploy-enabled.sh (run by CI's infra job and locally with bash).
set -uo pipefail
script="$(dirname "$0")/check-deploy-enabled.sh"
failed=0

expect() {
  local want=$1 label=$2
  shift 2
  bash "$script" "$@" > /dev/null 2>&1
  local got=$?
  if { [ "$want" = pass ] && [ "$got" -ne 0 ]; } || { [ "$want" = fail ] && [ "$got" -eq 0 ]; }; then
    echo "FAIL: ${label} (expected ${want}, exit ${got})"; failed=1
  else
    echo "ok: ${label}"
  fi
}

expect pass 'exactly true'        'true'
expect fail 'variable missing'
expect fail 'empty value'         ''
expect fail 'false'               'false'
expect fail 'capitalized True'    'True'
expect fail 'uppercase TRUE'      'TRUE'
expect fail 'leading space'       ' true'
expect fail 'trailing newline'    $'true\n'
expect fail 'yes'                 'yes'
expect fail '1'                   '1'

exit $failed
