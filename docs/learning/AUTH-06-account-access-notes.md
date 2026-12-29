# AUTH-06 learning notes

- **Concepts:** Authentication identifies an account; contact proof demonstrates control of a channel; membership establishes a group role; participation authorizes a particular game's reads. None substitutes for the others.
- **Trade-off:** One verified contact reduces friction, but a reused or reassigned number cannot safely identify a person indefinitely. Owner approval, current-proof checks and a separate dispute path limit automatic reassignment without claiming perfect identity verification.
- **Observed surprise:** The existing local implementation uses different read filters for the roster, buy-ins, returns and expenses. Changing one group permission would either leave gaps or grant too much.
- **Debugging lesson:** Trace one account through membership, profile link, resource query and realtime subscription; test a denied cross-group or nonparticipating-game request as well as an allowed read. A hidden button is not proof of authorization.

A group code identifies where to request access. Contact proof narrows the candidates. Even a valid code and verified number can match two people, so the owner must resolve ambiguity before approving a specific profile.
