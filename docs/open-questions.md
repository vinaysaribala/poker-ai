# Remaining decisions

These questions are open. Work can proceed on independent features. Resolve each before implementing the affected policy. Record answers as new decisions without renumbering [D001–D080](decision-register.md).

## MVP accounting and settlement

| ID | Decision needed | Why it matters |
|---|---|---|
| Q01 | Which rounding rule and deterministic residual allocation apply when exact poker results contain fractions of a currency unit? Which currencies and minor-unit scales are supported? | D005 preserves precision. D020 covers expense cents only. A zero-sum game must stay balanced after conversion. |
| Q02 | Which point increments, return input precision, transaction limits and configuration ratios are valid? Can half a buy-in yield fractional points? | D003–D005 require reversible conversion. Define how changing group currency affects the default 10 amount and existing games. |
| Q03 | Which stable player order distributes remainder units? Does a game-level contributor change affect existing expenses or only new ones? | D019–D020 require reproducible splits. Decide handling for empty groups and a payer outside the split. |
| Q04 | How should removal or rejoining affect shared expenses, earlier adjustments, other participants’ shares and custom transfers? | D013–D014 can change obligations beyond the departing player. Clarify lock behavior after all initial entries are reversed. |
| Q05 | How do shortages and excesses translate into signed player adjustments? Who can revise them and within what bounds? | D023–D025 require worked examples for both directions. |
| Q06 | Must transfer count be globally minimal or is a bounded approximation sufficient? How are ties, duplicate routes and conflicting custom lines handled? | D027 establishes priority. D031 requires preserving valid instructions after edits. |
| Q07 | How should revised instructions address money already exchanged outside the app? | D035–D037 provide no payment state. A full replacement could prompt duplicate payments. Decide warning and reconciliation wording. |
| Q08 | Which games count in statistics after reopening, archival and correction? Define ties, streak order, ROI denominator, week boundary and reporting across currencies or time-zone changes. | D039–D041 and D077–D078 govern scope. Avoid double counting versions or adding different currencies. |

## MVP access, privacy and operations

| ID | Decision needed | Why it matters |
|---|---|---|
| Q09 | Can a group summary be shared under own-only visibility? What redaction, consent, manual delivery evidence and fallback apply for unreachable players? | D032–D034, D037, D050 and D072 intersect. Proposed safeguard is individual authorized summaries until a broader audience is approved. Manual sharing cannot guarantee receipt. |
| Q10 | Approve the permission matrix, owner succession, invitation lifetime, profile disputes, account recovery, approval expiry and identity provider supporting all D073 methods. | D042–D051 and D074–D076 do not fully specify enforcement. Group membership alone must not claim another profile. |
| Q11 | Which group defaults, host requirements, minimum player count and archive/restore rules apply? Can the game start without a host? | D038 and D080 require precise creation and history rules. Confirm release timing for ownership transfer and profile linking. |
| Q12 | Define retention, export, deletion, data residency, support access and audit obligations. | Include accountless profiles, archived records, contact destinations and invitation metadata. |
| Q13 | Approve region, workload, browser support, performance targets, availability, RPO/RTO, release authority and spending alerts. | D067–D068 call for measured costs and staged delivery. No cloud tier or spending cap is approved. |

## Before later releases

- **Q14** Define offline device storage, revocation, synchronization scope, retry order, conflict rules and how confirmation detects unsynchronized devices (D052–D053).
- **Q15** Verify each provider’s supported destinations, including WhatsApp groups. Decide delivery retries, fallback, opt-out and cost controls before automation (D032–D034, D049).
- **Q16** Specify AI batch failure semantics, confirmation for mixed actions and nonfinancial management, speaker verification, voice retention, locales and evaluation gates (D054–D059).
- **Q17** Approve chip sets, capture conditions, acceptable financial error and rejection thresholds, licensing, retention periods and revocation effects on trained models (D060–D064).
- **Q18** Decide post-MVP milestone order, scheduled game membership rules, copied settings, native device support and safeguards for public registration (D065–D066, D079–D080).
