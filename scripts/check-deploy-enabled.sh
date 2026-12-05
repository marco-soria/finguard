#!/usr/bin/env bash
# Fails unless its argument (the repository variable AZURE_DEPLOY_ENABLED) is exactly "true" (D-443). The Phase 5
# environment was torn down: a deploy would recreate it and its costs. Re-enable: docs/runbooks/azure-setup.md.
set -euo pipefail

if [ "${1-}" != "true" ]; then
  echo "::error::The Azure deploy is disabled: the repository variable AZURE_DEPLOY_ENABLED is not exactly 'true'. See 'Re-enabling the Azure deploy' in docs/runbooks/azure-setup.md."
  exit 1
fi
echo "AZURE_DEPLOY_ENABLED is true: the deploy may run."
