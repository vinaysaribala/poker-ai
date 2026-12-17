#!/usr/bin/env python3
"""Static guardrails for the FND-04 plan-only infrastructure workflow."""

from pathlib import Path
import sys
import re


ROOT = Path(__file__).resolve().parent.parent
WORKFLOW = ROOT / ".github" / "workflows" / "infrastructure.yml"
TERRAFORM = ROOT / "infra" / "terraform"
WORKFLOW_RUNS = (
    'python3 tools/check_iac.py',
    'docker run --rm -v "${{ github.workspace }}:/workspace" -w /workspace '
    'hashicorp/terraform:1.13.5 fmt -check -recursive infra/terraform',
    'docker run --rm -v "${{ github.workspace }}:/workspace" -w /workspace '
    'hashicorp/terraform:1.13.5 -chdir=infra/terraform init -backend=false',
    'docker run --rm -v "${{ github.workspace }}:/workspace" -w /workspace '
    'hashicorp/terraform:1.13.5 -chdir=infra/terraform validate',
    'docker run --rm -v "${{ github.workspace }}:/workspace" -w /workspace '
    'hashicorp/terraform:1.13.5 -chdir=infra/terraform plan '
    '-input=false -refresh=false -lock=false',
)
VERSIONS_FIXTURE = (
    'terraform {\n'
    '  required_version = ">= 1.13.0"\n'
    '\n'
    '  required_providers {}\n'
    '}\n'
)
EXPECTED_WORKFLOW = """name: Infrastructure plan-only guardrails

on:
  pull_request:
  push:
    branches: [main]

permissions:
  contents: read

jobs:
  terraform-static:
    name: Terraform static plan-only validation
    runs-on: ubuntu-24.04
    timeout-minutes: 10
    steps:
      - name: Check out repository
        uses: actions/checkout@11bd71901bbe5b1630ceea73d27597364c9af683 # v4.2.2
        with:
          persist-credentials: false
      - name: Check plan-only guardrails
        run: python3 tools/check_iac.py
      - name: Format Terraform fixture
        run: docker run --rm -v "${{ github.workspace }}:/workspace" -w /workspace hashicorp/terraform:1.13.5 fmt -check -recursive infra/terraform
      - name: Initialize Terraform fixture
        run: docker run --rm -v "${{ github.workspace }}:/workspace" -w /workspace hashicorp/terraform:1.13.5 -chdir=infra/terraform init -backend=false
      - name: Validate Terraform fixture
        run: docker run --rm -v "${{ github.workspace }}:/workspace" -w /workspace hashicorp/terraform:1.13.5 -chdir=infra/terraform validate
      - name: Plan Terraform fixture
        run: docker run --rm -v "${{ github.workspace }}:/workspace" -w /workspace hashicorp/terraform:1.13.5 -chdir=infra/terraform plan -input=false -refresh=false -lock=false
"""


def check_iac() -> list[str]:
    errors: list[str] = []
    workflow_text = WORKFLOW.read_text(encoding="utf-8") if WORKFLOW.exists() else ""
    if not workflow_text:
        return ["missing infrastructure workflow"]

    if workflow_text != EXPECTED_WORKFLOW:
        errors.append(
            "workflow must exactly match the approved plan-only sequence"
        )

    forbidden = re.compile(
        r"(?i)\b(?:terraform(?:-[a-z0-9]+)?|hashicorp/terraform(?::[^\s]+)?)"
        r"\b[^\n]*(?:\bapply\b|\bdestroy\b)"
    )
    if forbidden.search(workflow_text):
        errors.append("forbidden Terraform apply or destroy command")

    required = (
        "pull_request:",
        "contents: read",
    )
    for value in required:
        if value not in workflow_text:
            errors.append(f"missing required workflow value: {value}")

    if not TERRAFORM.exists():
        errors.append("missing Terraform fixture directory")
        return errors

    root_files = sorted(
        path
        for path in TERRAFORM.iterdir()
        if path.is_file()
        and (path.suffix in (".tf", ".tf.json") or path.name.endswith(".tf.json"))
    )
    unexpected_files = [
        path.name for path in root_files if path.name != "versions.tf"
    ]
    for name in unexpected_files:
        errors.append(f"unexpected root Terraform configuration: {name}")

    versions_file = TERRAFORM / "versions.tf"
    if not versions_file.is_file():
        errors.append("missing Terraform versions fixture")
    else:
        text = versions_file.read_text(encoding="utf-8")
        if text != VERSIONS_FIXTURE:
            errors.append(
                "versions.tf must exactly match the providerless FND-04 fixture"
            )

    return errors


def main() -> int:
    errors = check_iac()
    if errors:
        print("\n".join(errors), file=sys.stderr)
        return 1
    print("Infrastructure plan-only guardrails passed.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
