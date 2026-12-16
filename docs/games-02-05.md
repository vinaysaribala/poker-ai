# Games 02–05 · Financial simulation results

Synthetic calculations only. No application or live payments. Letters indicate original join order. Each buy-in issues 200 points for $10. Positive balances receive money. All final instructions were checked against each participant’s balance.

## Game 02 · A $10 shortage

Each player buys once. The returns are 400, 49, 51, 100 and 200 points. Only 800 of 1,000 points came back. After manual review, allocate 200 points among losses of 151, 149 and 100. Exact credits are 75.5, 74.5 and 50. B takes the tied extra point by joining order (D101–D110).

| Player | Original points | Credit | Corrected USD |
|---|---:|---:|---:|
| A | +200 | 0 | +10.00 |
| B | −151 | 76 | −3.75 |
| C | −149 | 74 | −3.75 |
| D | −100 | 50 | −2.50 |
| E | 0 | 0 | 0.00 |

After separate adjustment and settlement confirmations, B and C each owe A $3.75 and D owes A $2.50. No credit goes to A or E. Total residual is zero.

## Game 03 · Ten players and three payers

Each buys twice. Returns equal 400 plus the original points below. The 4,000 issued points reconcile without adjustments. I pays $60.01 for everyone, H pays $17 for B, E and H, and J pays $12.34 for A, C, F and J. In cents the first split is 601 then nine shares of 600. The others are 567/567/566 and 309/309/308/308. Shares and reimbursements each total $89.35 (D090–D093).

| Player | Original points | Net expenses USD | Final USD | Instructions |
|---|---:|---:|---:|---|
| A | +300 | −9.10 | +5.90 | Receive |
| B | +200 | −11.67 | −1.67 | A $1.67 |
| C | +150 | −9.09 | −1.59 | A $1.59 |
| D | +100 | −6.00 | −1.00 | A $1.00 |
| E | +50 | −11.67 | −9.17 | A $1.64 and I $7.53 |
| F | 0 | −9.08 | −9.08 | I $9.08 |
| G | −100 | −6.00 | −11.00 | I $11.00 |
| H | −150 | +5.34 | −2.16 | I $2.16 |
| I | −250 | +54.01 | +41.51 | Receive |
| J | −300 | +3.26 | −11.74 | I $11.74 |

Nine transfers settle $47.41. Independent minimum-count check also returned nine.

## Game 04 · Two players rejoin

1. Four players buy once. Returns of 320, 220, 160 and 120 exceed issuance by 20. The organizer manually assigns −10 each to A and B with a recount reason. The draft has C paying A $2 and D paying A $3.50 and B $0.50.
2. A rejoins with 320 physical points. Reverse A’s return and linked −10 only. Clear the entire draft. B then rejoins with 220 and reverses the other linked adjustment with that return. Block settlement while fresh returns are missing (D097–D098).
3. A purchases 100 more points. The pair holds 640, including the original unexplained 20. Their fresh returns of 480 and 160 conserve all 640. C and D remain out. The new total is 920 returned against 900 issued.
4. Review again. Original results are +180, −40, −40 and −80. A alone qualifies for the new −20. Confirm the new adjustment separately. B and C owe A $2 each and D owes A $4. Reusing old deductions would incorrectly charge B after B became a loser.

## Game 05 · Custom transfer and consolidation

A owes $10, B owes $15, C receives $15 and D receives $10. A valid custom allocation reserves $5 from B to C. The four residual balances are now −$10, −$10, +$10 and +$10. Two automatic allocations are necessary and sufficient.

| Tie-break | Automatic allocations | Final instructions |
|---|---|---|
| Previous joining-order priority | A → C $10, B → D $10 | Those two plus B → C $5 |
| Approved D145 | A → D $10, B → C $10 | A → D $10, B → C $15 |

Both reconcile exactly. D145 selects the second solution because it displays two instructions instead of three for the same two additional allocations. Preserve the $5 custom and $10 automatic components of B → C separately under D114.

## Boundary and cross-checks

- For 13 nonzero residuals, debts of $1, $2, $3, $4, $5 and $6 against credits of $1, $2, $3, $4, $5, $5.50 and $0.50 settled in seven transfers using largest-balance-first as a simulation assumption. Reserve $0.50 from the $6 payer to the $0.50 recipient first and 12 residuals remain. Six exact matches finish the game. No general minimum is claimed above 12.
- Enumerated all 14,641 ordered four-player raw result vectors from −5 through +5 points per player. For each, checked proportional adjustment direction, caps and conservation. Compared exhaustive payer/recipient matching with an independent minimum equal to participant count less the maximum number of disjoint zero-sum groups. All counts agreed. This tests synthetic arithmetic, not UI behavior, authorization, database transactions or deployment performance.
