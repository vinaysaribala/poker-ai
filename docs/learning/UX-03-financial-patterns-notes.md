# UX-03 financial entry patterns learning notes

## Concepts learned

- Financial UI validation should keep exact integer sources of truth rather than
  converting display values through JavaScript floating-point arithmetic.
- Purchase increments, returned points, per-purchase quantities and expense
  amounts each have distinct boundaries; sharing one generic decimal validator
  can incorrectly accept policy-invalid values.
- Controlled React fields can expose live success/error feedback, but a client
  validation result is only a UX guard; server use cases remain authoritative.
- Separate preview and confirmation states keep consequential prototype actions
  understandable and preserve the approved review-before-confirmation pattern.
- A review preview belongs to a specific draft. Any edit must invalidate that
  preview and its confirmation, while exact point values survive display-mode
  changes.
- Draft-level limits must match the specific outstanding quantity, not merely a
  broader player cap. If an invalid representation cannot be converted, keep it
  visible until corrected or explicitly discarded.

## Design trade-offs

The prototype uses strings and `bigint` arithmetic to prove exact decimal
boundaries without binary rounding. Repeating buy-in displays are explanatory
only; whole points remain the saved concept for returns. The implementation
does not add a domain model or pretend that client validation establishes
authorization or financial correctness.

Numeric limits are inclusive and mirror D085. Purchase increments use half-unit
steps; return conversion is exact but permits any unit decimal that produces
whole points. A zero return is explicit and valid. Manual adjustment examples
require a selected player and reason, display an illustrative balance change,
and keep server-derived direction and persistence out of the client. The
illustrative shortage cap is shared by its helper text and draft validation.

## Debugging lesson

Live validation feedback was corrected during implementation so malformed values
produce an actionable alert immediately. Reduced-motion browser runs also avoid
capturing transient disabled-to-enabled button contrast in accessibility scans.
Regression coverage caught a misleading earlier assumption: 1.185 units at 200
points yields 237 exact points, but it is not a permitted purchase increment;
the same value is a valid exact return.
Further rechecks exposed two interaction failures not apparent in utility-level
tests: a discrepancy amount can be exceeded while staying below a player's loss,
and an invalid unit string can be hidden behind an older valid points draft.
Testing the entire state transition, not just individual validators, revealed
both root causes.
