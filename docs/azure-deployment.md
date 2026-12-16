# Azure deployment design

## Status

D140–D142 approve the MVP direction. No resources exist. Validate provider support, locations, region, costs and recovery before release.

## MVP and later adapters

```mermaid
flowchart TB
  Internet[Users]
  Front[Azure Static Web Apps]
  Edge[Optional edge protection / API gateway]
  API[Azure Container Apps<br/>.NET API]
  CV[Container Apps / managed inference<br/>FastAPI vision]
  DB[(Azure Database for PostgreSQL<br/>Flexible Server)]
  Realtime[SignalR in API]
  Foundry[Microsoft Foundry]
  Speech[Azure Speech]
  Storage[Private Blob Storage<br/>consented training only]
  Registry[Container Registry]
  Vault[Key Vault]
  Monitor[Azure Monitor<br/>Application Insights / Log Analytics]
  Actions[GitHub Actions OIDC]
  TF[Terraform]

  Internet --> Front --> Edge --> API
  API --- Realtime
  API --> DB
  API --> CV
  API --> Foundry
  API --> Speech
  CV -. explicit consent only .-> Storage
  Actions --> Registry
  Actions --> TF
  Registry --> API
  Registry --> CV
  TF -. provisions .-> API
  TF -. provisions .-> CV
  TF -. provisions .-> DB
  API --> Vault
  CV --> Vault
  API --> Monitor
  CV --> Monitor
  DB --> Monitor
```

AI, speech, vision, training storage and model registry are later candidates. Edge services are optional. Keep SignalR in the API initially.

## Environment and network model

- Start with local Docker Compose. Avoid permanent cloud development and test resources initially. Isolate production credentials and data.
- Use private endpoints/VNet integration for databases and sensitive service-to-service traffic where supported and justified.
- Keep public ingress limited to required app/API endpoints; apply TLS, WAF/rate limits as required by threat model.
- Use managed identities for service access. Store unavoidable external secrets in Key Vault; never place them in Terraform state outputs, repo variables, or images.
- Define region and data residency before storing personal/contact data, audio metadata, or consented images.

## Infrastructure as code and delivery

- Organize Terraform into reviewed modules and environment composition; pin provider versions and use remote state with locking/access controls.
- Separate plan and apply. The application owner controls production release through protected approval.
- Use GitHub Actions OIDC federation instead of long-lived Azure credentials.
- Build/test/scan containers; publish immutable image digests to Azure Container Registry.
- Run database migrations as a controlled release step with backup/rollback strategy; never run destructive migration implicitly on every app start.
- Deploy API/CV separately and support health checks, staged rollout, and rollback.
- Use least-privileged workflow permissions and protected branches/environments.

## Operations

- Monitor availability, request/error rates, dependency latency, database health, realtime delivery, inference latency, model quality, and AI/provider failures.
- Define alert ownership, severity, dashboards, runbooks, and cost budgets.
- Keep PostgreSQL backups for 14 days. Drill restore and reapply deletions before reopening access. Verify 15-minute RPO and four-hour RTO against recovery evidence.
- Add retention and deletion automation for consented media and logs.
- Estimate costs for baseline and peak workloads before selecting hosting tiers, GPU, Speech, Foundry, or realtime service.

## Incremental deployment under D067–D068

The diagram covers the eventual system. Start locally, then deploy approved increments at major milestones using Terraform and GitHub Actions. Evaluate free tiers and on-demand capacity. Measure idle compute, database, monitoring, identity, invitation email and network usage separately. Estimate a budget from actual consumption before expanding. Use controlled Application Insights ingestion and the [D141 schedule](security-design.md). Alert at 50%, 80% and 100% of the approved budget. Obtain separate approval before paid provisioning.

Compare East US 2 (preferred) and East US for API and database in one region. Check static delivery, identity, monitoring and backup locations separately. Evaluate the smallest suitable burstable PostgreSQL Flexible Server tier. Verify email codes, Google and Microsoft with Entra External ID before selection. Include invitation email. Require restore and rollback evidence before hosted release. Exclude paid settlement messaging, AI, speech, image storage and inference until their milestones. Compare provider support for WhatsApp group destinations before committing to automation.

See the [decision register](decision-register.md) and [remaining decisions](open-questions.md).
