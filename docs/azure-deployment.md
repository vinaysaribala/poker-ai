# Azure deployment design

## Status

Conceptual proposal only. No Azure resource has been provisioned and no Terraform has been applied. Validate region, budget, identity, data residency, service availability, and operational ownership before implementation.

## Candidate topology

```mermaid
flowchart TB
  Internet[Users]
  Front[Static web hosting / CDN]
  Edge[Optional edge protection / API gateway]
  API[Container Apps or App Service<br/>.NET API]
  CV[Container Apps / managed inference<br/>FastAPI vision]
  DB[(Azure Database for PostgreSQL<br/>Flexible Server)]
  Realtime[Azure SignalR Service<br/>or hosted SignalR]
  Foundry[Microsoft Foundry]
  Speech[Azure Speech]
  Storage[Private Blob Storage<br/>consented training only]
  Registry[Container Registry]
  Vault[Key Vault]
  Monitor[Azure Monitor<br/>Application Insights / Log Analytics]
  Actions[GitHub Actions OIDC]
  TF[Terraform]

  Internet --> Front --> Edge --> API
  Edge --> Realtime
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

Candidate services are not a commitment. Choose the simplest managed options that meet requirements; the API may host SignalR initially before a managed realtime service is justified. Evaluate Azure Machine Learning/managed model registry only when the custom training workflow needs it.

## Environment and network model

- Separate development, test/staging, and production subscriptions/resource groups according to budget and governance.
- Use private endpoints/VNet integration for databases and sensitive service-to-service traffic where supported and justified.
- Keep public ingress limited to required app/API endpoints; apply TLS, WAF/rate limits as required by threat model.
- Use managed identities for service access. Store unavoidable external secrets in Key Vault; never place them in Terraform state outputs, repo variables, or images.
- Define region and data residency before storing personal/contact data, audio metadata, or consented images.

## Infrastructure as code and delivery

- Organize Terraform into reviewed modules and environment composition; pin provider versions and use remote state with locking/access controls.
- Separate plan and apply. Production apply requires protected environment approval.
- Use GitHub Actions OIDC federation instead of long-lived Azure credentials.
- Build/test/scan containers; publish immutable image digests to Azure Container Registry.
- Run database migrations as a controlled release step with backup/rollback strategy; never run destructive migration implicitly on every app start.
- Deploy API/CV separately and support health checks, staged rollout, and rollback.
- Use least-privileged workflow permissions and protected branches/environments.

## Operations

- Monitor availability, request/error rates, dependency latency, database health, realtime delivery, inference latency, model quality, and AI/provider failures.
- Define alert ownership, severity, dashboards, runbooks, and cost budgets.
- Back up PostgreSQL and regularly test restore; document RPO/RTO before production.
- Add retention and deletion automation for consented media and logs.
- Estimate costs for baseline and peak workloads before selecting hosting tiers, GPU, Speech, Foundry, or realtime service.

## Incremental deployment under D067–D068

The diagram covers the eventual system. Start locally, then deploy approved increments at major milestones using Terraform and GitHub Actions. Evaluate free tiers and on-demand capacity. Measure idle compute, database, monitoring, identity, invitation email and network usage separately. Estimate a budget from actual consumption before expanding. No specific service tier or provider is approved.

For MVP evaluate one web/API deployment with hosted SignalR, PostgreSQL, identity integration for D073, email invitations and monitoring. Require restore and rollback evidence before hosted release. Exclude paid settlement messaging, AI, speech, image storage and inference until their milestones. Compare provider support for WhatsApp group destinations before committing to automation.

See the [decision register](decision-register.md) and [remaining decisions](open-questions.md).
