# PART-01 transition planning learning notes

## Separate a plan from an operation

A transition plan is a version-bound description of intended effects, not a
financial command. A removal identifies the entries to reverse, expenses paid
by the participant, expenses requiring redistribution and draft instructions
to cancel. Rejoining identifies the early return and linked adjustments while
preserving unrelated adjustments. Actual reversals, redistribution, lifecycle
changes and audit writes must be applied atomically by downstream work.

The planner checks server-side permissions and game version under the existing
access locks. A plan can become stale after the transaction ends, so REC-01
must reauthorize and revalidate the version and impacts when applying it.

## Provenance is not inference

An unclassified historical return does not prove an early departure. Likewise,
an adjustment without a link does not prove it is unrelated. Nullable
classifications preserve that uncertainty and planning fails safely where the
distinction affects reversals. Existing return retries retain their original
request fingerprint; adding optional provenance must not turn a retry into a
different command. Validate the required purpose when applying a new command,
after checking for an existing authorized receipt. A rejected new command must
roll back its version, receipt, audit and financial changes.

The web preview displays the plan rather than applying it. If the game version
changes or the server reports a conflict, discard the preview and reload before
requesting another; a late response for an older version must not be shown.

Temporary absence uses the approved early-departure model: returning chips does
not remove expense participation. A recorded return is not itself a lifecycle
transition. The current application cannot produce an away state, and planning
rejects existing reversal history until its downstream contract can be verified.

## Evidence boundary

A synthetic plan demonstrates intended effects, not the atomic application,
rounding or full scenario results. The independently reviewed component gate,
REC-01 application, integrated simulations and hosted CI remain separate.

[Local implementation evidence](../progress.md#part-01-planning-evidence)
