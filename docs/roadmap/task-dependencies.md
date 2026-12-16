# Task dependencies

The arrows below point from prerequisite to dependent task. A missing edge means the tasks may be scheduled independently unless the backlog card explicitly states an approval gate or integration point. Phase/milestone labels are in [implementation roadmap](implementation-roadmap.md) and [milestones](milestones.md).

## Dependency diagram

```mermaid
flowchart LR
  FND01["FND-01 boundaries"] --> FND02["FND-02 local dev"]
  FND01 --> FND03["FND-03 quality gates"]
  FND01 --> FND04["FND-04 IaC guardrails"]
  FND03 --> FND04
  FND01 --> UX01["UX-01 design system"]
  FND01 --> UX02
  UX01 --> UX02["UX-02 app shell"]
  UX01 --> UX03
  UX02 --> UX03["UX-03 financial forms"]

  FND01 --> DB01["DB-01 schema"]
  FND01 --> API01["API-01 API contracts"]
  FND03 --> API01
  API01 --> AUTH01["AUTH-01 identity proof"]
  DB01 --> AUTH02["AUTH-02 group auth"]
  API01 --> AUTH02
  AUTH01 --> AUTH02
  AUTH01 --> AUTH03["AUTH-03 invitations"]
  AUTH02 --> AUTH03
  API01 --> AUTH03
  DB01 --> GRP01["GRP-01 group settings"]
  API01 --> GRP01
  AUTH02 --> GRP01
  UX02 --> GRP01
  GRP01 --> GAME01["GAME-01 immediate games"]
  DB01 --> GAME01
  API01 --> GAME01
  AUTH02 --> GAME01
  GAME01 --> REAL01["REAL-01 realtime"]
  DB01 --> REAL01
  API01 --> REAL01
  AUTH02 --> REAL01

  GAME01 --> LED01["LED-01 buy-ins"]
  DB01 --> LED01
  API01 --> LED01
  AUTH02 --> LED01
  LED01 --> LED02["LED-02 returns"]
  LED01 --> LED03["LED-03 reversals"]
  LED02 --> LED03
  PART01 --> LED03
  GAME01 --> EXP01["EXP-01 expense record"]
  DB01 --> EXP01
  API01 --> EXP01
  AUTH02 --> EXP01
  EXP01 --> EXP02["EXP-02 distribution"]
  PART01 --> EXP02
  GAME01 --> PART01["PART-01 participant lifecycle"]
  LED01 --> PART01
  EXP01 --> PART01
  LED01 --> ADJ01["ADJ-01 manual adjustment"]
  PART01 --> ADJ01
  GAME01 --> ADJ01
  ADJ01 --> ADJ02["ADJ-02 Auto Adjust"]
  LED01 --> ADJ02
  ADJ01 --> ADJ03["ADJ-03 reversal"]
  ADJ02 --> ADJ03
  SET05 --> ADJ03

  LED02 --> SET01["SET-01 custom instructions"]
  LED01 --> SET01
  EXP02 --> SET01
  ADJ01 --> SET01
  SET01 --> SET02["SET-02 exact optimizer"]
  EXP02 --> SET02
  ADJ01 --> SET02
  SET02 --> SET03["SET-03 large-group heuristic"]
  GAME01 --> SET03
  SET01 --> SET04["SET-04 mode orchestration"]
  SET02 --> SET04
  SET03 --> SET04
  SET04 --> SET05["SET-05 reviewed finalization"]
  REAL01 --> SET05
  AUTH02 --> SET05
  GAME01 --> HIST01["HIST-01 history lifecycle"]
  LED03 --> HIST01
  SET05 --> HIST01
  AUTH02 --> SHR01["SHR-01 manual sharing"]
  SET05 --> SHR01
  REP01 --> SHR01
  ADJ01 --> REP01
  ADJ02 --> REP01
  ADJ03 --> REP01["REP-01 result reporting"]
  HIST01 --> REP01
  REP01 --> REP02["REP-02 statistics"]
  HIST01 --> REP02
  GRP01 --> REP02
  PRV01 --> HIST01["HIST-01 history lifecycle"]
  AUTH02 --> PRV01
  AUTH02 --> PRV01["PRV-01 data requests"]
  PRV01 --> PRV02["PRV-02 retention/restore"]
  DB01 --> PRV02

  LED01 --> TST01["TST-01 simulation regressions"]
  LED02 --> TST01
  LED03 --> TST01
  EXP02 --> TST01
  EXP01 --> TST01
  PART01 --> TST01
  ADJ03 --> TST01
  ADJ01 --> TST01
  ADJ02 --> TST01
  SET01 --> TST01
  SET02 --> TST01
  SET03 --> TST01
  SET04 --> TST01
  SET05 --> TST01
  REP01 --> TST01
  SET02 --> TST02["TST-02 optimizer oracle"]
  SET03 --> TST02
  AUTH02 --> TST03["TST-03 security/E2E"]
  AUTH03 --> TST03
  SHR01 --> TST03
  PRV01 --> TST03
  SET05 --> TST03
  UX01 --> TST03

  FND03 --> CI01["CI-01 secure pipeline"]
  API01 --> CI01
  FND04 --> AZ02["AZ-02 first deployment"]
  AZ01["AZ-01 cost/provider gate"] --> AZ02
  CI01 --> AZ02
  TST03 --> AZ02
  AZ02 --> AZ03["AZ-03 operations/recovery"]
  AZ02 --> PRV02
  PRV02 --> AZ03

  API01 --> MOB01["MOB-01 Expo foundation"]
  AUTH01 --> MOB01
  AUTH02 --> MOB01
  UX01 --> MOB01
  MOB01 --> MOB02["MOB-02 Android"]
  MOB01 --> MOB03
  GAME01 --> MOB02
  LED01 --> MOB02
  LED02 --> MOB02
  EXP01 --> MOB02
  EXP02 --> MOB02
  SET05 --> MOB02
  REAL01 --> MOB02
  MOB02 --> MOB03["MOB-03 iOS"]
  MOB02 --> OFF01["OFF-01 offline decision"]
  OFF01 --> OFF02["OFF-02 offline sync"]
  MOB02 --> OFF02
  MOB03 --> OFF02
  REAL01 --> OFF02
  SET05 --> OFF02

  API01 --> AI01["AI-01 eval/read-only"]
  AUTH02 --> AI01
  REP01 --> AI01
  AI01 --> AI02["AI-02 function calling"]
  API01 --> AI02
  SET05 --> AI02
  AUTH02 --> AI02
  AI02 --> AI03["AI-03 orchestration"]
  SET05 --> AI03
  REAL01 --> AI03
  AI01 --> AI04["AI-04 speech"]
  AI02 --> AI04
  AUTH02 --> AI04
  UX03 --> AI04
  AI03 --> AI05["AI-05 realtime conversation"]
  AI04 --> AI05
  REAL01 --> AI05

  MOB02 --> CV01["CV-01 capture/consent"]
  MOB03 --> CV01
  CV01 --> CV02["CV-02 inference contract"]
  API01 --> CV02
  MOB02 --> CV02
  MOB03 --> CV02
  CV02 --> ML01["ML-01 training pipeline"]
  CV01 --> ML01
  ML01 --> ML02["ML-02 model operations"]
  CV02 --> ML02
  AZ02 --> ML02
  AZ03 --> ML02
  AZ01 --> MSG01["MSG-01 provider decision"]
  M0["MVP milestone"] --> FUT01["FUT-01 future scope gate"]
  TST03 --> PROD01["PROD-01 security/privacy"]
  AZ03 --> PROD01
  PRV01 --> PROD01
  PRV02 --> PROD01
  AZ03 --> PROD02["PROD-02 capacity/recovery"]
  AZ02 --> PROD02
  TST01 --> PROD02
  TST03 --> PROD02
  REAL01 --> PROD02
  PROD01 --> PROD03["PROD-03 release readiness"]
  PROD02 --> PROD03
  TST01 --> PROD03
  TST02 --> PROD03
  TST03 --> PROD03
  AZ03 --> PROD03
```

