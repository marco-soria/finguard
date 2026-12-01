#!/usr/bin/env bash
# Reads "<account name>\t<disableLocalAuth>" lines (az ... --output tsv) on stdin and fails unless there is at least
# one account and every one is keyless (ADR-0020, D-414). az prints booleans as "True"/"False", so the value is
# compared case-insensitively; anything but true (False, empty, None) fails. Prints names only.
set -euo pipefail

count=0
while IFS=$'\t' read -r name keyless || [ -n "${name:-}" ]; do
  [ -z "$name" ] && continue
  count=$((count + 1))
  echo "Narrator model account: ${name}; disableLocalAuth=${keyless:-<empty>}"
  if [ "${keyless,,}" != "true" ]; then
    echo "::error::${name} allows key authentication (disableLocalAuth is not true)."
    exit 1
  fi
done

if [ "$count" -eq 0 ]; then
  echo "::error::The narrator model account was not found."
  exit 1
fi
