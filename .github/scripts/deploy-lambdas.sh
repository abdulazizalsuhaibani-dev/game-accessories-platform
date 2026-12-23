#!/usr/bin/env bash
# Uploads the built zips to the two Lambda functions. Changes only their code:
# handler, runtime, environment, triggers and role are managed by hand.
# Running it again is safe, also after one function was updated and the other not.
# Usage: deploy-lambdas.sh <zip-dir>
#
# Lambda's answers include the functions' environment variables. Always use
# --query, so they never reach the log.
set -euo pipefail
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

: "${ANNOUNCER_FUNCTION:?}" "${SALES_FUNCTION:?}"
zips="$1"
updated="None" # for the error messages

# get_config <function> <query>
get_config() {
  aws lambda get-function-configuration --function-name "$1" --query "$2" --output text
}

# Stops before anything is changed if the function can't run this build.
check() {
  local function="$1" zip="$zips/$2.zip" answer runtime architecture
  [[ -s "$zip" ]] || fail "Lambda build is incomplete" "$zip is missing. No function was changed."

  answer="$(get_config "$function" '[Runtime, Architectures[0]]')" ||
    fail "Could not read a Lambda function" \
      "AWS refused or failed the request for \`$function\`. See the error in the log. ResourceNotFoundException: create the function, or correct its name in the workflow. AccessDeniedException: add lambda:GetFunctionConfiguration on it to the deploy role. No function was changed."
  read -r runtime architecture <<< "$answer"

  if [[ "$runtime/$architecture" != dotnet10/arm64 ]]; then
    fail "Lambda function can't run this build" \
      "\`$function\` is set to $runtime on $architecture. In the Lambda console, under Code > Runtime settings, set the runtime to .NET 10 (dotnet10) and the architecture to arm64, then run this job again. No function was changed."
  fi
}

deploy() {
  local function="$1" project="$2"
  local handler="$project::$project.Function::HandleAsync"
  local expected actual current_handler
  expected="$(openssl dgst -sha256 -binary "$zips/$project.zip" | base64)"

  # An update that is still running, such as a settings change, blocks a new one.
  if [[ "$(get_config "$function" LastUpdateStatus)" == InProgress ]]; then
    echo "Waiting for an earlier update of $function"
    aws lambda wait function-updated --function-name "$function" ||
      fail "Lambda function is busy" \
        "An earlier update of \`$function\` failed or did not finish within 5 minutes. Its code was not changed. Already updated: $updated. Run this job again."
  fi

  echo "Uploading $project.zip ($expected) to $function"
  aws lambda update-function-code --function-name "$function" \
    --zip-file "fileb://$zips/$project.zip" --query LastUpdateStatus --output text ||
    fail "Lambda upload failed" \
      "AWS refused or failed the upload to \`$function\`. See the error in the log. AccessDeniedException: add lambda:UpdateFunctionCode on it to the deploy role. Already updated: $updated. Run this job again once it is fixed."

  if ! aws lambda wait function-updated --function-name "$function"; then
    echo "Status: $(get_config "$function" '[LastUpdateStatus, LastUpdateStatusReason]' || true)"
    fail "Lambda update did not finish" \
      "The update of \`$function\` failed or was not finished after 5 minutes. See the status in the log. Already updated: $updated. Run this job again once it is fixed."
  fi

  actual="$(get_config "$function" CodeSha256)"
  if [[ "$actual" != "$expected" ]]; then
    fail "Lambda function has other code" \
      "\`$function\` has code $actual instead of $expected. Something else changed it during this deploy. Already updated: $updated. Run this job again."
  fi
  notice "Lambda deployed" "\`$function\` runs this build. CodeSha256: \`$actual\`."
  if [[ "$updated" == None ]]; then updated="$function"; else updated+=", $function"; fi

  # Not a failure: a new function still has its sample handler, which can only be
  # replaced sensibly once this code is there.
  current_handler="$(get_config "$function" Handler)"
  if [[ "$current_handler" != "$handler" ]]; then
    warn "Lambda handler must be changed" \
      "\`$function\` has this build, but every call fails until its handler is right. In the Lambda console, under Code > Runtime settings, change the handler from \`$current_handler\` to \`$handler\`. Do this before turning on its trigger."
  fi
}

check "$ANNOUNCER_FUNCTION" AnnouncerPusher
check "$SALES_FUNCTION" SalesCalculation

# The one that reads the queue goes first, so the sales function never queues
# messages that the old code can't read. A failure stops before the second one.
deploy "$ANNOUNCER_FUNCTION" AnnouncerPusher
deploy "$SALES_FUNCTION" SalesCalculation
