# Game 01 — Five-player settlement

Synthetic acceptance example for review. All amounts are USD. This is a calculation exercise, with no actual payments or application execution. See the [rules](decision-register.md), [settlement sequence](low-level-design.md) and [regression cases](testing-strategy.md).

## 1. Open the game and record purchases

Alice organizes and hosts. Joining order is Alice, Ben, Cara, Dev, Eli. Each buys 200 points for $10. Alice and Cara each add one buy-in. Dev accidentally records another half and reverses it. The original and reversal stay in history. Net issuance is 1,400 points for $70. No expenses have been recorded yet.

Ben leaves early and returns 350 points. At the first close attempt the returns in joining order are 650, 350, 200, 0 and 200. Dev explicitly records zero. The resulting balances are +$12.50, +$7.50, −$10, −$10 and $0. A valid draft includes a custom $10 instruction from Cara to Alice. No one confirms it.

Ben rejoins. Restore all 350 points and reverse his return. Clear every draft instruction, including Cara’s unrelated instruction. Ben adds a half buy-in for $5 and resumes with 450 points. Total issuance increases by only 100. Alice also rejoins with her 650 points and no new purchase. Reverse her return with history. Cara, Dev and Eli stay out. Require fresh returns from Alice and Ben. Recheck that no earlier return is counted twice (D009, D012–D013, D097–D099).

## 2. Review the final count

| Player | Buy-ins | Issued | Returned | Raw result in points | Adjustment | Corrected points |
|---|---:|---:|---:|---:|---:|---:|
| Alice | 2 | 400 | 850 | +450 | −150 | +300 |
| Ben | 1.5 | 300 | 450 | +150 | −50 | +100 |
| Cara | 2 | 400 | 200 | −200 | 0 | −200 |
| Dev | 1 | 200 | 0 | −200 | 0 | −200 |
| Eli | 1 | 200 | 200 | 0 | 0 | 0 |
| Total | 7.5 | 1,500 | 1,700 | +200 | −200 | 0 |

Block settlement. Alice and Ben resumed with 1,100 points and reported 1,300. This deliberately inconsistent count tests the exception path. In this fixture the organizer checks purchases, reversals and returns and cannot identify a specific error. The remaining discrepancy is 1,500 − 1,700 = −200 points. One point is five cents. Recover $10 from positive poker gains only.

Auto Adjust previews deductions of 200 × 450 / 600 = 150 points from Alice and 200 × 150 / 600 = 50 from Ben. Record the reason “200 excess points after recount and purchase review” on separate adjustment confirmation. Verify 1,700 − 200 = 1,500. Settlement still requires review (D101–D111).

## 3. Allocate two expenses

Dev paid $30 for food. The default split covers Alice, Ben, Cara and Dev at $7.50 each. Cara paid $10 for drinks. The override covers Ben, Cara and Eli. Each owes 333 cents plus one leftover cent assigned to Ben, the earliest eligible participant. Each payer occurs once in their split (D090–D093).

| Player | Paid | Food share | Drinks share | Paid less shares |
|---|---:|---:|---:|---:|
| Alice | 0 | 7.50 | 0 | −7.50 |
| Ben | 0 | 7.50 | 3.34 | −10.84 |
| Cara | 10 | 7.50 | 3.33 | −0.83 |
| Dev | 30 | 7.50 | 0 | +22.50 |
| Eli | 0 | 0 | 3.33 | −3.33 |
| Total | 40 | 30 | 10 | 0 |

## 4. Review version 1

Positive net means receive. Negative net means pay. Each final balance equals raw poker plus adjustment plus one net expense line. All points convert to exact cents here. See T14 for fractional-cent rounding.

| Player | Raw poker | Adjustment | Net expense | Final net |
|---|---:|---:|---:|---:|
| Alice | +22.50 | −7.50 | −7.50 | +7.50 |
| Ben | +7.50 | −2.50 | −10.84 | −5.84 |
| Cara | −10.00 | 0 | −0.83 | −10.83 |
| Dev | −10.00 | 0 | +22.50 | +12.50 |
| Eli | 0 | 0 | −3.33 | −3.33 |
| Total | +10.00 | −10.00 | 0 | 0 |

The organizer now enters a new custom $5 from Ben to Alice. Hybrid mode allocates the remaining $0.84 from Ben to Alice and consolidates the pair. After the custom amount, debts are 84, 1,083 and 333 cents. Credits are 250 and 1,250 cents. No subset of whole debts equals 250, so one payer must split. Four additional allocations are minimal and result in four displayed instructions (D112–D115).

## 5. Reopen and issue version 2

After version 1 confirmation, the owner reopens with reason “Drinks receipt was $12.” Temporarily exclude the game from reports. Audit the edit. Each drinks share becomes $4. Ben owes $0.66 more, Cara receives $2 more reimbursement less $0.67 more share, and Eli owes $0.67 more. Expenses total $42. Retain the valid custom $5. The residual debts of 150, 950 and 400 cents still cannot form 250 without splitting.

| Instruction | Version 1, superseded | Version 2, current after reconfirmation |
|---|---:|---:|
| Ben → Alice | $5.84 | $6.50 |
| Cara → Alice | $1.66 | $1.00 |
| Cara → Dev | $9.17 | $8.50 |
| Eli → Dev | $3.33 | $4.00 |
| Total | $20.00 | $20.00 |

Version 2 credits Alice $7.50 and Dev $12.50. Debits are Ben $6.50, Cara $9.50 and Eli $4.00. Each player's residual is zero in both versions independently. Never add the versions together.

After fresh organizer confirmation, show the revision timestamp and superseded version in authorized individual instructions. **Version 2 replaces version 1. If money already changed hands, reconcile it with the organizer before paying again.** With group sharing disabled, provide private instructions subject to consent. Record copy actions without inferring delivery or payment (D035–D037, D116, D123–D125).

## 6. Verify poker statistics

With this game alone in the reporting period, count each player once after reconfirmation. Alice and Ben win, Cara and Dev lose, Eli breaks even. Corrected ROI defaults to 75%, 33⅓%, −50%, −100% and 0% respectively (D144). Switching to Original gives 112.5%, 50%, −50%, −100% and 0%. Eli has one game, zero wins and no streak. Archived finalized games remain included by default.

D143 requires the following historical results for either finalized version. The drinks correction changes only expenses.

| Player | Original poker | Adjustment | Corrected poker |
|---|---:|---:|---:|
| Alice | +$22.50 | −$7.50 | +$15.00 |
| Ben | +$7.50 | −$2.50 | +$5.00 |
| Cara | −$10.00 | $0.00 | −$10.00 |
| Dev | −$10.00 | $0.00 | −$10.00 |
| Eli | $0.00 | $0.00 | $0.00 |
| Total | +$10.00 | −$10.00 | $0.00 |

The $10 original excess reconciles to zero. Ben won at poker yet owes money, and Dev lost at poker yet receives reimbursement. Expenses and transfers never determine poker results.
