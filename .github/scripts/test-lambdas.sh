#!/usr/bin/env bash
# Runs the Lambda tests against a throwaway PostgreSQL that has the API's schema.
# Needs Docker and the .NET 8 (API) and .NET 10 (Lambdas) SDKs.
set -euo pipefail
# From here, lambdas/global.json picks the .NET 10 SDK for every command below.
cd "$(dirname "${BASH_SOURCE[0]}")/../../lambdas"

# Holds only seed data and listens on this machine only, so it has no password.
# The certificate is the self-signed one that comes with the image.
database="$(docker run --detach --rm --publish 127.0.0.1::5432 \
  --env POSTGRES_HOST_AUTH_METHOD=trust --env POSTGRES_DB=lambda_test postgres:17 \
  -c ssl=on \
  -c ssl_cert_file=/etc/ssl/certs/ssl-cert-snakeoil.pem \
  -c ssl_key_file=/etc/ssl/private/ssl-cert-snakeoil.key)"
trap 'docker stop "$database" > /dev/null' EXIT

# Over TCP: while the image sets itself up, it only listens on a socket.
timeout 60 bash -c "until docker exec $database pg_isready -q -h localhost; do sleep 1; done"

address="$(docker port "$database" 5432)"
export LAMBDA_TEST_DB="Host=${address%:*};Port=${address##*:};Database=lambda_test;Username=postgres;SSL Mode=Require"

ConnectionStrings__Local="$LAMBDA_TEST_DB" \
  dotnet run --project ../backend --no-launch-profile -- --migrate --seed

# A skipped test counts as a failure, so the database tests can't drop out unnoticed.
dotnet run --project Tests -- -failSkips
