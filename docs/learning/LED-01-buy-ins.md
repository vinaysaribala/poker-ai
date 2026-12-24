# LED-01 buy-ins

A half-buy-in must issue whole points. With 100 points per buy-in, half
issues 50 points. An odd ratio would force a rounding decision, so the
server rejects it. At a price of 10.01, those 50 points cost exactly 5.005.
The ledger stores 500 minor units plus a half-unit flag. Summing only the
integer column would lose money. Two such entries must recover 10.01.

Locking the ratio after the first purchase lets the server derive prior
purchases from issued points. With a cap of 10 and 9.5 already purchased,
another half succeeds and another whole fails. The transaction serializes
the check and write so concurrent requests cannot both spend the same room.

A lost response leaves the caller uncertain even when the write committed.
Replay the original key, body and version so the server can return the
receipt. A new key represents another purchase. The integration test counts
persisted effects and matches the event ID to a client refresh. This checks
one logical event even if delivery can repeat.

The settlement guard belongs on the server because clients can call the
transition directly. A player can read a game without permission to browse
the organizer directory, so the game loads independently of that directory.

The directory restriction alone cannot protect participation. Apply the
same access policy to the game list, detail, participant rows and buy-in
ledger. Refreshes must also drop games that are no longer visible.

Persist the key and original body in local storage before dispatch, scoped
by account, group and game. Web Locks serialize changes across tabs.
Reopening the same browser profile can recover an unresolved purchase
without automatic submission. A denied retry does not establish the earlier
outcome. Remove the record after confirmation or definitive rejection.
Clearing site data or switching devices can still prevent recovery.

[Local evidence](../progress.md#led-01-implementation-evidence)
