# Task dependencies

The arrows below point from prerequisite to dependent task. A missing edge means the tasks may be scheduled independently unless the backlog card explicitly states an approval gate or integration point. Phase/milestone labels are in [implementation roadmap](implementation-roadmap.md) and [milestones](milestones.md).

## Dependency diagram

The diagram shows milestone gates. The register lists every direct task dependency in a valid execution order. IDs identify deliverables, not dates.

```mermaid
flowchart LR
  M0[Local foundation M0] --> M2[Online core M2]
  M1[Prototype M1] --> M2
  M2 --> M3[Local MVP M3]
  M3 --> M4[Authorized staging M4]
  AZ[AZ-01 cost and provider approval] --> M4
  M4 --> M9[Hosted release M9]
  M9 --> Later[Separately approved later features]
```

M1 design can start after FND-01. M2 exit requires M0 and M1 evidence. Start AZ-01 research early. Budget, provider and provisioning approvals remain external gates. See [milestones](milestones.md).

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
| DB-01 | FND-02 | Schema/migrations; split by entity slice. |
| API-01 | FND-01, FND-03 | API and generated contract. |
| AUTH-01 | API-01 | Provider proof; Q10/identity feature validation. |
| AUTH-02 | DB-01, API-01, AUTH-01 | Role and membership policy before protected endpoints. |
| GRP-01 | DB-01, API-01, AUTH-02, UX-02 | Settings and group management. |
| GAME-01 | DB-01, API-01, AUTH-02, GRP-01 | Immediate game/roster lifecycle. |
| REAL-01 | API-01, AUTH-02, DB-01, GAME-01 | SignalR authorization and resync. |
| AZ-01 | — | Independent pricing/provider/region research; no provisioning. |
| CI-01 | FND-03, API-01 | Secure pipeline design and implementation. |
| AUTH-06 | AUTH-02, GRP-01 | Review simplified claims and read-only game access. |
| AUTH-07 | AUTH-02, GRP-01, GAME-01, REAL-01, AUTH-06 | Local D148 runtime; integrate the existing AUTH-03 local slice without requiring its production-provider completion. |
| AUTH-04 | AUTH-02, GRP-01, AUTH-06 | Prove recovery and ownership controls. |
| TXN-01 | DB-01, API-01, GAME-01, REAL-01, AUTH-02 | Establish the financial command transaction. |
| MNY-01 | DB-01, API-01 | Allocate exact balances in minor units. |
| AUTH-03 | AUTH-01, AUTH-02, GRP-01 | Invitation/claim and provider lifecycle review. |
| LED-01 | TXN-01, MNY-01 component-ready, UX-03 | Buy-ins and points. |
| LED-02 | LED-01 component-ready | Exact return conversion. |
| EXP-01 | TXN-01, MNY-01 component-ready, UX-03 | Expense record and payer. |
| PART-01 | GAME-01, LED-02 component-ready, EXP-01 component-ready | Transition and reversal plan only. REC-01 applies it. LED-02 T10 and EXP-01 T11/T14 remain required for their respective final acceptance. |
| ADJ-01 | LED-02 component-ready, PART-01 component-ready | Manual adjustment. |
| ADJ-02 | ADJ-01 manual component-ready, LED-01 | Proportional preview; the ADJ-01 manual gate passed independent revalidation with caveats. |
| ADJ-03 | ADJ-01 adjustment component-ready, ADJ-02 preview component-ready | Domain reversal and version invalidation. Verify downstream in M3. |
| AUTH-05 | AUTH-03, GRP-01, REAL-01 | Resolve disputed profile claims. |
| PRV-03 | AUTH-04, AUTH-05, REAL-01, GAME-01 | Delete accounts and archive ownerless groups. |
| LED-03 | LED-01 component-ready, LED-02 component-ready, PART-01 component-ready | Reversible transaction types. |
| UX-04 | UX-02, UX-03, GAME-01, REAL-01 | Immediate-game tabs complete locally. No change to financial task gates. |
| EXP-02 | EXP-01 component-ready, PART-01 component-ready | Distribution and remainder; both component gates passed independent review. |
| SET-01 | LED-01, LED-02 component-ready, EXP-02, ADJ-01 | Custom instruction model/validator. |
| SET-02 | SET-01, EXP-02, ADJ-01 | Exact solver with D145 consolidated pair tie-break. |
| SET-03 | SET-01, GAME-01 | Deterministic heuristic at 13+. |
| SET-04 | SET-01, SET-02, SET-03 | Custom/automatic/hybrid orchestration. |
| TST-02 | SET-02, SET-03 | Exhaustive oracle and boundary tests. |
| REC-01 | LED-03, EXP-02, ADJ-03 component-ready, PART-01 component-ready, SET-04, MNY-01 component-ready | Integrate participation, reversals and reconciliation. |
| SET-05 | SET-04, REAL-01, AUTH-02, REC-01 | Version-bound user confirmation. |
| HIST-01 | GAME-01, LED-03, SET-05 | Game lifecycle and deletion integration. |
| REP-01 | ADJ-01, ADJ-02, ADJ-03 component-ready, HIST-01 | Original/corrected results. |
| REP-02 | REP-01, HIST-01, GRP-01 | Historical statistics. |
| SHR-01 | SET-05, AUTH-02, REP-01 | User-initiated, privacy-aware sharing. |
| PRV-01 | AUTH-02, REP-02, PRV-03 | Personal CSV and accountless requests. |
| PRV-04 | AUTH-02, PRV-01 | Limit exceptional support access. |
| PRV-02 | PRV-01, DB-01, PRV-04 | Local retention and isolated PostgreSQL restore. |
| TST-01 | LED-01, LED-02, LED-03, EXP-01, EXP-02, PART-01, ADJ-01, ADJ-02, ADJ-03, SET-01, SET-02, SET-03, SET-04, SET-05, REP-01, REP-02, SHR-01, PRV-02, AUTH-05 | All local scenarios including both reporting bases. |
| TST-03 | AUTH-02, AUTH-03, SHR-01, PRV-01, SET-05, UX-01, PRV-02, AUTH-05, REAL-01 | Security, privacy, accessibility and E2E matrix. |
| AZ-02 | AZ-01, FND-04, CI-01, TST-03, TST-01, TST-02 | Explicit approval required before provisioning. |
| PRV-05 | AZ-02, PRV-02 | Prove hosted deletion replay. |
| AZ-03 | AZ-02, PRV-05 | Monitoring, backup, recovery and retention. |
| PROD-01 | TST-03, AZ-03, PRV-01, PRV-02 | Security/privacy release gate. |
| PROD-02 | AZ-02, AZ-03, TST-01, TST-03, REAL-01 | Capacity and recovery evidence. |
| PROD-03 | PROD-01, PROD-02, TST-01, TST-02, TST-03, AZ-03, REP-02 | Final release approval/demo. |
| MOB-01 | API-01, AUTH-01, AUTH-02, UX-01, PROD-03 | Native app foundation. |
| MOB-02 | MOB-01, GAME-01, LED-01, LED-02, EXP-01, EXP-02, SET-05, REAL-01 | Android before iOS. |
| MOB-03 | MOB-01, MOB-02 | iOS follows Android parity. |
| OFF-01 | MOB-02 | Q14 approval gate; design only. |
| OFF-02 | OFF-01, MOB-02, MOB-03, REAL-01, SET-05 | No offline financial finalization. |
| AI-01 | API-01, AUTH-02, REP-01, PROD-03 | Evaluation and read-only path. |
| AI-02 | AI-01, SET-05, AUTH-02, API-01 | Typed tools and explicit confirmation. |
| AI-03 | AI-02, SET-05, REAL-01 | Bounded orchestration. |
| AI-04 | AI-01, AI-02, UX-03, AUTH-02 | Voice interface; Q16/Q17 gates. |
| AI-05 | AI-03, AI-04, REAL-01 | Real-time provider/retention/cost gate. |
| CV-01 | MOB-02, MOB-03 | Capture consent and data policy. |
| CV-02 | CV-01, API-01, MOB-02, MOB-03 | Inference contract and safe fallback. |
| ML-01 | CV-01, CV-02 | Training only on approved consented data. |
| ML-02 | ML-01, CV-02, AZ-02, AZ-03 | Registry, deployment, monitoring and rollback. |
| MSG-01 | AZ-01, PROD-03 | Q15/provider lifecycle; deferred. |
| FUT-01 | PROD-03 | Q18/public/scheduling/template scope decision. |

