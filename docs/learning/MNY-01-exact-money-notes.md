# MNY-01 exact money notes

- Signed division must use mathematical floor: the floor of -1.5 is -2,
  not -1. T14 awards the tied remaining cent by original join order.
- Integer numerators and a shared points-per-buy-in denominator retain
  repeating ratios exactly until final minor-unit allocation. Intermediate
  arithmetic uses arbitrary-size integers; final values are checked against
  the existing PostgreSQL storage range.
- Point discrepancies and unbalanced expense totals are rejected before
  conversion; currency rounding cannot reconcile missing points. Expense
  splits and proportional point adjustments have distinct approved rules.
- The result identifies remainder recipients for a future audit consumer.
  It does not itself write an audit event or implement a settlement preview.
- Debugging lesson: check range after allocating the final remainder. A floor
  can temporarily lie outside storage bounds while its final balance fits.
- JSON numbers can lose 16-digit integer precision in JavaScript. The test-only
  DTO uses invariant integer strings and checks JavaScript `BigInt` and JSON
  round trips at both signed boundaries; a future production DTO still needs
  its own interoperability verification.
- Component readiness lets later ledger and reconciliation work start after
  independently reviewed component checks. It is not completion: TC-MNY-01
  still requires actual REC-01 USD/INR previews against known totals.
