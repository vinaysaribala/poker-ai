# AUTH-03 local invitation learning notes

## Concepts

Authentication, membership and profile history are separate decisions. A validated
issuer/subject identifies the actor. Accepting an invitation may grant membership,
but never automatically attaches that actor to a historical player profile.
A profile claim additionally needs the recipient's explicit request and an
authorized manager's explicit identity-verification confirmation.

An addressed invitation is not proof of address control: its link can be
forwarded. The local slice issues a separate short-lived proof to the original
synthetic mailbox, bound to the accepting account. It never trusts a bare
identity-provider `email` claim for linking or merges accounts by email.

PostgreSQL group locks serialize competing redemptions and claims. Rechecking
authorization and profile availability inside the transaction prevents an old
manager page or a second claimant from creating a partial membership/history
change. Audit and realtime invalidation share that transaction.

## Trade-off and remaining gate

Development-only capture lets us test the state machine, protected outbox and
retry behavior without choosing a production email service or sending mail.
It is disabled by default, rejects real address domains and cannot be enabled
in Production. Captured means written locally, not delivered.

The ACS lifecycle notice rules out blindly adopting an old email-provider plan.
Provider selection/delivery/fallback still needs approval and verification.
Entra's email-claim documentation also does not prove tenant-specific
recent-authentication or independent new-method control. Therefore D147
sign-in-method linking has no enabled implementation. AUTH-03 remains incomplete;
QR, retention/deletion and live authenticated end-to-end proof are also pending.

- [ACS lifecycle notice](https://learn.microsoft.com/en-us/azure/communication-services/acs-retirement-and-breaking-changes-guide)
- [Entra token-claim reference](https://learn.microsoft.com/en-us/entra/identity-platform/id-token-claims-reference)

## Debugging lesson

The API's string enum state initially failed test-client deserialization even
though the response was valid. Matching the test JSON converter to the checked
contract exposed the real workflow without changing public wire behavior.

A more subtle browser issue is that an auth session object can keep its identity
while its account changes. Storing only that object can suppress React rerenders.
Snapshotting its account key clears the old form, while checking the account
before and after token acquisition prevents submitting an old invitation under
a newly selected identity. Deferred-token and same-object account-switch tests
exercise both failure paths.

## Membership and historical access

The browser test checks the same game through the API at three points.
Membership approval still yields 404. Proving control of the profile contact
also yields 404 while the claim is pending. Only owner approval makes the
participating game readable. Checking the API catches an authorization
regression even when the UI hides the game correctly.

The mailbox runs in a temporary directory so old messages cannot satisfy
a new test. A captured message proves local queue processing. Delivery
to a real inbox and upstream sign-in require separate evidence.

[Local evidence and outstanding acceptance](../progress.md#auth-03-local-only-implementation-evidence)
