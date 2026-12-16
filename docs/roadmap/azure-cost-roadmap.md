# Azure infrastructure and cost roadmap

**Price date:** 2026-12-16. All figures below are USD planning estimates, not quotes, commitments or approval to provision. Azure prices vary by region, agreement, currency, tier, usage, tax and date. Re-run the [Azure Pricing Calculator](https://azure.microsoft.com/pricing/calculator/) using the finally approved region, SKU, uptime, backup and traffic assumptions before AZ-02.

## Service roadmap

| Phase | Services / purpose | Local or low-cost alternative | Cost posture |
|---|---|---|---|
| A. Foundation/UI | No Azure services. Docker Compose for API/database; local Vite UI; GitHub Actions for checks. | Docker Desktop/compatible local runtime, local PostgreSQL. | **$0 Azure.** GitHub usage may count against plan minutes. |
| B–C. Core app | Local PostgreSQL/EF Core, API and web. Optional temporary isolated Azure test only after approval. | Compose, synthetic fixtures, local identity mock only for tests; provider integration needs an approved test tenant. | **$0 Azure** while local. Do not incur cloud cost simply to teach cloud concepts. |
| D. First web deployment | Azure Static Web Apps; Azure Container Apps for the .NET modular monolith; Azure Database for PostgreSQL Flexible Server; Azure Monitor/Log Analytics; Azure Container Registry as needed; Key Vault only if a secret cannot be avoided with managed identity. | Keep development local; deploy only a single approved shared test/staging environment, stop/delete non-production resources when not used. | Rough anchor below. PostgreSQL and any provisioned ancillary services can charge while idle. |
| Auth | Microsoft Entra External ID, if approved provider features and region satisfy Q10. | Local identity stubs for unit/E2E tests; provider test tenant for actual sign-in proof. | Microsoft states the core External ID offering is free for first 50,000 MAU; add-ons and associated services may cost extra. Validate current eligibility. |
| Realtime | Application-hosted SignalR in Container Apps; scale API based on measured concurrency. | Local API instances and browser clients. | Included in API compute baseline; networking, logging and scale-out add variable cost. No separate managed SignalR service is assumed. |
| AI | Microsoft Foundry model endpoint / approved model, AI evaluation and telemetry. | Local evaluation harness, mock provider, small sanitized prompt corpus. | Token/audio consumption; enforce per-user and monthly caps. Do not deploy a provisioned-throughput endpoint for MVP. |
| Speech | Azure Speech for transcription/synthesis after Q16/Q17 approval. | Browser/device speech capability only for local UX experiments if approved; mock adapter. | Free quota may cover small experiments; paid usage depends on model, feature and region. Verify calculator before enabling. |
| Computer vision | Blob/object storage only if images are approved; CPU FastAPI inference first; Azure ML/Foundry registry/training only after measured need. | Synthetic images, local OpenCV/PyTorch, CPU baseline. | Image storage/transactions/egress are volume-based. GPU training/inference is the material variable cost; do not retain captures by default. |
| CI/CD | GitHub Actions with OIDC to Azure. | GitHub-hosted free/plan minutes where available. | GitHub plan limits and runner usage are separate from Azure. Avoid self-hosted always-on runners for this scale. |

## Published rates and calculation examples

### Low-traffic online deployment anchor

Illustrative simple, always-active web/API/database scenario:

| Component | Assumption | Estimated monthly cost |
|---|---|---:|
| Container Apps | 1 vCPU / 2 GiB continuously active for 730 hours; subtract included monthly consumption grants (180,000 vCPU-seconds, 360,000 GiB-seconds, 2M requests); published consumption reference $0.000024/vCPU-second and $0.000003/GiB-second. | ~$73.44 |
| PostgreSQL Flexible Server compute | B1ms reference, 730 hours. | ~$12.41 |
| PostgreSQL storage | 32 GiB at ~$0.115/GiB-month. | ~$3.68 |
| Static Web Apps | Standard tier for one production application; Free tier is suitable for development but has no SLA. | ~$9.00 |
| **Illustrative subtotal** | `73.44 + 12.41 + 3.68 + 9.00`. | **~$98.53/month** |

This is a low-traffic **planning anchor**, not production sizing. It excludes logs beyond included allowance, egress, container registry, backups beyond assumed allowance, high availability, replicas, private networking, DNS, email, support, tax, currency, and idle/test environments. Container Apps may scale to zero for a low-use test deployment; an always-active API incurs the illustrative compute. PostgreSQL compute is not assumed to scale to zero. Confirm every rate/tier and availability in the calculator for the selected region.

For a part-time dev database running 176 hours/month, the rough compute is `12.41 × 176 / 730 = $2.99`; with 32 GiB storage retained for the whole month (`$3.68`), total is about **$6.67/month**. This assumes only compute is stopped and storage remains billable; validate server start/stop behavior and storage/backup charges.

### AI and speech consumption

| Scenario | Estimate | Caveats |
|---|---:|---|
| Foundry model reference, 1,000 turns at 2,000 input + 300 output tokens each | ~$6.40 using an illustrative GPT-4.1 Global reference of $2 / million input tokens and $8 / million output tokens. | The model is not approved/selected. This is arithmetic only; actual Foundry model, deployment type, region, cached tokens, tool schema/context, retries and current price change the result. |
| Foundry model reference, 10,000 turns at 4,000 input + 600 output tokens each | ~$128 on the same illustrative rates. | Tool calls and long conversation history can multiply input consumption. Set truncation, per-user limits and monthly kill switches. |
| Speech standard real-time transcription | F0 includes 5 audio hours/month, subject to eligibility/feature limits. | Paid audio price varies by speech feature/model/region. No exact paid price is approved here; calculate before rollout. |
| Speech transcription planning allowance | **Placeholder only:** if using an unverified $1 / billed audio-hour planning assumption, 10 hours/month with 5 F0 hours eligible would be about **$5/month** for the excess 5 hours. | This is not a Microsoft quote and is not independently verified as the current rate. Replace with the selected feature/region quote before any paid use. |
| Neural text-to-speech | F0 includes 500,000 characters/month as a planning reference. | Above-quota rate and voice/model eligibility must be verified; cache permitted reusable audio and avoid unnecessary synthesis. |
| Foundry agent platform | Platform discovery is free to explore; underlying models/tools/compute are metered. | Agent hosting and model execution are not assumed free. Instrument every call. |

### Computer vision and ML

| Scenario | Estimate | Caveats |
|---|---:|---|
| Local CPU model experiments | $0 Azure. | Appropriate for early learning and synthetic examples. |
| Azure ML NC4as T4 v3 reference | ~$383.98 for 730 hours; 20 training hours is `383.98 × 20 / 730 ≈ $10.52`. | SKU/region availability and exact billing increments need calculator confirmation; storage, endpoints, disks, networking and tax excluded. |
| Always-on GPU inference using same reference | ~$383.98/month compute before ancillary services. | Not a recommended starting point. Benchmark CPU/batch/scale-to-zero alternatives and use a production endpoint only after accuracy/latency approval. |

Model training frequency, dataset size, image storage/egress, evaluation jobs, registry and endpoint minimums remain unknown; no honest all-in ML monthly figure can be stated until Q17/Q18 requirements and a representative workload are approved.

## Free/low-cost controls

- Keep all early phases local. For the first cloud milestone, use one disposable non-production environment, one region and the smallest eligible SKU.
- Prefer Container Apps consumption with scale-to-zero for intermittently used API/test environments. Avoid dedicated environments, reserved capacity, GPU endpoints and HA until a measured need and explicit approval exist.
- Use Static Web Apps Free for development and upgrade only if production requirements need Standard features/SLA.
- Confirm Entra External ID core free-MAU eligibility; do not assume premium add-ons, custom mail delivery or provider features are free.
- Use local CPU for OpenCV/PyTorch learning; start with inference mock, then CPU service, then short GPU training jobs; delete GPU/endpoint resources promptly.
- Use synthetic/local image datasets until consent and retention decisions are approved. Do not retain camera uploads merely to enable future training.
- Bound token/audio/image payloads; cap request rate, context length, tool calls, output tokens, audio minutes and concurrent jobs. Log aggregate usage without prompt/audio/PII.
- Use lifecycle rules and short retention for temporary artifacts and logs. Review database backup retention and recovery needs before lowering retention.
- Reuse one environment only where data separation is safe; never share test/production identities, keys or databases.

## Budget alerts and cleanup

1. Before first apply, create a subscription/resource-group budget and notify at the approved **50%, 80% and 100%** thresholds (D142). Alerts notify; they do not automatically stop usage.
2. Use per-service quotas/limits for model tokens, speech hours, request rates, GPU hours and image storage in addition to subscription budgets.
3. Tag resources by `environment`, `owner`, `purpose`, `expiry` and `cost-center` (where applicable). Review actual-vs-estimate monthly and before every new service.
4. At the end of each experiment: stop/delete compute endpoints, GPU compute, temporary environments, unattached disks, test databases if not needed, snapshots, uploads and exports. Verify deletion in the portal/CLI and check Cost Management for delayed metering.
5. Keep database backups and security/audit logs only for their approved retention. Cost cleanup must not delete required recovery evidence or violate the approved retention policy.
6. Exercise restore in isolation; apply deletion/retention manifests to restored copies before exposing them. This is required by PRV-02/AZ-03.
7. Record estimate, SKU, region, actual billed usage and date in the cost log; revisit assumptions when usage or approved scope changes.

## Exclusions and open cost gates

- Final Azure region is undecided (East US 2 preferred vs East US); region impacts availability, identity, model, speech, GPU and data-residency costs.
- PostgreSQL tier/HA/backups, Container Apps minimum replicas, log retention/volume, networking, registry tier and egress need calculator verification.
- Provider price and lifecycle for invitations/messaging must be rechecked. Microsoft’s current [ACS retirement guidance](https://learn.microsoft.com/en-us/azure/communication-services/acs-retirement-and-breaking-changes-guide) says Azure Communication Services is retiring as a standalone offering on **2028-09-30** and recommends migrating existing Email workloads rather than onboarding new solutions (new resources may currently still be created, subject to change). Keep provider-neutral; do not onboard ACS Email for the new application without a newly approved exception and migration plan. This does not remove the approved invitation requirement.
- Entra External ID free MAU allowance does not prove that every required sign-in, email-code, linking, recovery and custom-delivery behavior is eligible. AUTH-01/Q10 must verify it.
- AI model prices are dynamic and model-specific. Current Microsoft pricing pages are indicative estimates, not actual quotes; the illustrative GPT-4.1 rates above are not an architecture selection.
- Production availability, support plan, private networking, compliance, data residency and incident response may materially increase costs beyond the anchor.

## Official pricing references

- [Azure Pricing Calculator](https://azure.microsoft.com/pricing/calculator/)
- [Azure Container Apps pricing](https://azure.microsoft.com/pricing/details/container-apps/)
- [Azure Database for PostgreSQL Flexible Server pricing](https://azure.microsoft.com/pricing/details/postgresql/flexible-server/)
- [Azure Static Web Apps pricing](https://azure.microsoft.com/pricing/details/app-service/static/)
- [Azure Monitor pricing](https://azure.microsoft.com/pricing/details/monitor/)
- [Microsoft Entra External ID pricing](https://learn.microsoft.com/en-us/entra/external-id/external-identities-pricing) and [External ID FAQ/free tier](https://learn.microsoft.com/en-us/entra/external-id/customers/faq-customers)
- [Microsoft Foundry pricing](https://azure.microsoft.com/pricing/details/microsoft-foundry/) and [Foundry Models pricing](https://azure.microsoft.com/pricing/details/ai-foundry-models/aoai/)
- [Azure Speech pricing](https://azure.microsoft.com/pricing/details/cognitive-services/speech-services/)
- [Azure Machine Learning pricing](https://azure.microsoft.com/pricing/details/machine-learning/)
- [Azure Communication Services retirement and breaking-changes guide](https://learn.microsoft.com/en-us/azure/communication-services/acs-retirement-and-breaking-changes-guide)

The Azure Monitor pricing page lists an initial 5 GB/month of ingestion without charge per billing account; confirm the current allowance, scope and applicable log plan for the subscription. Beyond that allowance, ingestion, retention, search and export costs depend on configuration and region.

## AZ-01 personal-use comparison

Keep the $98.53 continuously active scenario as a comparison. Evaluate a $15–$30 monthly target before any spending decision. This is an investigation range only.

| Monthly case | API use at 1 vCPU and 2 GiB | Database | Frontend | Illustrative subtotal |
|---|---|---|---|---:|
| Local | Docker Compose | Local | Local | $0 Azure |
| Intermittent | 40 active hours, zero replicas otherwise | $12.41 compute plus $3.68 storage | Eligible Free | $16.09 |
| Intermittent with Standard | Same 40 hours | Same | $9 | $25.09 |

Forty hours consume 144,000 vCPU-seconds and 288,000 GiB-seconds. Both fit the stated grants only if sufficient monthly subscription allowance remains. Assume requests remain within the grant. Check idle billing, persistent SignalR connections, cold starts, reconnection and NFR-06 latency against a warm replica. Compare East US 2 and East US. Include backup overage for 14-day retention, temporary restore capacity, registry, telemetry, identity, invitation email, storage, egress, networking and taxes before seeking approval. Keep log retention at D141 values.

At M4 deploy disposable staging only after approval. Tag expiry and verify alerts before traffic. At M9 review actual usage and recovery evidence. Remove temporary restore resources after verification and record any remaining charges.

