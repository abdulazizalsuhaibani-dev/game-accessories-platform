# What stays between demos, and what gets torn down

The AWS demo runs in `eu-west-1` and is split in two:

- **Persistent resources**: created by hand in the console. They cost nothing,
  or close to nothing, while idle. Create them once and leave them.
- **Demo stack**: the CDK app in [`demo/`](demo), deployed as `DemoGameAccessories`. It
  holds what is billed by the hour, and what only works while the app is
  running. Create it for a demo and destroy it afterwards.

The persistent resources aren't in a stack, so there are no exports to import.
Their IDs, names and ARNs are constants at the top of
[`demo/demo/demo_stack.py`](demo/demo/demo_stack.py). If you recreate one of them
by hand, update its value there. The pipeline
([`deploy-aws-demo.yml`](../.github/workflows/deploy-aws-demo.yml)) holds some of
them too, such as the migration task's subnets and security group.

Destroying the demo stack never deletes the hand-made resources. That also means
nothing protects them or records how they were set up, so they are
[tagged](#tags).

Prices are approximate, not checked against a live bill.

## Keep: created by hand

| Resource | Idle cost | Notes |
|---|---|---|
| VPC, 6 subnets, route tables + associations | Free | The demo stack adds the NAT route to the private app route table and removes it on destroy. |
| Internet gateway + VPC attachment | Free | It has no public IPv4 address of its own. |
| Security groups (ALB, API, sales Lambda, migration, RDS) | Free | Rules that reference other SGs stay valid because all the SGs live here. |
| S3 gateway endpoint | Free | Gateway endpoints have no hourly charge, unlike interface endpoints. |
| RDS DB subnet group | Free | Only the instance costs money. |
| ECR repository | ~$0.10/GB-month | A lifecycle policy keeps the last 15 images. |
| GitHub OIDC provider + IAM roles | Free | Deploy role, ECS execution role, API task role, one role per Lambda. The deploy role must be allowed to pass both ECS roles. |
| ECS cluster | Free | Fargate clusters cost nothing without running tasks. |
| Lambda functions (sales, email) | Free when not invoked | The pipeline updates their code whether or not the demo stack exists. |
| SQS queue + dead-letter queue | Free within 1M requests a month | Keeping them means the queue's address and ARN never change, so the Lambda settings and role policies stay valid. |
| Email Lambda's SQS trigger | Free within the same 1M requests | It polls the empty queue nonstop, by estimate about 650,000 requests a month. Disable it between demos if other queues in the account need the allowance. |
| S3 buckets (site, images) | Pennies | Their contents survive between demos. |
| CloudFront distribution (one, shared by site and images) | Free | On a Free flat-rate plan with WAF included. All 3 Free plans in the account are in use, so the images bucket is a second origin behind `/images/*` instead of its own distribution. |
| ACM certificate for `demoapi` | Free | In `eu-west-1`, for the ALB. The site uses CloudFront's default certificate. |
| Route 53 hosted zone | $0.50/month | Keep it: recreating it changes the name servers, so the domain would need updating. The demo stack adds and removes only the `demoapi` record. |
| SES verified identities | Free | The account is in the SES sandbox, so mail reaches verified addresses only. |
| Parameter Store SecureStrings | Free | Standard tier with the `aws/ssm` key. |
| CloudWatch log groups | ~$0.03/GB-month | The API's group and both Lambda groups keep 7 days. |
| CDK bootstrap stack (`CDKToolkit`) | Pennies | Created by `cdk bootstrap`. `cdk deploy` needs it. |

Idle total: about $0.50–1 a month, mostly the hosted zone.

## Tags

Every resource above has these three tags, except the CDK bootstrap stack. Give
new ones the same.

| Tag | Values |
|---|---|
| `Project` | `shared` if another project can use it too, otherwise `game-accessories` |
| `Environment` | `demo` |
| `ManagedBy` | `console` if made by hand, `cdk` if a stack creates it |

`Project=shared` covers the VPC, its subnets, route tables, internet gateway and S3
endpoint, the DB subnet group, the ECS cluster, the hosted zone, the SES identities
and the GitHub OIDC provider. Check what else uses a shared resource before changing
or deleting it. The security groups belong to this project, because their rules fit
its ports.

To list a project's resources, filter by `Project` in Tag Editor with all regions
selected. IAM roles may be missing there: look for their tags in IAM.

## Tear down: demo stack

Together these cost about $0.20 an hour.

| Resource | Why it goes |
|---|---|
| NAT gateway, Elastic IP and the NAT route | Hourly charge plus the public IPv4 address. One gateway serves both app subnets. |
| Application Load Balancer, listeners, target group | Hourly charge plus LCUs and one public IPv4 per AZ. |
| `demoapi` DNS record | It points at the ALB, which gets a new address each time. |
| RDS instance (Multi-AZ) | Hourly instance cost, doubled by the standby. Stopping it isn't enough: storage is still billed and AWS restarts it after 7 days. It is deleted with no final snapshot, because the seed rebuilds the data. |
| ECS task definition and service (Fargate API tasks) | Billed per vCPU and GB while tasks run. The task definition needs the new database's address, and the service needs the target group. |
| EventBridge schedule for the sales Lambda, and its permission | Left running, it would invoke the Lambda every 10 minutes against a database that no longer exists. |

## Running a demo

1. **Deploy the stack** from `infra/demo`, with its virtual environment active.
   This takes about 15 minutes.

   ```bash
   cdk deploy
   ```

2. **Run the pipeline.** The API service starts with 0 tasks, so `demoapi`
   answers 503 until the pipeline migrates and seeds the database and scales the
   service up. A push that only changes `infra/` doesn't start it: rerun the last
   run on GitHub (possible for 30 days), or push a backend, frontend or Lambda
   change. This takes about 6 minutes.
3. **Test.** Subscribe with an address that is verified in SES.
4. **Destroy the stack.** This permanently deletes the database, with every
   account and order in it.

   ```bash
   cdk destroy
   ```

   It keeps going in CloudFormation if the terminal closes. Check that it ends
   as `DELETE_COMPLETE`: after a `DELETE_FAILED`, whatever is left is still billed.

## Caveats

- **Sharing the VPC with another project.** This stack adds the `0.0.0.0/0` route to
  the private app route table and removes it on destroy, and a route table can hold
  only one. A second stack adding the same route fails to deploy, and a project that
  relies on this stack's NAT gateway loses its way out when the stack is destroyed.
  Give the other project its own private app subnets and route table.
- **The schedule's first run can fail.** The rule is created about a minute
  before its permission to invoke the Lambda. Runs before the pipeline has
  created the tables fail as well. Both are harmless.
- **The database's address** has stayed the same between deploys, because the
  instance identifier is fixed. The sales Lambda's `DB_CONNECTION_STRING` relies
  on that, so update it if the identifier ever changes.
- **There is no WAF on the ALB.** CloudFront's covers the site and images, not
  the API. A web ACL for the ALB would belong in the demo stack: it costs about
  $5 a month plus $1 per rule, prorated by the hour, even with no traffic.
