#!/usr/bin/env bash
# Fails unless the built store calls the given API and not production.
# Usage: check-site-api.sh <build-dir> <api-base>
set -euo pipefail
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

js_dir="$1/static/js"
api_base="$2"
production_host="game-accessories-api.onrender.com"

# Only .js files: source maps contain the original source, default URL included.
if ! grep -rqF --include='*.js' -- "$api_base" "$js_dir"; then
  fail "Wrong API in the storefront build" \
    "The build doesn't contain $api_base. Is REACT_APP_API_BASE read in frontend/src/api.js?"
fi
if grep -rqF --include='*.js' -- "$production_host" "$js_dir"; then
  fail "Wrong API in the storefront build" \
    "The build still refers to the production API, $production_host."
fi
echo "The storefront build calls $api_base"
