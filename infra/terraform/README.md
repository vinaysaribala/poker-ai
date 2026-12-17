# Terraform infrastructure boundary

This directory reserves the infrastructure-as-code structure for approved Azure
deployment milestones. It intentionally contains no Azure provider, resources,
state configuration or credentials.

## Environment layout

Use reviewed modules under `modules/` and environment compositions under
`environments/<environment>/`. Keep environment directories thin: module
selection and environment values belong there, while reusable resource behavior
belongs in modules.

The first approved cloud environment must use separate `dev`, `staging` and
`production` compositions when they exist. Do not copy state or secrets between
environments. Each environment needs its own state scope, locking and access
boundary.

## State and identity

Store state remotely with encryption and locking. Limit state access to the
deployment identity and audited infrastructure operators. Never commit state
files, provider credentials or secrets. If an external secret is unavoidable,
store it in an approved secret store and pass only an identifier or managed
identity reference to Terraform.

GitHub Actions must use workload identity federation and short-lived OIDC
tokens. A deployment workflow must not receive a long-lived Azure client secret.
Pin actions, restrict workflow permissions and expose protected release approval
before any apply job can run.

## Approval and delivery

Pull requests may run format, initialization, validation and policy review.
They must not apply or destroy infrastructure. The apply job is allowed only
after AZ-01 and AZ-02 approval, from a protected branch/environment, and after
the plan is reviewed and approved.

Database migrations are a controlled release step. Terraform must not run
destructive migrations implicitly. Deploy immutable API/container images and
support health checks, staged rollout and rollback.

## Drift and cleanup

At the cloud milestone, compare the last approved plan with the actual state
before apply. Investigate out-of-band changes, update the approved configuration
or restore the expected state through an audited change. No automatic apply,
destroy or state replacement is part of FND-04.

Run destroy only as a separately approved cleanup operation for a disposable
environment. Require a reviewed plan, the owner approval and a documented
resource and secret cleanup check. Confirm PostgreSQL backups, DNS, container
registries, monitoring resources and logs are removed or retained only when
approved.
