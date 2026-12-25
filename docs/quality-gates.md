# Repository quality gates

FND-03 established checks for repository documentation and local Compose
configuration. The repository now also contains the .NET API, React web
foundation and PostgreSQL persistence; each owning task records its focused
local checks below.

## Run locally

Prerequisites: Git, Python 3.9 or later and Docker Compose. From the repository root,
run each command and stop if it fails:

```powershell
python -m unittest discover -s tools/tests -p "test_*.py"
python tools/check_docs.py
docker compose --env-file .env.example config --quiet
```

On systems where Python 3 is named `python3`, replace `python` with `python3`.
These commands do not start containers or require `.env.local`; the Compose check
uses the synthetic example. Environment variables already set in the shell can
override `.env.example`.

FND-04 also provides a plan-only infrastructure check:

```powershell
python tools/check_iac.py
docker run --rm -v "${PWD}:/workspace" -w /workspace hashicorp/terraform:1.13.5 fmt -check -recursive infra/terraform
docker run --rm -v "${PWD}:/workspace" -w /workspace hashicorp/terraform:1.13.5 -chdir=infra/terraform init -backend=false
docker run --rm -v "${PWD}:/workspace" -w /workspace hashicorp/terraform:1.13.5 -chdir=infra/terraform validate
docker run --rm -v "${PWD}:/workspace" -w /workspace hashicorp/terraform:1.13.5 -chdir=infra/terraform plan -input=false -refresh=false -lock=false
```

These commands validate the providerless FND-04 fixture only. They do not
authenticate to Azure, create state, apply changes or provision resources. The
approved [infrastructure runbook](infrastructure-runbook.md) defines future
environment, state, OIDC, plan, drift and cleanup procedures.

The documentation check lists Git-tracked and unignored new Markdown files. Its link
inventory is built from Git-tracked files and unignored untracked files, not arbitrary
files present on the host. A link target must be in that inventory and remain inside
the repository; `..` references are allowed when they stay within its boundary.
Ignored files and host-only files are not valid targets. A new untracked target can
pass locally, so include it in the change; CI will reject a target absent from the
checkout.

The checker skips links inside fenced code blocks and matched inline code spans. It
checks UTF-8 readability and closed fenced blocks, but does not validate anchors,
external URLs, multi-line inline code spans, or every Markdown syntax variation.
Tests cover missing links, inline examples, repository-boundary paths, unavailable
targets and fences. The Compose command validates configuration, not PostgreSQL
health or persistence; see [local development](local-development.md) for runtime checks.

## CI and merge protection

The [Repository quality workflow](../.github/workflows/quality.yml) runs the same
three checks on pull requests and pushes to `main`. It uses read-only repository
permissions and does not deploy or use application secrets. The job reports the
`Repository quality` check.

The separate [Infrastructure plan-only guardrails workflow](../.github/workflows/infrastructure.yml)
runs the static infrastructure guardrail checker and the providerless Terraform
format, init, validate and plan sequence. It uses read-only repository permissions
and contains no apply or destroy command.

A workflow does **not** make a check required. After the workflow has run on a
branch, a repository administrator must separately configure branch protection or
a ruleset for `main` to require the `Repository quality` status check, with bypass
privileges constrained as appropriate. The active ruleset `Require Repository
quality on main` requires this exact check with strict status checks and no bypass
actors.

To prove the gate, use an approved test pull request with a deliberately broken
local Markdown link. Verify the check fails and GitHub blocks the merge for a user
without bypass privileges. Fix the link, verify the check passes and record both
results. The FND-03 review record documents the hosted failure, blocked PR, repaired
link, passing check and resulting merge eligibility. Do not merge a broken change.

## Troubleshooting

- For a missing Markdown target, resolve the path relative to the Markdown file;
  include the target in the change if it is new.
- For an unclosed fence, match the opening backtick or tilde marker and length.
- For a Compose validation error, check the example values and Compose version
  without printing real environment files or credentials.
- If CI does not appear or block a merge, inspect the workflow run and the applicable
  branch rules, including bypass permissions. A locally passing command is not
  evidence of a required GitHub check.

## Future project checks

New application projects and features must introduce their actual formatter, lint,
type/build and unit-test commands as applicable. Run those same commands locally
and in CI, keeping failures visible. Integration, accessibility and security tests
belong to the tasks and milestone gates that implement those capabilities.

## UX-01 web design-system checks

The React project under [web](../web) introduces:

```powershell
cd web
npm install
npm run typecheck
npm run lint
npm run test
npm run build
npx playwright install chromium
npm run test:e2e
```

Vitest covers component rendering and keyboard/dialog behavior. Playwright
covers desktop and phone viewport smoke plus axe accessibility violations.
These commands prove the design-system foundation only; they do not prove a
live API or the later UX-02 prototype.

The .NET API currently uses these local/CI commands:

```powershell
dotnet restore backend/Poker.slnx
dotnet format backend/Poker.slnx --verify-no-changes
dotnet build backend/Poker.slnx --configuration Release --no-restore
dotnet test backend/Poker.slnx --configuration Release --no-build
docker compose --env-file .env.example config --quiet
```

The MNY-01 synthetic DTO interoperability tests also require Node.js on `PATH`;
they pass .NET-produced JSON through JavaScript without a production DTO.

API contract tests use in-process ASP.NET Core hosting. AUTH-02 also adds
PostgreSQL-backed group authorization tests using disposable databases and
synthetic identities; provide a local PostgreSQL connection through
`POKER_TEST_DATABASE` or the local Compose service. Its API end-to-end test uses
a synthetic JWT signing key to verify token signature, issuer, audience and
lifetime checks through the real bearer middleware. It does not prove external
provider metadata/JWKS retrieval, token issuance or hosted identity behavior.
The exported OpenAPI document and generated TypeScript contract are transport
contracts only, not authority over server validation or authorization.

DB-01 also runs real PostgreSQL integration tests:

```powershell
docker compose --env-file .env.example up -d postgres
dotnet test backend/Poker.slnx --configuration Release --no-build
dotnet tool run dotnet-ef migrations script 0 Db01InitialBaseline `
  --project backend/src/Poker.Infrastructure/Poker.Infrastructure.csproj `
  --startup-project backend/src/Poker.Api/Poker.Api.csproj `
  --context PokerDbContext `
  --idempotent
```

Set `POKER_TEST_DATABASE` to a synthetic disposable PostgreSQL database or use
the local Compose credentials. Tests create and remove their own database names;
they must not run against real player or production data.