`M0` is the completed functional MVP milestone, not a backlog task. Approval-only nodes (Q14–Q18, provider/region/tier and budget) are gates described on the dependent cards; they are not silently resolved by a dependency edge.

## Dependency register

| Task | Required predecessors | Notes |
|---|---|---|
| FND-01 | — | Establish conventions first. |
| FND-02 | FND-01 | Local workflow. |
| FND-03 | FND-01 | CI/local parity. |
| FND-04 | FND-01, FND-03 | IaC guardrails; no apply. |
| UX-01 | FND-01 | Design tokens. |
| UX-02 | UX-01 | Responsive prototype. |
| UX-03 | UX-01, UX-02 | Financial form patterns. |
| DB-01 | FND-01 | Schema/migrations; split by entity slice. |
| API-01 | FND-01, FND-03 | API and generated contract. |
| AUTH-01 | API-01 | Provider proof; Q10/identity feature validation. |
| AUTH-02 | DB-01, API-01, AUTH-01 | Authorization before protected feature endpoints. |
| AUTH-03 | AUTH-01, AUTH-02, API-01 | Invitation/claim and provider lifecycle review. |
| GRP-01 | DB-01, API-01, AUTH-02, UX-02 | Settings and group management. |
| GAME-01 | DB-01, API-01, AUTH-02, GRP-01 | Immediate game/roster lifecycle. |
| REAL-01 | API-01, AUTH-02, DB-01, GAME-01 | SignalR authorization and resync. |
| LED-01 | DB-01, API-01, AUTH-02, GAME-01 | Buy-ins and points. |
| LED-02 | LED-01 | Exact return conversion. |
| LED-03 | LED-01, LED-02, PART-01 | Reversible transaction types. |
| EXP-01 | DB-01, API-01, AUTH-02, GAME-01 | Expense record and payer. |
| EXP-02 | EXP-01, PART-01 | Distribution and remainder. |
| PART-01 | GAME-01, LED-01, EXP-01 | Participant transitions. |
| ADJ-01 | GAME-01, LED-01, PART-01 | Manual adjustment. |
| ADJ-02 | ADJ-01, LED-01 | Proportional preview. |
| ADJ-03 | ADJ-01, ADJ-02, SET-05 | Reversal and stale settlement invalidation. |
| SET-01 | LED-01, LED-02, EXP-02, ADJ-01 | Custom instruction model/validator. |
| SET-02 | SET-01, EXP-02, ADJ-01 | Exact optimizer up to 12. |
| SET-03 | SET-02, GAME-01 | Deterministic heuristic at 13+. |
| SET-04 | SET-01, SET-02, SET-03 | Custom/automatic/hybrid orchestration. |
| SET-05 | SET-04, REAL-01, AUTH-02 | Version-bound user confirmation. |
| HIST-01 | GAME-01, LED-03, SET-05, PRV-01 | Game lifecycle and deletion integration. |
| REP-01 | ADJ-01, ADJ-02, ADJ-03, HIST-01 | Original/corrected results. |
| REP-02 | REP-01, HIST-01, GRP-01 | Historical statistics. |
| SHR-01 | SET-05, AUTH-02, REP-01 | User-initiated, privacy-aware sharing. |
| PRV-01 | AUTH-02 | Data requests; integrate with history before release. |
| PRV-02 | DB-01, PRV-01, AZ-02 | Retention and deletion replay after restore. |
| TST-01 | LED-01/02/03, EXP-01/02, PART-01, ADJ-01/02/03, SET-01/02/03/04/05, REP-01 | Port simulations incrementally; full release gate. |
| TST-02 | SET-02, SET-03 | Exhaustive oracle and boundary tests. |
| TST-03 | AUTH-02/03, SHR-01, PRV-01, SET-05, UX-01 | Security, privacy, accessibility and E2E matrix. |
| AZ-01 | — | Independent pricing/provider/region research; no provisioning. |
| CI-01 | FND-03, API-01 | Secure pipeline design and implementation. |
| AZ-02 | AZ-01, FND-04, CI-01, TST-03 | Explicit approval required before provisioning. |
| AZ-03 | AZ-02, PRV-02 | Monitoring, backup, recovery and retention. |
| MOB-01 | API-01, AUTH-01/02, UX-01 | Native app foundation. |
| MOB-02 | MOB-01, GAME-01, LED-01/02, EXP-01/02, SET-05, REAL-01 | Android before iOS. |
| MOB-03 | MOB-01, MOB-02 | iOS follows Android parity. |
| OFF-01 | MOB-02 | Q14 approval gate; design only. |
| OFF-02 | OFF-01, MOB-02/03, REAL-01, SET-05 | No offline financial finalization. |
| AI-01 | API-01, AUTH-02, REP-01 | Evaluation and read-only path. |
| AI-02 | AI-01, SET-05, AUTH-02, API-01 | Typed tools and explicit confirmation. |
| AI-03 | AI-02, SET-05, REAL-01 | Bounded orchestration. |
| AI-04 | AI-01/02, UX-03, AUTH-02 | Voice interface; Q16/Q17 gates. |
| AI-05 | AI-03/04, REAL-01 | Real-time provider/retention/cost gate. |
| CV-01 | MOB-02/03 | Capture consent and data policy. |
| CV-02 | CV-01, API-01, MOB-02/03 | Inference contract and safe fallback. |
| ML-01 | CV-01/02 | Training only on approved consented data. |
| ML-02 | ML-01, CV-02, AZ-02/03 | Registry, deployment, monitoring and rollback. |
| MSG-01 | AZ-01 | Q15/provider lifecycle; deferred. |
| FUT-01 | M0 | Q18/public/scheduling/template scope decision. |
| PROD-01 | TST-03, AZ-03, PRV-01/02 | Security/privacy release gate. |
| PROD-02 | AZ-02/03, TST-01/03, REAL-01 | Capacity and recovery evidence. |
| PROD-03 | PROD-01/02, TST-01/02/03, AZ-03 | Final release approval/demo. |

## Critical-chain notes

- `DB-01 → AUTH-02 → GRP-01 → GAME-01` is the first protected product vertical slice.
- `GAME-01 → ledger/expense/participant lifecycle → settlement → history/reporting` is the financial core; settlement work cannot substitute for approved simulations.
- `SET-02` and `SET-03` are independent algorithm branches after their shared inputs, but both are required by `SET-04`.
- `AZ-01` is independent research. `AZ-02` is blocked until cost/region/provider/security decisions are approved and deployment gates pass.
- `PRV-02` requires an environment to prove restore behavior; retention behavior and deletion semantics can be implemented locally before cloud testing.
- Later work is strictly gated: `OFF-01` by Q14, AI/speech by Q16–Q17, CV/ML by consent/threshold decisions and Q17–Q18, messaging by Q15, expansion by Q18.

