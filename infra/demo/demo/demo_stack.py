from aws_cdk import (
    CfnTag,
    Duration,
    RemovalPolicy,
    SecretValue,
    Stack,
    aws_certificatemanager as acm,
    aws_ec2 as ec2,
    aws_ecr as ecr,
    aws_ecs as ecs,
    aws_elasticloadbalancingv2 as elbv2,
    aws_iam as iam,
    aws_lambda as lambda_,
    aws_logs as logs,
    aws_rds as rds,
    aws_route53 as route53,
    aws_route53_targets as targets,
    aws_ssm as ssm,
        aws_events as eventbridge,
    aws_events_targets as eventbridge_targets,
)
from constructs import Construct

class DemoStack(Stack):
    # VPC configuration
    vpc = 'vpc-0642cff6bdf016587'
    vpc_zone = 'eu-west-1a'
    vpc_cidr = '172.30.0.0/16'
    azs = ['eu-west-1a', 'eu-west-1b']
    public_subnets = {'a': 'subnet-02efa37ad0c8446f9', 'b': 'subnet-05de0519e95f502c6'}
    app_subnets = {'a': 'subnet-0a7a1e235fcae90e2', 'b': 'subnet-0b4e985dbd149c3a5'}
    data_subnets = {'a': 'subnet-0afd592c6ee32da64', 'b': 'subnet-05b0da2168c69cc15'}
    private_app_route_table = 'rtb-041d2684c7a833338'
    # Security Groups
    demo_alb_sg = 'sg-06c858f99f887c636'
    demo_app_sg = 'sg-0ca49f74446ecc8cb'
    demo_data_sg = 'sg-0933d503bdccbcce9'
    # RDS configuration
    db_subnet_group = 'demo-subnet-group'
    # ECS configuration
    ecs_cluster = 'demo-cluster'
    exec_role = 'demoGameAccessoriesAppEcsTaskExecutionRole'
    task_role = 'demoGameAccessoriesApiTaskRole'
    ecr_repo = 'demo/game-accessories-app'
    log_group = '/ecs/demo-game-accessories-api-task-definition'
    # ALB configuration
    certificate_arn = 'arn:aws:acm:eu-west-1:502377191133:certificate/a3e7e8c2-d785-4abd-9ef0-4e88dd82610a'
    hosted_zone_id = 'Z09761131CZHHLAX934ZP'
    hosted_zone_name = 'abdulazizalsuhaibani.com'
    # Lambda configuration
    sales_lambda = 'demo-game-accessories-sales-calculation'

    def __init__(self, scope: Construct, construct_id: str, **kwargs) -> None:
        super().__init__(scope, construct_id, **kwargs)
        # Create VPC from existing attributes
        vpc = ec2.Vpc.from_vpc_attributes(
            self, "DemoVpc",
            vpc_id=self.vpc,
            vpc_cidr_block=self.vpc_cidr,
            availability_zones=self.azs,
            public_subnet_ids=list(self.public_subnets.values()),
            private_subnet_ids=list(self.app_subnets.values()),
            isolated_subnet_ids=list(self.data_subnets.values()),
        )
        # Create Hosted Zone from existing attributes
        hosted_zone = route53.HostedZone.from_hosted_zone_attributes(
            self, "DemoHostedZone",
            hosted_zone_id=self.hosted_zone_id,
            zone_name=self.hosted_zone_name,
        ) 
        # Create Lambda function from existing attributes
        sales_lambda = lambda_.Function.from_function_arn(
            self, "DemoSalesLambda",
            function_arn=f"arn:aws:lambda:eu-west-1:{self.account}:function:{self.sales_lambda}",
        )

       # NAT gateway in a public subnet, shared by both app subnets
        nat_eip = ec2.CfnEIP(
            self, "DemoNatEip",
            domain="vpc",
            tags=[CfnTag(key="Name", value="DemoNatGateway")],
        )
        nat_gateway = ec2.CfnNatGateway(
            self, "DemoNatGateway",
            allocation_id=nat_eip.attr_allocation_id,
            subnet_id=self.public_subnets['a'],
            tags=[CfnTag(key="Name", value="DemoNatGateway")],
        )
        nat_route = ec2.CfnRoute(
            self, "DemoPrivateAppRoute",
            route_table_id=self.private_app_route_table,
            destination_cidr_block="0.0.0.0/0",
            nat_gateway_id=nat_gateway.ref,
        )

        # Create RDS multiaz instance
        db_instance = rds.CfnDBInstance(
            self, "DemoRDSInstance",
            db_instance_identifier="demo-game-accessories-rds-instance",
            db_instance_class="db.t4g.micro",
            engine="postgres",
            engine_version="17",
            db_name="gameaccessories",
            master_username="postgres",
            # reads the existing SecureString; only the reference goes in the template
            master_user_password=SecretValue.ssm_secure(
                "/demo/game-accessories/db-password"
            ).unsafe_unwrap(),
            allocated_storage="20",
            storage_type="gp3",
            storage_encrypted=True,
            multi_az=True,
            vpc_security_groups=[self.demo_data_sg],
            db_subnet_group_name=self.db_subnet_group,
            publicly_accessible=False,
            deletion_protection=False,
            delete_automated_backups=True,
            backup_retention_period=1,
            tags=[CfnTag(key="Name", value="DemoGameAccessoriesRDSInstance")],
        )
        db_instance.apply_removal_policy(RemovalPolicy.DESTROY)

        # Create ALB and target group with health check and listener for HTTPS and HTTP redirect to HTTPS
        alb = elbv2.ApplicationLoadBalancer(
            self, "DemoGameAccessoriesALB",
            vpc=vpc,
            internet_facing=True,
            security_group=ec2.SecurityGroup.from_security_group_id(
                self, "DemoALBSecurityGroup", security_group_id=self.demo_alb_sg, mutable=False
            ),     
            vpc_subnets=ec2.SubnetSelection(subnet_type=ec2.SubnetType.PUBLIC)
        )
        target_group = elbv2.ApplicationTargetGroup(
            self, "DemoGameAccessoriesTargetGroup",
            vpc=vpc,
            port=5125,
            protocol=elbv2.ApplicationProtocol.HTTP,
            target_type=elbv2.TargetType.IP,
            health_check=elbv2.HealthCheck(
                path="/",
                interval=Duration.seconds(30),
                timeout=Duration.seconds(5),
                healthy_threshold_count=2,
                unhealthy_threshold_count=5,
            ),
            deregistration_delay=Duration.seconds(30),
        )
        https_listener = elbv2.ApplicationListener(
            self, "DemoGameAccessoriesListenerHTTPS",
            port=443,
            protocol=elbv2.ApplicationProtocol.HTTPS,
            load_balancer=alb,
            certificates=[acm.Certificate.from_certificate_arn(
                self, "DemoGameAccessoriesCertificate", certificate_arn=self.certificate_arn
            )],
            default_target_groups=[target_group],
            open=False
        )
        http_listener = elbv2.ApplicationListener(
            self, "DemoGameAccessoriesListenerHTTP",
            port=80,
            protocol=elbv2.ApplicationProtocol.HTTP,
            load_balancer=alb,
            default_action=elbv2.ListenerAction.redirect(
                protocol="HTTPS",
                port="443",
                permanent=True
            ),
            open=False
        )

        # Create dns record for the ALB in the hosted zone
        route53.ARecord(
            self, "DemoGameAccessoriesALBDnsRecord",
            zone=hosted_zone,
            record_name="demoapi",
            target=route53.RecordTarget.from_alias(targets.LoadBalancerTarget(alb)),
        )

        # Created here because it needs the new RDS address
        task_definition = ecs.FargateTaskDefinition(
            self, "DemoTaskDefinition",
            family="demo-game-accessories-api-task-definition",
            cpu=256,
            memory_limit_mib=512,
            execution_role=iam.Role.from_role_arn(
                self, "DemoExecutionRole",
                f"arn:aws:iam::{self.account}:role/{self.exec_role}",
                mutable=False,
            ),
            task_role=iam.Role.from_role_arn(
                self, "DemoTaskRole",
                f"arn:aws:iam::{self.account}:role/{self.task_role}",
                mutable=False,
            )
        )

        def secret(name: str) -> ecs.Secret:
            return ecs.Secret.from_ssm_parameter(
                ssm.StringParameter.from_secure_string_parameter_attributes(
                    self, f"Param-{name}",
                    parameter_name=f"/demo/game-accessories/{name}",
                )
            )

        task_definition.add_container(
            "Main",
            image=ecs.ContainerImage.from_ecr_repository(
                ecr.Repository.from_repository_name(
                    self, "DemoGameAccessoriesEcrRepo", self.ecr_repo
                ),
                tag="latest",
            ),
            port_mappings=[ecs.PortMapping(container_port=5125)],
            logging=ecs.LogDriver.aws_logs(
                stream_prefix="ecs",
                log_group=logs.LogGroup.from_log_group_name(
                    self, "DemoGameAccessoriesLogGroup", self.log_group
                ),
            ),
            environment={
                "Jwt__Issuer": "https://demoapi.abdulazizalsuhaibani.com",
                "Jwt__Audience": "https://demoapi.abdulazizalsuhaibani.com",
                "Storefront__BaseUrl": "https://d166e556sy3uol.cloudfront.net",
                "Sqs__EmailQueueUrl": "https://sqs.eu-west-1.amazonaws.com/502377191133/demo-game-accessories-emails",
                "Database__MigrateOnStartup": "false",
                "ConnectionStrings__Local": f"Host={db_instance.attr_endpoint_address};Port=5432;Database=gameaccessories;Username=postgres",
            },
            secrets={
                "PGPASSWORD": secret("db-password"),
                "Jwt__Key": secret("jwt-key"),
                "Seed__AdminEmail": secret("seed-admin-email"),
                "Seed__AdminPassword": secret("seed-admin-password"),
            },
        )

        service = ecs.FargateService(
            self, "DemoGameAccessoriesFargateService",
            service_name="demo-game-accessories-api",
            cluster=ecs.Cluster.from_cluster_attributes(
                self, "DemoEcsCluster", cluster_name=self.ecs_cluster, vpc=vpc,
            ),
            task_definition=task_definition,
            desired_count=0,
            assign_public_ip=False,
            vpc_subnets=ec2.SubnetSelection(
                subnet_type=ec2.SubnetType.PRIVATE_WITH_EGRESS
            ),
            security_groups=[ec2.SecurityGroup.from_security_group_id(
                self, "DemoAppSecurityGroup", self.demo_app_sg, mutable=False
            )],
            health_check_grace_period=Duration.seconds(60),
            circuit_breaker=ecs.DeploymentCircuitBreaker(rollback=True),
            min_healthy_percent=100,
            propagate_tags=ecs.PropagatedTagSource.SERVICE,
        )
        service.attach_to_application_target_group(target_group)
        service.node.add_dependency(https_listener, nat_route)

        # Add EventBridge rule to trigger Lambda function for sales calculation every 10 minutes
        event_rule = eventbridge.Rule(
            self, "DemoSalesCalculationRule",
            schedule=eventbridge.Schedule.rate(Duration.minutes(10)),
        )
        event_rule.add_target(eventbridge_targets.LambdaFunction(sales_lambda))
        event_rule.node.add_dependency(db_instance, nat_route)