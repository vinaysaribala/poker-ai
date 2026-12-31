# ADJ-02 Auto Adjust preview learning notes

## Proportions and exact remainders

Use the corrected poker results, excluding expenses, as weights. In T13 the
manual correction changes +80 to +75; the remaining excess is 15. The exact
shares of 15 across gains of 75 and 40 round to deductions of 10 and 5.
Whole-point floors and remainder comparison use integer arithmetic rather than
floating point. Equal remainders go to the earlier original joining order.

## Preview versus confirmation

A preview is a calculation over a particular game version, not a financial
entry. Showing the projected result separately prevents a proposed adjustment
from being mistaken for a committed one. Confirmation must later recheck the
version, permissions and caps and preserve the reason and audit history.

## Debugging lesson

Check the original result, active manual entries, corrected result, discrepancy,
eligible side and join order before investigating a surprising share. If the
game changes while the preview is loading, discard the old response rather than
showing it as current.

[Local evidence](../progress.md#adj-02-preview-evidence)
