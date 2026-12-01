#!/usr/bin/env bash
# Cases for check-model-keyless.sh (run by CI's infra job and locally with bash).
set -uo pipefail
script="$(dirname "$0")/check-model-keyless.sh"
failed=0

expect() {
  local want=$1 label=$2 input=$3
  printf '%b' "$input" | bash "$script" > /dev/null 2>&1
  local got=$?
  if { [ "$want" = pass ] && [ "$got" -ne 0 ]; } || { [ "$want" = fail ] && [ "$got" -eq 0 ]; }; then
    echo "FAIL: ${label} (expected ${want}, exit ${got})"; failed=1
  else
    echo "ok: ${label}"
  fi
}

expect pass 'az tsv True'                 'foundry-abc\tTrue\n'
expect pass 'lowercase true'              'foundry-abc\ttrue\n'
expect pass 'no trailing newline'         'foundry-abc\tTrue'
expect fail 'False'                       'foundry-abc\tFalse\n'
expect fail 'empty value'                 'foundry-abc\t\n'
expect fail 'name only'                   'foundry-abc\n'
expect fail 'None'                        'foundry-abc\tNone\n'
expect fail 'no account'                  ''
expect fail 'one of two allows keys'      'foundry-a\tTrue\nfoundry-b\tFalse\n'
expect fail 'true with extra text'        'foundry-abc\tTrue-ish\n'

exit $failed
