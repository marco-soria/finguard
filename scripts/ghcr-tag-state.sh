#!/usr/bin/env bash
# Prints "exists" or "missing" for one image reference in GHCR (D-482): images.yml reuses an existing full-SHA tag and
# never overwrites it. Only an error that says the tag is not found counts as missing; any other error (denied, network,
# missing buildx) fails, so a registry problem is never taken for "missing". Needs a prior `docker login ghcr.io`.
# Cases in scripts/ghcr-tag-state.test.sh (IMAGETOOLS replaces the inspect command there).
set -uo pipefail

ref=${1:?usage: ghcr-tag-state.sh <registry/repository:tag>}
# shellcheck disable=SC2086 # IMAGETOOLS is a command with arguments.
output=$(${IMAGETOOLS:-docker buildx imagetools inspect} "$ref" 2>&1)
status=$?

if [ "$status" -eq 0 ]; then
  echo exists
elif grep -Eiq "^ERROR: [^ ]+: not found$|manifest unknown" <<< "$output"; then
  echo missing
else
  echo "::error::Could not check ${ref} in the registry (exit ${status}); not assuming it is missing."
  echo "$output" >&2
  exit 1
fi
