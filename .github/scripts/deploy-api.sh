#!/usr/bin/env bash
# Runs the database migration, then moves the ECS service to the new image.
# If the demo stack isn't running, it says so and succeeds without deploying.
set -euo pipefail
here="$(dirname "${BASH_SOURCE[0]}")"
source "$here/lib.sh"

: "${IMAGE_DIGEST:?}" "${ECR_REGISTRY:?}" "${ECR_REPOSITORY:?}"
: "${ECS_CLUSTER:?}" "${ECS_SERVICE:?}" "${API_DESIRED_COUNT:?}"
: "${CONTAINER_NAME:?}" "${MIGRATION_FAMILY:?}"
: "${MIGRATION_SUBNETS:?}" "${MIGRATION_SECURITY_GROUP:?}"

export IMAGE="$ECR_REGISTRY/$ECR_REPOSITORY@$IMAGE_DIGEST"
work="$(mktemp -d)"

# ---- Is the demo stack up? ---------------------------------------------------
# A missing service is a normal answer: exit code 0 and reason MISSING. Access
# denied, a missing cluster or a network error makes the command itself fail.
answer="$(aws ecs describe-services --cluster "$ECS_CLUSTER" --services "$ECS_SERVICE" \
  --query '[services[0].status, failures[0].reason]' --output text)" ||
  fail "Could not check the demo stack" "AWS refused or failed the request. See the error in the log. Nothing was deployed."
read -r status reason <<< "$answer"

case "$status/$reason" in
  ACTIVE/*) ;;
  INACTIVE/* | DRAINING/* | None/MISSING)
    notice "Demo stack isn't running" \
      "Service \`$ECS_SERVICE\` was not found in \`$ECS_CLUSTER\`, or is being deleted. The migration and API rollout were skipped. The image was pushed as \`$IMAGE\`. To deploy it, start the demo stack and run this workflow again. If the stack is up, check that ECS_SERVICE in the workflow matches the service name."
    exit 0
    ;;
  *)
    fail "Could not check the demo stack" \
      "Unexpected answer for service $ECS_SERVICE: status '$status', reason '$reason'. Nothing was deployed."
    ;;
esac

# ---- Prepare -----------------------------------------------------------------
current="$(aws ecs describe-services --cluster "$ECS_CLUSTER" --services "$ECS_SERVICE" \
  --query 'services[0].taskDefinition' --output text)"
echo "Service currently uses $current"
aws ecs describe-task-definition --task-definition "$current" --output json > "$work/current.json"

node "$here/render-task-definition.mjs" migration "$work/current.json" > "$work/migration.json"
node "$here/render-task-definition.mjs" api "$work/current.json" > "$work/api.json"

register() {
  aws ecs register-task-definition --cli-input-json "file://$1" \
    --query 'taskDefinition.taskDefinitionArn' --output text
}

# ---- Migrate -----------------------------------------------------------------
migration="$(register "$work/migration.json")"
echo "Running migration with $migration"

# run-task can exit 0 without starting anything, so look at the task ARN.
answer="$(aws ecs run-task --cluster "$ECS_CLUSTER" --task-definition "$migration" \
  --launch-type FARGATE --count 1 --started-by "github-${GITHUB_RUN_ID:-local}" \
  --network-configuration "awsvpcConfiguration={subnets=[$MIGRATION_SUBNETS],securityGroups=[$MIGRATION_SECURITY_GROUP],assignPublicIp=DISABLED}" \
  --query '[tasks[0].taskArn, failures[0].reason]' --output text)" ||
  fail "Migration did not start" "AWS refused or failed the request. See the error in the log. The API was not changed."
read -r task problem <<< "$answer"
if [[ "$task" != arn:* ]]; then
  fail "Migration did not start" "ECS did not start the task: $problem. The API was not changed."
fi
echo "Started $task"

if ! aws ecs wait tasks-stopped --cluster "$ECS_CLUSTER" --tasks "$task"; then
  fail "Migration did not finish" \
    "Task \`$task\` had not stopped after 10 minutes, or its status could not be read. It may still be running, so check it before deploying again. The API was not changed."
fi

# The wait succeeds however the task ended. Only exit code 0 means it worked; a
# container that never started has no exit code ("None").
describe_task() {
  aws ecs describe-tasks --cluster "$ECS_CLUSTER" --tasks "$task" --query "$1" --output text
}
exit_code="$(describe_task "tasks[0].containers[?name=='$CONTAINER_NAME'].exitCode | [0]")"
stop_reason="$(describe_task "tasks[0].[stopCode, stoppedReason, containers[0].reason] | join(' / ', [?@])")"
echo "Migration stopped. Exit code: $exit_code. Reason: $stop_reason"

if [[ "$exit_code" != 0 ]]; then
  fail "Migration failed" \
    "Exit code: $exit_code. Reason: $stop_reason. The API was not changed. Logs: the API's CloudWatch log group, stream ending in \`$CONTAINER_NAME/${task##*/}\`."
fi

# ---- Roll out the API --------------------------------------------------------
api="$(register "$work/api.json")"
echo "Updating $ECS_SERVICE to $api with $API_DESIRED_COUNT tasks"
aws ecs update-service --cluster "$ECS_CLUSTER" --service "$ECS_SERVICE" \
  --task-definition "$api" --desired-count "$API_DESIRED_COUNT" \
  --query 'service.status' --output text

if ! aws ecs wait services-stable --cluster "$ECS_CLUSTER" --services "$ECS_SERVICE"; then
  echo "Latest service events:"
  aws ecs describe-services --cluster "$ECS_CLUSTER" --services "$ECS_SERVICE" \
    --query 'services[0].events[:10].[message]' --output text || true
  fail "API rollout did not finish" \
    "The service was not stable after 10 minutes, or its status could not be read. The migration had already succeeded. See the service events in the log."
fi

# A deployment circuit breaker rolls back to the old version, and the service is
# then stable again, so check which version won.
running="$(aws ecs describe-services --cluster "$ECS_CLUSTER" --services "$ECS_SERVICE" \
  --query "services[0].deployments[?status=='PRIMARY'].taskDefinition | [0]" --output text)"
if [[ "$running" != "$api" ]]; then
  fail "API rollout was rolled back" "The service is running $running instead of $api."
fi

notice "API deployed" "\`${api##*/}\` is running with $API_DESIRED_COUNT tasks. Image: \`$IMAGE\`."
