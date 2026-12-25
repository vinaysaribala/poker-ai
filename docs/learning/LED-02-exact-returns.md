# LED-02 exact returns

Returns store nonnegative whole points as the source of truth. A buy-in-unit
input is converted using integer numerator and denominator arithmetic; if the
result is fractional, reject it instead of rounding. A points-to-buy-ins
display may be approximate, but saving it never changes the stored points.

Zero is an explicit return record, not an omitted field. It lets later
reconciliation distinguish a confirmed zero return from a missing return.
D085 limits cumulative returned points per player; purchases and total game
issuance are not return caps.

The read model also needs an explicit presence flag: a numeric zero total by
itself cannot tell whether the participant confirmed zero or has not entered a
return. Keep new-entry fields blank until deliberate input, and clear any
unsubmitted draft when the selected participant changes or a save succeeds.
Store selection and draft values together so an automatic selection change
after a participant is removed cannot temporarily submit the prior player's
amount under the new participant ID.

The return command shares the financial transaction boundary with buy-ins.
That boundary checks current version and authorization, records an idempotent
result, and commits the ledger entry, audit and realtime outbox update together.
A retry after an uncertain response must reuse the original key, body and
version so it confirms the prior result rather than creating another return.

## Debugging lesson

For a 300-point buy-in ratio, 100 points display as approximately 0.3333
buy-ins. Entering 0.3333 buy-ins converts to 99.99 points, so the server must
reject it. The exact 100-point value remains safe to save unchanged.

[Local implementation evidence](../progress.md#led-02-implementation-evidence)
