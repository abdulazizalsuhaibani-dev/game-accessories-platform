# Lambdas

Two functions that replace the API's in-process background services on AWS. The
Render deployment doesn't use them.

```
EventBridge (every 10 min) ──> SalesCalculation ──┐
                                                  ├──> SQS ──> AnnouncerPusher ──> SES
API (confirmation and restock mail) ──────────────┘
```

| Directory | Function | Handler |
| --------- | -------- | ------- |
| `SalesCalculation/` | `demo-game-accessories-sales-calculation` | `SalesCalculation::SalesCalculation.Function::HandleAsync` |
| `AnnouncerPusher/` | `demo-game-accessories-announcer-pusher` | `AnnouncerPusher::AnnouncerPusher.Function::HandleAsync` |

Both are .NET 10 on the managed `dotnet10` runtime, arm64. They compile some of the
API's own files (see the `Compile` items in each `.csproj`): the message format, the
mail templates and the sale rule. So **a change under `backend/src/` can need a new
build of the Lambdas**, and building them needs the whole repository, not just this
directory.

## Building the zips

With the .NET 10 SDK, from this directory:

```bash
for name in SalesCalculation AnnouncerPusher; do
  dotnet publish $name -c Release -r linux-arm64 --self-contained false -o publish/$name
  (cd publish/$name && zip -qr ../$name.zip .)
done
```

The files must sit at the root of the zip. `publish/`, `bin/` and `obj/` are ignored.

## Deploying

The `Deploy AWS demo` workflow builds, tests and uploads both zips, also while the demo
stack is down. It changes only the functions' code. Runtime (`dotnet10`), architecture
(`arm64`), handler, variables, triggers and roles are set by hand: a wrong runtime or
architecture stops the deploy, a wrong handler only gives a warning in the run.

If one function was updated and the other not, fix the cause and choose **Re-run failed
jobs**. That uploads the same zips again.

## Settings

No setting holds a secret. `AWS_REGION` is set by Lambda itself.

**SalesCalculation**

| Variable | Example |
| -------- | ------- |
| `DB_CONNECTION_STRING` | `Host=...;Port=5432;Database=gameaccessories;Username=postgres`. A password in it is refused. |
| `DB_PASSWORD_PARAMETER` | `/demo/game-accessories/db-password`, a SecureString. Read once per cold start. |
| `EMAIL_QUEUE_URL` | `https://sqs.<region>.amazonaws.com/<account>/<queue>` |
| `STOREFRONT_BASE_URL` | The same value as the API's `Storefront__BaseUrl` |

The database connection always uses at least `SSL Mode=Require`: encrypted, but without
checking the server's certificate. Checking it needs the RDS CA bundle, which isn't in
the package. To turn it on, add the bundle to the zip and
`SSL Mode=VerifyFull;Root Certificate=/var/task/<file>` to the connection string.

**AnnouncerPusher**

| Variable | Example |
| -------- | ------- |
| `SES_FROM_ADDRESS` | An address on an identity verified in SES |

**API**

| Variable | Example |
| -------- | ------- |
| `Sqs__EmailQueueUrl` | The same queue URL. Setting it also turns off both in-process background services. |

## Permissions

| Role | Actions |
| ---- | ------- |
| SalesCalculation | `sqs:SendMessage` on the queue; `ssm:GetParameter` on the password parameter; the `AWSLambdaVPCAccessExecutionRole` policy (network interfaces and logs) |
| AnnouncerPusher | `ses:SendEmail` on the SES identity; `sqs:ReceiveMessage`, `sqs:DeleteMessage` and `sqs:GetQueueAttributes` on the queue; the `AWSLambdaBasicExecutionRole` policy (logs) |
| API **task role** (not the execution role) | `sqs:SendMessage` on the queue |

`sqs:SendMessage` covers batches. While SES is in its sandbox, `ses:SendEmail`
may be checked against the recipient's identity as well as the sender's. A parameter or queue encrypted with a customer
managed key also needs `kms:Decrypt`, and `kms:GenerateDataKey` for whoever sends to
the queue. The AWS managed `aws/ssm` key needs nothing extra.

SalesCalculation also needs a security group that can reach the database on 5432 and
the internet on 443.

## Queue

- A **standard** queue.
- **Visibility timeout: 90 seconds**, six times the function's 15. If it is shorter
  than the function timeout, messages are delivered again while they are being sent.
- **A dead-letter queue**, with `maxReceiveCount` around 5. Malformed messages and ones
  SES rejects end up there; without it they are retried until they expire.
- On the event source mapping, **`ReportBatchItemFailures` must be on**. Without it the
  function's answer is ignored, and failed messages are deleted as if they were sent.
- A batch size of 5 and a maximum concurrency of 2 suit a new SES account, which may
  send one message a second.

## When something fails

SalesCalculation sends first and stamps `SaleAnnouncedAt` afterwards, one sale at a
time, holding a database lock so that overlapping runs can't announce the same sale.

- **SQS takes nothing**: the sale is not stamped, the run fails, and a later run
  announces it.
- **SQS takes some of the messages**: the sale is stamped. The rest are retried once,
  then logged and lost. Repeating the sale would mail everyone else again.
- **The function dies between sending and stamping**, or a call times out after SQS had
  taken it: those subscribers can get the mail twice.

SQS and Lambda can also deliver a message twice, so a rare duplicate is always possible.

Neither function logs addresses, links, tokens or message bodies.

## Tests

```bash
dotnet run --project Tests
```

SQS, SES and Parameter Store are never called. The sales tests need a PostgreSQL
that holds the API's schema and seed, and are skipped without one. They delete rows, so
the database's name must start with `lambda_test`:

```bash
# in a throwaway PostgreSQL 17, after the API's --migrate --seed
export LAMBDA_TEST_DB="Host=localhost;Database=lambda_test;Username=postgres;Password=..."
```

The PostgreSQL must accept TLS. `.github/scripts/test-lambdas.sh` does all of this with
Docker, and counts a skipped test as a failure. The workflow runs it. In Git Bash, set
`MSYS_NO_PATHCONV=1` first.
