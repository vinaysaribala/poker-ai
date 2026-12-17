# FND-04 infrastructure guardrail notes

## Terraform state and plan/apply

Terraform compares a desired configuration with state and produces an execution
plan. Remote state is operational data and may contain identifiers or sensitive
values, so it requires encryption, locking, access control and auditability.
Modules keep reusable infrastructure coherent; thin environment compositions
keep environment differences explicit.

Plan and apply should be separate operations. A plan is reviewable evidence, but
an apply must use that reviewed plan and a protected approval boundary. Format,
init and validate checks protect syntax and configuration, while policy and
security review protect resource behavior.

## OIDC and credentials

OIDC replaces long-lived Azure deployment secrets with short-lived federation
claims tied to an approved repository, branch and environment. Protected
workflows still need the least Azure permissions required for a future apply.
The runtime application should use managed identity separately from deployment
identity.

## Drift and cleanup

Drift means real infrastructure differs from the reviewed configuration or state.
It should trigger investigation, not an automatic destructive reconciliation.
A cleanup or destroy path is also subject to approval because dependencies,
retained evidence, backups and public endpoints may need separate handling.

## Debugging lesson

A green format or validation command proves only the checks it ran. A workflow
that has no apply step is safe for review, but a future apply workflow remains
dangerous until branch protection, environment approval and least-privilege
credentials are verified. The plan-only fixture must continue to use no Azure
provider or credentials.
