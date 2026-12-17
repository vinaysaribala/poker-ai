# Infrastructure and release guardrails

This runbook prepares Terraform and GitHub Actions guardrails. It does not
authorize Azure provisioning, Terraform apply or Terraform destroy.

## Scope

FND-04 covers:

- Terraform module and environment conventions;
- remote-state encryption, locking and least-privilege access;
- OIDC deployment identity and protected environments;
- plan-only pull-request validation;
- drift review and explicit cleanup procedures;
- policy/security scan design for the first cloud release.

FND-04 does not select a final Azure region, tier, budget or provider. It does
not create resources. AZ-01, AZ-02 and the M4 provisioning gate remain separate
approvals.

## Environment separation

Use a separate Terraform composition and remote-state scope for each environment.
Treat state as sensitive: it can contain resource identifiers and other
operational metadata. Restrict read and write access and require audit history.
Production state access and infrastructure operator access must use separate
privileges from application runtime identity.

Local development remains Docker-based. Cloud development environments remain
unapproved until AZ-01 and AZ-02.

## Workflow rules

The infrastructure workflow must:

1. run only format, initialization, validation and policy checks that do not
   require Azure credentials;
2. run `terraform plan` only against a validated, credential-free fixture or a
   later approved read-only planning identity;
3. never contain an apply or destroy command;
4. use read-only repository permissions by default;
5. require protected review for any future apply workflow;
6. require explicit owner approval for the protected production environment;
7. fail closed if validation, policy or review evidence is missing.

An apply workflow is a future AZ-02 artifact. It must require a reviewed plan,
protected branch and environment, least-privilege OIDC, immutable image digests,
migration/rollback evidence and separate provisioning approval.

## Policy and security review

At AZ-02, review the Terraform plan with:

- Terraform format and init/validate checks;
- a pinned policy-as-code or IaC scanner such as Checkov or Trivy;
- required tags, region constraints, private network boundaries and managed
  identity expectations;
- state encryption, locking and access;
- public ingress, firewall/rate-limit and secret handling;
- no long-lived deployment credentials;
- backup, monitoring, cleanup and rollback resources.

Policy findings must be fixed or explicitly risk-accepted before apply. The
scanner configuration and its exact versions belong in AZ-02 evidence, not in
this non-provisioning task.

## Plan and drift procedure

Before a future deployment:

1. Confirm the approved task, region, tier and budget.
2. Check out the reviewed commit and initialize its pinned providers.
3. Generate a plan with no automatic approval.
4. Review resource additions, changes, replacements and destroys.
5. Resolve drift or out-of-band changes before apply.
6. Apply through the protected environment only after explicit approval.
7. Record the commit, plan, environment, approvals and resulting health evidence.

Never use state replacement or destructive migration as an implicit recovery
mechanism.

## Destroy and cleanup

Destroy or cleanup is allowed only for a named, approved disposable environment.
Before destruction:

1. export or preserve only approved audit/retention evidence;
2. review the destroy plan and dependency order;
3. obtain separate owner approval;
4. disable access and remove application traffic;
5. destroy infrastructure and verify GitHub OIDC, DNS, registry, database, backup
   and monitoring resources are gone or intentionally retained;
6. verify no state, logs or secrets remain beyond the approved retention category;
7. record resources removed and residual cost.
