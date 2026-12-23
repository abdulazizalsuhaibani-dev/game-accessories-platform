# What stays between demos, and what gets torn down

The AWS demo is split in two:

- **Persistent resources**: created by hand in the console, not by
  CloudFormation. They cost nothing, or close to nothing, while idle. Create
  them once and leave them.
- **Demo stack**: a CloudFormation stack for anything billed by the hour or
  that only makes sense while the app is running. Create it for a demo and
  delete it afterwards.

Because the persistent resources aren't in a stack, there are no exports to
import. The demo stack has to receive their IDs another way:

- **Template parameters with AWS-specific types**, such as `AWS::EC2::VPC::Id`,
  `List<AWS::EC2::Subnet::Id>` and `List<AWS::EC2::SecurityGroup::Id>`. The
  console shows dropdowns of what exists. You still pick the right ones each
  time you create the stack.
- **IDs stored in Parameter Store.** Use parameters typed
  `AWS::SSM::Parameter::Value<String>` with defaults such as `/demo/vpc-id`.
  The template then fills them in on its own each time. Route table IDs, role
  ARNs and the ECR URI have no AWS-specific type, so they're plain `String`
  parameters either way.

Deleting the demo stack never touches the hand-made resources. That also means
nothing protects them or records how they were set up, so tag them (for
example `project=game-accessories-demo`) to find them later.

Prices are approximate us-east-1 list prices, not checked against a live bill.

## Keep: created by hand

| Resource | Idle cost | Notes |
|---|---|---|
| VPC, 6 subnets, route tables + associations | Free | The demo stack adds the NAT route (`AWS::EC2::Route`) to the private route tables and removes it on delete. |
| Internet gateway + VPC attachment | Free | It has no public IPv4 address of its own. |
| Security groups (ALB, API, Lambda, migration, RDS) | Free | Rules that reference other SGs stay valid because all the SGs live here. |
| S3 gateway endpoint | Free | Gateway endpoints have no hourly charge, unlike interface endpoints. |
| RDS DB subnet group | Free | Only the instance costs money. |
| ECR repository | ~$0.10/GB-month | One API image is a few cents a month. A lifecycle policy that keeps the last few images stops it growing. |
| GitHub OIDC provider + IAM roles | Free | Deploy role, ECS task execution and task roles, Lambda roles. |
| ECS cluster + task definitions | Free | Fargate clusters cost nothing without running tasks. |
| Lambda functions (sale announcer, email sender) | Free when not invoked | VPC Lambda ENIs are free too. Their triggers belong in the demo stack (see below). |
| S3 buckets (site, images) | Pennies | Uploaded images survive between demos. |
| CloudFront distribution (one, shared by site and images) | Free when no one visits | The images bucket is a second origin behind `/images/*`, because all 3 Free plans are in use. The Free flat-rate plan is $0 with WAF included, limited to 3 plans per AWS account. Other distributions can use pay-as-you-go, which has its own always-free allowance (1 TB and 10M requests a month). See the WAF caveat below. |
| ACM certificates | Free | The CloudFront ones must be in us-east-1. They need a domain to validate. |
| Route 53 hosted zone (optional) | $0.50/month | Only needed with a custom domain, and even then any DNS provider works. If you use one, keep it: recreating it changes the name servers, so the domain would need updating every time. |
| SES verified identity | Free | Production (out-of-sandbox) access is per account and per region, so keep the identity. |
| Parameter Store SecureStrings | Free | Standard tier with the `aws/ssm` key. These are created outside CloudFormation anyway. |
| CloudWatch log groups | ~$0.03/GB-month | Set a retention period so old logs don't pile up. |

Idle total: about $0.50–1 a month, mostly the hosted zone.

## Tear down: demo stack

| Resource | Why it goes |
|---|---|
| NAT gateway + Elastic IP (+ its routes) | ~$0.045/hour plus the public IPv4 address. The biggest hourly cost. |
| Application Load Balancer, listeners, target groups | ~$0.0225/hour plus LCUs and one public IPv4 per AZ. |
| RDS instance (Multi-AZ) | Hourly instance cost, doubled by the standby. Stopping it isn't enough: storage is still billed and AWS restarts it after 7 days. The seed script rebuilds the data, so delete it with `DeletionPolicy: Delete`. |
| ECS service (Fargate API tasks) | Billed per vCPU and GB per hour while tasks run. The service also depends on the ALB target group. |
| WAF web ACLs (ALB, and any pay-as-you-go distribution) | ~$5/month each plus $1 per rule, whether or not traffic arrives. Included at no charge on a CloudFront Free plan. |
| EventBridge schedule for the sale announcer | Left running, it invokes the Lambda every 10 minutes against a database that no longer exists. |
| SQS queue + Lambda event source mapping | The mapping polls the queue nonstop, and each poll is a billed request. Without the API there's nothing to send. |

## Caveats

- **WAF on CloudFront.** This only matters for pay-as-you-go distributions. On a
  flat-rate plan the web ACL is included and must stay attached. A CloudFront distribution takes its web ACL as a
  property (`WebACLId`). `AWS::WAFv2::WebACLAssociation` doesn't support
  CloudFront, so a WAF in the demo stack can't attach itself to a hand-made
  distribution. You have three options:
  - Move the distributions into the demo stack.
  - Create the WAF by hand with the distributions and pay for it monthly.
  - Attach and detach the web ACL by hand in the console around each demo.
- **The ALB's WAF** has no such problem. The association can live in the demo
  stack with the ALB.
- **Order of operations.**
  - Bring up: persistent resources (once, by hand) → push image to ECR → demo
    stack → migration task → seed → scale the API service up.
  - Tear down: demo stack only.
