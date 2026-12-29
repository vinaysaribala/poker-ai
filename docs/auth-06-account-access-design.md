# AUTH-06: profile claims and participating-game access

## Status and scope

Accepted design for [AUTH-06](roadmap/implementation-backlog.md#auth-06--simplify-account-onboarding-profile-claiming-and-group-access) and [D148](decision-register.md#d148--owner-approved-profile-claims-and-read-only-game-access). It does not implement D148 or change existing authorization. The [independent review](reviews/AUTH-06-review.md) verified the claim flow, permission matrix and all 14 walkthrough cases. Implementation and regression work is listed below.

AUTH-02 and GRP-01 are locally complete. The [AUTH-03 local flow](api-design.md#auth-03-local-only-invitation-routes) is evidence of current behavior, not the target implementation. FR-01, FR-03 and FR-22, D126-D129 and D147-D148 govern this design. D148 supersedes Player self-entry and own-activity-only limits within a participating game; it does not change Organizer game permissions or D129 membership-only invitations.

## Concepts and boundaries

- **Authentication** identifies the signed-in account by validated issuer and subject. A verified contact proves control of that contact, not ownership of an account with the same address.
- **Profile claim** requests that one existing group profile be linked to the signed-in account. Matching a verified contact is necessary but does not confer access; only the group's Owner can approve or decline.
- **Membership** establishes a role in one group. An invitation can grant membership without linking a profile; it does not grant that profile's history.
- **Game authorization** additionally checks that a Player's currently linked profile participates in the requested game. Membership in another group or a different game is insufficient.

Do not merge accounts, automatically replace a profile link, transfer access because a contact changes, or use group approval to recover a sign-in account. D147 linking and recovery, D127 ownership transfer and D128 disputes remain separate. Existing audit, consent, privacy, lifecycle and archive restrictions still apply.

## Proposed claim flow

1. After sign-in, even an empty Groups screen offers **Claim a profile**. Open a group claim link or enter its code as described below. Existing members can select their group directly. A group invitation or link alone is not proof of profile ownership. A profile can have email, mobile, both or neither; a user without a matching contact cannot proceed through this claim flow.
2. The user proves control of an email or mobile contact. Match only a current verified proof to a current group profile contact; one match suffices. Where both contacts match the same profile, produce at most one active request per account and profile, even across retries or concurrent submissions. If one contact matches multiple profiles or verified contacts identify different profiles in the group, do not choose or link either automatically: route the ambiguity to owner-led manual review without disclosing other profiles to the claimant.
3. Create a pending, account- and group-bound request only after proof and matching. Do not return private contact details or a profile directory to the requester. Display an appropriately generic state; the pending claim itself grants neither membership nor profile history. Preserve any independently authorized membership and access.
4. The current Owner reviews and explicitly approves or declines. An Organizer, including one delegated member-management rights, cannot decide profile claims. On approval, recheck current owner authority, active group and account, pending request and proof validity, contact equality, profile version and availability, and conflicts within a transaction. Serialize competing approvals and enforce uniqueness in persistence. Atomically link the existing profile, grant or retain appropriate membership without silently changing an existing higher role, record the decision and publish authorization invalidation. Do not copy or rewrite game or financial history.
5. On rejection or any failed recheck, grant no new access and make no partial membership or profile change. A stale decision must be refreshed and decided again; replay cannot create a second effect. A linked or contested profile goes to D128/AUTH-05, not automatic reassignment. The latter requires owner identity verification, a reason, audit, notice to affected account holders and removal of the former account's access through that profile.

A contact edit invalidates pending proof and requires a new proof and decision. Reassignment of a phone number never moves an existing profile link or grants a new account access. The approval-time check and expiry limit reduce stale proof risk but cannot establish that a previously verified phone number has never been reassigned; actual provider and reassignment safeguards require review before release. If the owner is unavailable, the claim may remain unresolved; there is no inactivity-based succession.

### First login without membership (proposed)

The owner shares a reusable group claim link or its equivalent opaque code.
The same link works for all claimants in that group. It contains no profile
identifier and grants no membership. Without a link or code, the empty screen
explains how to obtain one from the owner. This adds one step to avoid a public
group directory or disclosing every group holding a contact.

The server resolves the code internally and binds the claim session to the
signed-in account and target group. Show only the contact form, proof status
and **Request access**. Verify the supplied contact independently of matching.
For invalid or revoked codes, return the same generic outcome without creating
a claim. Never confirm group validity through challenge delivery. After submission
show the same receipt regardless of match. Until approval, expose no new group
name, roster, candidate count or history. Repeat for each group with a separate
claim session. Reject proof from another session. Only an approved membership
adds the group to the account's list.

### Resolving ambiguous matches

Keep one unresolved case for the account and group when matches disagree.
Only the current owner can inspect the matching group profiles. The owner
can decline without linking or confirm the intended player with the claimant
privately and select one matching profile. If identity remains uncertain,
leave the case unresolved or decline. Record the selection and reason without
contact values. Selection alone grants nothing. Require explicit approval
of the selected profile, bound to its ID, version and matching proof.

At commit, repeat matching and the checks in step 4. If candidates changed,
discard the selection and repeat review. Require new proof for changed or
expired contacts. Serialize decisions for both the account in this group and
the selected profile. Allow at most one linked profile per account per group
and one account per profile. An existing identical link is a no-op. If the
account already holds another profile in this group, reject the second link
and preserve the first. Route disputed ownership to D128. Close superseded
requests in the same transaction so another approval cannot revive them.

## Proof, privacy and abuse controls

- Accept email proof only from a trustworthy, current provider assertion that explicitly verifies control of the same address for the same authenticated account, or an account-bound, single-use challenge delivered to that address. An unverified email claim, matching text, forwarded invitation or email address alone is not proof. Verify issuer, audience and subject for any provider assertion, and validate the provider's semantics before relying on it.
- A mobile challenge is for this account, group, contact and claim purpose only. Generate codes securely, store only protected verification material, enforce single use, expiry and bounded attempts/resends, invalidate on contact change, and reject replay, cross-account use and expired proof. Protect codes and contacts from logs, audit payloads and analytics. No mobile sign-in or SMS invitation is implied.
- Apply account, contact, network and delivery-abuse controls without creating an enumeration oracle. Unknown, mismatched, already-linked and unverified contacts receive indistinguishable externally observable responses, status and timing within an acceptable tested envelope; do not reveal whether a group, contact or profile exists through errors, notifications, rate limits or delivery behavior. A user can receive a proof result for a contact they control, but matching and owner-review details must remain private.
- Expiry, attempt/resend limits, rate-limit windows, timing envelope, retention, recovery from delivery failures and provider costs are **release-gate values to select and validate**, not approved numbers. Record message and verification pricing, expected volumes, abuse/spend limits, regional processing, retention and operational ownership. Live SMS requires separate provider and cost approval; no SMS provider or Azure resource is authorized here.
- Minimize and protect contacts and proof material in transit and at rest. Limit owner review to necessary data and keep both contacts private from other Players. Log actor, group, state transition and correlation without contact values or secrets; retain and delete under approved policy.

## Permission matrix: target behavior

The matrix applies to active authorized memberships; group lifecycle, consent and specific Organizer delegations still constrain actions. Owner/Organizer rights are the existing approved rights, not a new unconditional grant. In a participating game, Player reads cover **all participants**, not just the linked profile. UI visibility is not an authorization boundary.

| Resource or operation | Owner | Organizer | Player | UI, API and realtime enforcement |
|---|---|---|---|---|
| Game overview, roster and each participant's buy-ins and returns | Read group games | Read group games | Read participating games only | Render full authorized game; API checks membership and participation; subscribe only to authorized game events. |
| Expenses, payers, contributors and splits | Read group games | Read group games | Read participating games only | Apply the same game check to expense and split endpoints and resync data. |
| Reversals and adjustments | Read group games | Read group games | Read participating games only | Include history and provenance without exposing private contacts; enforce separately on every endpoint/event. |
| Results and settlement instructions | Read group games | Read group games | Read participating games only | Include approved game results and instructions; do not infer permission to share or export. |
| Create, edit or reverse game and financial data; request self-entry | Allowed subject to existing lifecycle and rules | Only with applicable existing permission and lifecycle rules | Denied, including direct entry and approval-request paths | Hide or disable unauthorized commands; API rejects forged/stale commands and performs no write; never expose protected command results through realtime. |
| Generate, approve, finalize or share settlements | Subject to existing permission, consent and lifecycle rules | Only with applicable existing permission, consent and lifecycle rules | Denied | Protect preview/command/share endpoints individually; read access to instructions does not authorize distribution. |
| Other games, group administration and private contacts | Existing scoped rights | Existing scoped rights and delegations | No new access to other games, administration or others' contacts | Filter lists, DTOs, subscriptions and caches by resource; deny guessed IDs. |
| Exports and cross-game statistics | Existing separate policies | Existing separate policies | No new access; personal statistics remain personal by default | Apply export, reporting and consent authorization independently; do not derive it from a game subscription. |
| Approve/decline profile claim | Current Owner only | Denied, even with member-management delegation | Denied | Decision endpoint rechecks authority at commit; pending claim details and notifications remain owner-scoped. |

Realtime subscriptions must use the same effective membership, role, group, profile and game checks as REST. A group-level subscription must not leak other games or contact/claim information through payloads, identifiers, timing or invalidation events: filter by recipient or withhold the event. On membership revocation, profile reassignment, loss of participation or an authority change, promptly remove affected subscriptions, invalidate protected client caches and deny subsequent reads, events and reconnects. Cover races between authorization, subscription, revocation and event delivery; cross-instance delivery needs its own proven coordination when scale-out is introduced.

## Current implementation and migration design

- [InvitationStore](../backend/src/Poker.Infrastructure/Persistence/InvitationStore.cs) supports local synthetic invitations, membership-only requests and optional profile claims. Addressed invitations require account-bound email proof; shareable links can become pending without that proof. Claim approval currently checks an owner/manager's identity-verification confirmation and profile version, not D148's current matching contact, and `ManageMembers` can be delegated. D148 therefore requires a distinct owner-only decision and contact-proof check. Keep D129 membership-only invitation policy and workflows separate.
- Retire the **requirement** for a profile-specific invitation and the manager-attested identity checkbox as substitutes for contact proof. They may not independently authorize a D148 claim. Do not retire all email/link invitations, D129 membership approvals, expiry/revocation, audit or protections merely because the claim path changes. Decide final endpoint and UI retirement only in the implementation task.
- [GameStore](../backend/src/Poker.Infrastructure/Persistence/GameStore.cs) limits Player games to participation and currently filters the roster to the Player; [buy-ins](../backend/src/Poker.Infrastructure/Persistence/GameStore.BuyIns.cs) and [returns](../backend/src/Poker.Infrastructure/Persistence/GameStore.Returns.cs) similarly filter to their own participant, while [expenses](../backend/src/Poker.Infrastructure/Persistence/GameStore.Expenses.cs) require group-data read access. D148 needs consistent full-game reads across these and future sections, not a broad `ReadGroupData` grant.
- [GroupAuthorizationPolicy](../backend/src/Poker.Domain/Authorization/GroupAuthorizationPolicy.cs) still permits Player direct entry or approval-request decisions based on `PlayerEntryMode`. Its settings, access DTO/contract, UI and all write paths must be migrated together. Proposed rollout: make effective Player game-write permission deny-only regardless of saved value, remove or disable the setting and stale controls, and preserve or retire stored values through a versioned migration with a tested rollback that cannot accidentally re-enable writes. Preserve existing ledger and audit records. The current policy exposes an approval-required decision; this review found no implemented self-entry request workflow, so do not assume there are persisted requests to migrate without an inventory.
- Inventory all existing invitation requests before rollout. Preserve accepted links, memberships and audit/history; never silently convert a legacy pending claim into an approved D148 claim. Proposed handling for unresolved claims: retain their historical state for audit, prevent old-path approval, and require a fresh current-contact proof plus Owner decision before linking. Distinguish membership-only requests and continue handling them under D129. Preserve expiration/revocation and notify affected users without exposing contacts. Version and test the transition, including mixed old/new clients and rollback; exact retention and user-facing messaging need review.
- Deploy policy, APIs/contracts, UI, migrations and realtime invalidation as a coordinated, fail-closed change. Old clients and stale pending decisions must not bypass the new policy. No data migration or behavior change is performed by this document.

## Design walkthrough: TC-AUTH-06

This is a reviewable expected-results walkthrough, **not an executed runtime test**. Use synthetic claimant accounts A and B, groups G1 and G2, separate owner actors and synthetic profiles/games; each case starts from the stated state. G1 has a game containing A's eventual profile and another game without it; G2 has separate profiles and games.

| Case | Stimulus | Expected result |
|---|---|---|
| First login, two groups | A has no memberships. The same email matches in G1 and G2. A opens each group link, proves the email separately and submits. Try reusing G1 proof in G2 and submitting an invalid code. G1 approves and G2 declines. | No directory or match details before approval. Invalid code and reused proof create no claim. Only G1 appears, with one link and access limited to participating games. |
| Email-only | A signs in, verifies the email on an unlinked G1 profile and requests it; G1 Owner approves. | One pending request becomes one link and Player membership; preexisting game and financial history remains unchanged and readable where A participates. |
| Mobile-only | B verifies the mobile on an unlinked G2 profile and requests it; G2 Owner approves. | Same outcome in G2 after claim-specific proof; no mobile login or live SMS is assumed. |
| Missing, incorrect or unverified contact | A attempts a profile with no contact, a nonmatching contact or an unverified assertion. | No claim approval, link or new access; externally observable behavior does not reveal the profile or contact. |
| Both match | A verifies both contacts for one G1 profile and retries concurrently. | At most one active account/profile request and one decision; no duplicate link or membership. |
| Conflicting matches | A's verified contacts match different G1 profiles. | Owner selects the email match after confirming identity and explicitly approves it. Only that profile links. In a separate run, declining leaves both unlinked. The claimant sees no candidate list. |
| Shared number | One verified mobile matches two profiles. Owner selects one, then its contact changes before approval. | Neither links. Require fresh proof and review. With unchanged candidates and valid proof, explicit approval links only the selected profile. |
| Existing or concurrent links | A already holds one G1 profile and requests another. Separately race approvals for two G1 profiles with A initially unlinked. | Preserve the original link in the first case. At most one approval commits in the race. No history moves or duplicate membership results. |
| Legacy entry modes | Repeat with saved Direct and ApprovalRequired modes. Use a stale client to submit both a direct buy-in or return and a self-entry request. | Both paths fail in each mode. No request, entry or balance change. Membership invitation approval remains available under D129. |
| Changed or reassigned number | Change the contact after proof; separately simulate number reassignment to B after A's link. | Pending proof becomes invalid; new proof and decision are required. Reassignment does not transfer A's access or link to B. |
| Stale or competing decisions | Change profile, contact, Owner or request state before approval; race approvals from the old/new Owner or two claimants. | Stale or unauthorized decisions fail without partial changes; at most one valid link commits. Linked/contested claims go to D128. |
| Denial and isolation | G1 Owner declines B; A tries G2 and the unrelated G1 game. | B gains no new access. A cannot read or subscribe to either unrelated game merely through G1 membership; G2 approval is independent. |
| Read and write boundary | Approved A opens the participating game, including each D148 section, then sends direct and approval-request writes and settlement approve/finalize/share commands. | All participants' authorized game sections are readable; every Player write is denied without ledger, audit-as-success or state mutation. Contacts, group administration, exports and others' statistics remain separately restricted. |
| Live revocation | A subscribes to the participating game; revoke membership, remove game participation or reassign the linked profile. Race a protected event and reconnect. | The relevant access is removed; no subsequent unauthorized protected events, reads, cached view or reconnect. Other independently authorized access is not revoked. |

## Follow-up implementation and regression work

The following work remains for implementation and regression testing.

1. Implement proof, matching, owner-only claim decisions, concurrency, notification and audited migration of pending requests; keep membership invitations and D147 recovery independent. Validate provider assertions and gate live SMS and costs.
2. Implement D148's game-scoped full reads and deny all Player writes across domain policy, every API/query/contract and the UI; migrate self-entry settings safely. Preserve existing Owner/Organizer behavior and independent export, privacy and sharing checks.
3. Implement and verify realtime filtering, prompt eviction, safe cache invalidation and race behavior for revocation, profile reassignment and participation loss.
4. Turn every walkthrough row into unit, PostgreSQL concurrency/migration, API/contract, UI and realtime regression evidence as appropriate. Include existing AUTH-02/03, GRP-01, game/ledger and REAL-01 paths, mixed-version deployment and rollback, enumeration/abuse tests and history preservation. Keep provider delivery and live-device checks explicitly gated.
AUTH-04 recovery/ownership work and AUTH-05 contested-profile reassignment remain separate and must not be started automatically.
