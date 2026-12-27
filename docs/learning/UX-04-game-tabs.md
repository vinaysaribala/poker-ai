# UX-04 accessible game sections learning notes

## Concepts learned

- Accessible tabs need stable tab/panel IDs, selected state, arrow-key
  navigation, visible keyboard focus and inactive panels removed from the
  accessibility tree and tab sequence.
- Keeping a panel mounted while applying its `hidden` state preserves its
  controlled fields, validation feedback and in-flight retry details when a
  user changes sections.
- Component state belongs to a context. Binding the selected section and
  existing panel keys to account, group and game prevents a section or draft
  from carrying into another context.
- Realtime updates and ledger refreshes remain authoritative; section
  navigation itself should be a local state change and never issue writes.
- Compact row actions can use icons without sacrificing discoverability when
  their tooltip and accessible name describe the target participant and action.

## Design trade-offs

Wide layouts use Material UI tabs with automatic activation because each panel
is already mounted and can be selected immediately. Narrow layouts replace the
potentially overflowing tab row with a labeled section selector. Panels remain
mounted for one game to preserve draft state, but their existing context keys
still remount them when account, group or game changes.

## Debugging lesson

Conditionally rendering only the selected panel would have made the visual
switching straightforward but silently destroyed local draft and retry state.
The regression tests therefore inspect the hidden panel, switch away and back,
and verify both preserved input and absence of write requests. Browser tests
also follow a reversal through the refreshed expense ledger rather than testing
only that the Reversals section accepted the action.