## Integration rules

- TXN-01 and the independently reviewed MNY-01 component-ready gate precede entries. The gate requires AC-MNY-01 and the component checks listed in the backlog; it is not MNY-01 completion. REC-01 must still verify the USD/INR preview comparison before TC-MNY-01 and MNY-01 can be completed. PART-01 and ADJ-03 expose domain operations without depending on later reports. REC-01 composes these with SET-04 before SET-05.
- LED-02's independently reviewed component-ready gate satisfies the LED-02 prerequisite for PART-01, LED-03, ADJ-01 and SET-01 when their other prerequisites pass. This does not complete LED-02 or waive T10 or settlement reconciliation evidence. T10 reversal/replay and earlier hosted PR checks passed; the exact excess-return case passed independent local validation, but hosted CI for the new test and reconciliation-based settlement verification remain outstanding. REC-01 still requires full LED-03 and EXP-02 completion under the current register; their outstanding downstream integrated evidence must be resolved separately.
- EXP-01's independently reviewed component-ready gate satisfies its prerequisite for PART-01 and EXP-02 without completing EXP-01; EXP-02 still requires the PART-01 component-ready gate. EXP-01 final acceptance still requires T11 allocation/default/override/removal, integrated T14 expense balances and hosted CI. EXP-02 covers allocation and defaults/overrides; PART-01 plans removal, and REC-01 verifies its application.
- The PART-01 component-ready gate passed independent review with caveats. It permits EXP-02, LED-03, ADJ-01 and REC-01 to proceed when their other prerequisites pass; PART-01 remains incomplete until its required REC-01 atomic application and remaining acceptance evidence are verified.
- The ADJ-01 manual component-ready gate passed independent revalidation with caveats and permits ADJ-02 to proceed when LED-01 also passes. For ADJ-03 only, the independently reviewed ADJ-01 manual and confirmation components and ADJ-02 preview component satisfy their respective component-ready gates, as defined in the backlog. These gates do not complete ADJ-01 or ADJ-02 or waive integrated T12–T13, reporting, hosted CI or remaining acceptance. The ADJ-01 and ADJ-02 dependency edges, including those for SET-01 and REP-01, still require the completed tasks stated in the register.
- The ADJ-03 component-ready gate passed independent revalidation and user acceptance with caveats. It satisfies only the ADJ-03 prerequisite for REC-01 and REP-01, subject to their other unchanged prerequisites. It does not complete ADJ-03 or waive integrated T12–T13, stale settlement and reporting evidence, hosted CI or any other acceptance criteria. Other edges, including TST-01, still require completed ADJ-03.
- SET-02 and SET-03 may run in parallel after SET-01. Both feed SET-04. Test D145 in each mode.
- PRV-02 and local T18 precede M3. Only after AZ-02 may PRV-05 replay hosted deletions. AZ-03 verifies recovery before PROD-01/02 and release.
- After M9, Q18 governs scheduling and platform scope. Q14 gates offline, Q15 messaging, Q16 AI and voice, Q17 vision and training. Discovery can prepare decisions without authorizing implementation.

