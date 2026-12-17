import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

from tools.check_iac import check_iac
from tools.check_iac import WORKFLOW_RUNS
from tools.check_iac import EXPECTED_WORKFLOW


class CheckIacTests(unittest.TestCase):
    def test_guardrails_accept_plan_only_workflow(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            workflow = root / ".github" / "workflows" / "infrastructure.yml"
            terraform = root / "infra" / "terraform"
            workflow.parent.mkdir(parents=True)
            terraform.mkdir(parents=True)
            workflow.write_text(EXPECTED_WORKFLOW, encoding="utf-8")
            (terraform / "versions.tf").write_text(
                'terraform {\n'
                '  required_version = ">= 1.13.0"\n'
                '\n'
                '  required_providers {}\n'
                '}\n',
                encoding="utf-8",
            )

            with patch("tools.check_iac.ROOT", root), patch(
                "tools.check_iac.WORKFLOW",
                workflow,
            ), patch("tools.check_iac.TERRAFORM", terraform):
                self.assertEqual(check_iac(), [])

    def test_guardrails_accept_exact_workflow_text(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            workflow = root / ".github" / "workflows" / "infrastructure.yml"
            terraform = root / "infra" / "terraform"
            workflow.parent.mkdir(parents=True)
            terraform.mkdir(parents=True)
            workflow.write_text(EXPECTED_WORKFLOW, encoding="utf-8")
            (terraform / "versions.tf").write_text(
                'terraform {\n'
                '  required_version = ">= 1.13.0"\n'
                '\n'
                '  required_providers {}\n'
                '}\n',
                encoding="utf-8",
            )

            with patch("tools.check_iac.ROOT", root), patch(
                "tools.check_iac.WORKFLOW",
                workflow,
            ), patch("tools.check_iac.TERRAFORM", terraform):
                self.assertEqual(check_iac(), [])

    def test_guardrails_reject_plan_replacement_omission_and_reordering(self):
        plan_line = (
            "        run: docker run --rm -v \"${{ github.workspace }}:/workspace\" "
            "-w /workspace hashicorp/terraform:1.13.5 "
            "-chdir=infra/terraform plan "
            "-input=false -refresh=false -lock=false\n"
        )
        validate_line = (
            "        run: docker run --rm -v \"${{ github.workspace }}:/workspace\" "
            "-w /workspace hashicorp/terraform:1.13.5 "
            "-chdir=infra/terraform validate\n"
        )

        replacements = (
            EXPECTED_WORKFLOW.replace(plan_line, validate_line),
            EXPECTED_WORKFLOW.replace(plan_line, ""),
            EXPECTED_WORKFLOW.replace(plan_line, validate_line + plan_line),
        )
        for text in replacements:
            with self.subTest(text=text), tempfile.TemporaryDirectory() as directory:
                root = Path(directory)
                workflow = root / ".github" / "workflows" / "infrastructure.yml"
                terraform = root / "infra" / "terraform"
                workflow.parent.mkdir(parents=True)
                terraform.mkdir(parents=True)
                workflow.write_text(text, encoding="utf-8")
                (terraform / "versions.tf").write_text(
                    'terraform {\n'
                    '  required_version = ">= 1.13.0"\n'
                    '\n'
                    '  required_providers {}\n'
                    '}\n',
                    encoding="utf-8",
                )

                with patch("tools.check_iac.ROOT", root), patch(
                    "tools.check_iac.WORKFLOW",
                    workflow,
                ), patch("tools.check_iac.TERRAFORM", terraform):
                    errors = check_iac()

                self.assertTrue(
                    any("exactly match" in error or "approved plan-only sequence" in error for error in errors)
                )

    def test_guardrails_reject_multiline_apply_and_destroy(self):
        for operation in ("apply", "destroy"):
            with self.subTest(operation=operation), tempfile.TemporaryDirectory() as directory:
                root = Path(directory)
                workflow = root / ".github" / "workflows" / "infrastructure.yml"
                terraform = root / "infra" / "terraform"
                workflow.parent.mkdir(parents=True)
                terraform.mkdir(parents=True)
                forbidden_step = (
                    "\n      - name: Forbidden\n"
                    "        run: |\n"
                    "          docker run --rm -v \"${{ github.workspace }}:/workspace\" \\\n"
                    "            -w /workspace/infra/terraform \\\n"
                    "            hashicorp/terraform:1.13.5 \\\n"
                    f"            {operation} -input=false\n"
                )
                workflow.write_text(
                    EXPECTED_WORKFLOW.replace(
                        "      - name: Plan Terraform fixture\n",
                        forbidden_step + "      - name: Plan Terraform fixture\n",
                    ),
                    encoding="utf-8",
                )
                (terraform / "versions.tf").write_text(
                    'terraform {\n'
                    '  required_version = ">= 1.13.0"\n'
                    '\n'
                    '  required_providers {}\n'
                    '}\n',
                    encoding="utf-8",
                )

                with patch("tools.check_iac.ROOT", root), patch(
                    "tools.check_iac.WORKFLOW",
                    workflow,
                ), patch("tools.check_iac.TERRAFORM", terraform):
                    errors = check_iac()

                self.assertTrue(
                    any("approved plan-only sequence" in error for error in errors)
                )

    def test_guardrails_reject_apply_and_destroy(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            workflow = root / ".github" / "workflows" / "infrastructure.yml"
            terraform = root / "infra" / "terraform"
            workflow.parent.mkdir(parents=True)
            terraform.mkdir(parents=True)
            workflow.write_text(
                "pull_request:\npermissions:\n  contents: read\n"
                "terraform apply\nterraform destroy\n"
                "steps:\n"
                + "".join(f"  - name: Step\n    run: {line}\n" for line in WORKFLOW_RUNS),
                encoding="utf-8",
            )
            (terraform / "versions.tf").write_text(
                'terraform {\n'
                '  required_version = ">= 1.13.0"\n'
                '\n'
                '  required_providers {}\n'
                '}\n',
                encoding="utf-8",
            )

            with patch("tools.check_iac.ROOT", root), patch(
                "tools.check_iac.WORKFLOW",
                workflow,
            ), patch("tools.check_iac.TERRAFORM", terraform):
                errors = check_iac()

            self.assertTrue(
                any("forbidden Terraform apply or destroy" in error for error in errors)
            )

    def test_guardrails_require_providerless_fixture(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            workflow = root / ".github" / "workflows" / "infrastructure.yml"
            terraform = root / "infra" / "terraform"
            workflow.parent.mkdir(parents=True)
            terraform.mkdir(parents=True)
            workflow.write_text(
                "pull_request:\npermissions:\n  contents: read\n"
                "steps:\n"
                + "".join(f"  - name: Step\n    run: {line}\n" for line in WORKFLOW_RUNS),
                encoding="utf-8",
            )
            (terraform / "versions.tf").write_text(
                'terraform {\n  required_providers {\n'
                '    azurerm = { source = "hashicorp/azurerm" }\n'
                "  }\n}\n",
                encoding="utf-8",
            )

            with patch("tools.check_iac.ROOT", root), patch(
                "tools.check_iac.WORKFLOW",
                workflow,
            ), patch("tools.check_iac.TERRAFORM", terraform):
                errors = check_iac()

            self.assertTrue(
                any("FND-04 fixture" in error for error in errors)
            )

    def test_guardrails_reject_docker_apply_and_destroy_forms(self):
        for operation in ("apply", "destroy"):
            with self.subTest(operation=operation), tempfile.TemporaryDirectory() as directory:
                root = Path(directory)
                workflow = root / ".github" / "workflows" / "infrastructure.yml"
                terraform = root / "infra" / "terraform"
                workflow.parent.mkdir(parents=True)
                terraform.mkdir(parents=True)
                workflow.write_text(
                    "pull_request:\npermissions:\n  contents: read\n"
                    "steps:\n"
                    + "".join(
                        f"  - name: Step\n    run: {line}\n"
                        for line in WORKFLOW_RUNS
                    )
                    + "  - name: Forbidden\n"
                    + "    run: docker run --rm -w /workspace/infra/terraform "
                    + "hashicorp/terraform:1.13.5 "
                    + f"{operation} -input=false\n",
                    encoding="utf-8",
                )
                (terraform / "versions.tf").write_text(
                    'terraform {\n'
                    '  required_version = ">= 1.13.0"\n'
                    '\n'
                    '  required_providers {}\n'
                    '}\n',
                    encoding="utf-8",
                )

                with patch("tools.check_iac.ROOT", root), patch(
                    "tools.check_iac.WORKFLOW",
                    workflow,
                ), patch("tools.check_iac.TERRAFORM", terraform):
                    errors = check_iac()

                self.assertTrue(
                    any("approved plan-only sequence" in error for error in errors)
                )

    def test_guardrails_reject_extra_root_configuration(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            workflow = root / ".github" / "workflows" / "infrastructure.yml"
            terraform = root / "infra" / "terraform"
            workflow.parent.mkdir(parents=True)
            terraform.mkdir(parents=True)
            workflow.write_text(
                "pull_request:\npermissions:\n  contents: read\n"
                "steps:\n"
                + "".join(f"  - name: Step\n    run: {line}\n" for line in WORKFLOW_RUNS),
                encoding="utf-8",
            )
            (terraform / "versions.tf").write_text(
                'terraform {\n'
                '  required_version = ">= 1.13.0"\n'
                '\n'
                '  required_providers {}\n'
                '}\n',
                encoding="utf-8",
            )
            (terraform / "main.tf").write_text(
                'provider "azurerm" {}\n',
                encoding="utf-8",
            )

            with patch("tools.check_iac.ROOT", root), patch(
                "tools.check_iac.WORKFLOW",
                workflow,
            ), patch("tools.check_iac.TERRAFORM", terraform):
                errors = check_iac()

            self.assertTrue(
                any("unexpected root Terraform configuration: main.tf" in error for error in errors)
            )

    def test_guardrails_reject_appended_versions_block(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            workflow = root / ".github" / "workflows" / "infrastructure.yml"
            terraform = root / "infra" / "terraform"
            workflow.parent.mkdir(parents=True)
            terraform.mkdir(parents=True)
            workflow.write_text(
                "pull_request:\npermissions:\n  contents: read\n"
                "steps:\n"
                + "".join(f"  - name: Step\n    run: {line}\n" for line in WORKFLOW_RUNS),
                encoding="utf-8",
            )
            (terraform / "versions.tf").write_text(
                'terraform {\n'
                '  required_version = ">= 1.13.0"\n'
                '\n'
                '  required_providers {}\n'
                '}\n'
                'provider "azurerm" {}\n',
                encoding="utf-8",
            )

            with patch("tools.check_iac.ROOT", root), patch(
                "tools.check_iac.WORKFLOW",
                workflow,
            ), patch("tools.check_iac.TERRAFORM", terraform):
                errors = check_iac()

            self.assertTrue(
                any("exactly match" in error for error in errors)
            )


if __name__ == "__main__":
    unittest.main()
