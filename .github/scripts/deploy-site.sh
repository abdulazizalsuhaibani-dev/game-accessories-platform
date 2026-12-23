#!/usr/bin/env bash
# Publishes the built storefront to S3 and refreshes CloudFront.
# Usage: deploy-site.sh <build-dir>
set -euo pipefail
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

: "${SITE_BUCKET:?}" "${SITE_DISTRIBUTION_ID:?}" "${SITE_URL:?}"
build="$1"
bucket="s3://$SITE_BUCKET"

# An incomplete build must never reach the --delete step below.
if [[ ! -s "$build/index.html" || ! -d "$build/static/js" ]]; then
  fail "Storefront build is incomplete" "$build has no index.html or static/js. Nothing was uploaded."
fi

# _redirects is for other hosts. CloudFront has its own rewrite function.
rm -f "$build/_redirects"

# 1. Hashed files. The name changes with the content, so cache them for a year.
aws s3 cp "$build/static" "$bucket/static" --recursive --no-progress \
  --cache-control "public,max-age=31536000,immutable"

# 2. Everything else in public/ keeps its name (icons, robots.txt, images).
aws s3 cp "$build" "$bucket" --recursive --no-progress \
  --exclude "static/*" --exclude index.html \
  --cache-control "public,max-age=3600"

# 3. index.html last: it switches visitors to the files uploaded above.
aws s3 cp "$build/index.html" "$bucket/index.html" --no-progress \
  --cache-control "no-cache"

# 4. Invalidate only fixed names. Hashed files never need it.
paths=(/)
for entry in "$build"/*; do
  name="${entry##*/}"
  if [[ -f "$entry" ]]; then
    paths+=("/$name")
  elif [[ "$name" != static ]]; then
    paths+=("/$name/*")
  fi
done
invalidation="$(aws cloudfront create-invalidation --distribution-id "$SITE_DISTRIBUTION_ID" \
  --paths "${paths[@]}" --query 'Invalidation.Id' --output text)"
echo "Waiting for invalidation $invalidation: ${paths[*]}"
aws cloudfront wait invalidation-completed --distribution-id "$SITE_DISTRIBUTION_ID" --id "$invalidation"

# 5. Delete old files, now that no cached index.html points to them. Everything
#    was just uploaded, so --size-only leaves sync with nothing but deletes (by
#    date it would upload again and lose the cache headers).
aws s3 sync "$build" "$bucket" --delete --size-only --no-progress

notice "Storefront published" "$SITE_URL"
