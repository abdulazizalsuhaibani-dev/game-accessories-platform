#!/usr/bin/env python3
import os

import aws_cdk as cdk

from demo.demo_stack import DemoStack


app = cdk.App()
DemoStack(app, "DemoGameAccessories",
    env=cdk.Environment(account="502377191133", region="eu-west-1"),
)
cdk.Tags.of(app).add("Project", "game-accessories")
cdk.Tags.of(app).add("Environment", "demo")
cdk.Tags.of(app).add("ManagedBy", "cdk")
app.synth()
