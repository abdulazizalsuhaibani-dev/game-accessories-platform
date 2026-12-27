# AWS demo stack

An AWS CDK app (Python) that runs the game-accessories platform on AWS for as long
as a demo lasts. It creates one CloudFormation stack, `DemoGameAccessories`, in `eu-west-1`,
and is destroyed afterwards because it costs about $0.20 an hour. Production is
separate: it runs on Render.

## Architecture

```mermaid
flowchart LR
    user([Browser]) --> cf[CloudFront + WAF] --> s3[(S3: site, images)]
    user --> alb[Load balancer, HTTPS]:::demo --> api[ECS Fargate: API x2]:::demo --> rds[(RDS PostgreSQL, Multi-AZ)]:::demo
    rule[EventBridge, every 10 min]:::demo --> sales[Sales Lambda] --> rds
    api --> queue[[SQS queue]]
    sales --> queue
    queue --> email[Email Lambda] --> ses[SES]
    queue -. after 5 failures .-> dlq[[Dead-letter queue]]
    classDef demo fill:#fde68a,stroke:#b45309,color:#451a03
```

The yellow parts are created by this stack. The rest stays between demos.

- **Network:** the load balancer sits in public subnets, the API and the sales
  Lambda in private app subnets, and the database in isolated data subnets, each
  across two Availability Zones. One NAT gateway gives the app subnets their way
  out to AWS services.
- **Mail:** the API and the sales Lambda only write to the queue. The email Lambda
  sends, so a slow or failing mail never holds up a request. See
  [`lambdas/`](../../lambdas/README.md).
- **Secrets:** the database password, JWT key and seed admin login are Parameter
  Store SecureStrings. Only their names are in this repository.

## What the stack creates

| Part | Resources |
|---|---|
| Way out for private subnets | Elastic IP, NAT gateway, route |
| Database | RDS PostgreSQL 17, `db.t4g.micro`, Multi-AZ, encrypted, not public |
| Entry point | Load balancer, target group, HTTPS listener, HTTP-to-HTTPS redirect, `demoapi` DNS record |
| API | Fargate task definition (0.25 vCPU, 512 MB) and service |
| Sale announcements | EventBridge schedule and its permission to invoke the sales Lambda |

Everything else, such as the VPC, security groups, IAM roles, queues and Lambdas,
was made by hand and is imported by ID. The reasons, the costs and the full list are
in [`persistent-vs-demo.md`](../persistent-vs-demo.md).

The code is in [`demo/demo_stack.py`](demo/demo_stack.py), with the imported IDs as
constants at the top. It is written for one AWS account: to use another, create the
persistent resources there, then change those constants, the literal values further
down the file, the account in [`app.py`](app.py) and the settings in the
[pipeline](../../.github/workflows/deploy-aws-demo.yml).

## Setup

You need Python 3, Node.js, AWS credentials for the account, and the CDK CLI:

```bash
npm install -g aws-cdk
```

Run everything from this folder. `cdk` fails with `--app is required` anywhere else.

```powershell
python -m venv .venv
.\.venv\Scripts\Activate.ps1
pip install -r requirements.txt
```

On macOS or Linux, activate with `source .venv/bin/activate`. An account and region
that have never used CDK also need `cdk bootstrap` once.

## Commands

| Command | What it does |
|---|---|
| `cdk synth` | Builds the template without touching AWS resources |
| `cdk diff` | Compares the code with the deployed stack |
| `cdk deploy` | Creates or updates the stack, about 15 minutes from nothing |
| `cdk destroy` | Deletes the stack, **including the database and everything in it** |

`cdk synth` prints a `No routeTableId was provided` warning for each imported subnet.
They are harmless here.

## Running a demo

1. `cdk deploy`.
2. Run the `Deploy AWS demo` pipeline. The stack starts the API with 0 tasks, and the
   pipeline migrates and seeds the database, then scales it to 2.
3. Test on the [store](https://d166e556sy3uol.cloudfront.net). To see the mail flow,
   subscribe with an address verified in SES and confirm it, then put a full-price
   product on sale as the admin. The mail follows within about 10 minutes.
4. `cdk destroy`.

[`persistent-vs-demo.md`](../persistent-vs-demo.md#running-a-demo) has the details,
such as how to start the pipeline when no code has changed.

## Troubleshooting

| Symptom | Cause |
|---|---|
| `demoapi` answers 503 | No API task is running yet. Run the pipeline. |
| `No module named 'aws_cdk'` | The virtual environment isn't active. |
| A mail never arrives | Check Gmail's Promotions and Updates tabs, then the dead-letter queue. In the SES sandbox, unverified addresses are rejected. |
| The first sales Lambda run fails | Expected: the schedule can start before its permission or the tables exist. |

## Known limits

- **No automated tests.** `tests/` still holds the CDK template's sample, which
  checks nothing about this stack.
- **Image upload doesn't work in the demo.** The API uploads to Cloudinary, which has
  no keys here. The S3 images bucket is ready but not used by the code yet.
- **No WAF on the load balancer.** CloudFront's covers the site and images only.
