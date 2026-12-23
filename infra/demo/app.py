#!/usr/bin/env python3
import os

import aws_cdk as cdk

from demo.demo_stack import DemoStack


app = cdk.App()
DemoStack(app, "DemoStack",
    env=cdk.Environment(account="502377191133", region="eu-west-1"),
)
app.synth()
