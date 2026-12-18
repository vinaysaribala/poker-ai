# UX-02 application shell learning notes

## Concepts learned

- React Router composes route-level pages while the MUI application shell supplies
  shared navigation and group context.
- Responsive navigation needs separate desktop/sidebar and mobile/drawer patterns,
  but both should retain equivalent destinations and current-route semantics.
- HTML list semantics matter for navigation accessibility: route controls must be
  list items rather than anchors placed directly inside `ul`.

## Design trade-offs

The prototype uses in-memory synthetic fixtures and local route state. This proves
the immediate-game journey and state presentation without implying API authorization,
financial authority or persistence. A later task will replace fixtures with server
data and enforce authorization on the backend.

## Debugging lesson

The narrow desktop accessibility run reported direct anchor children under `ul`.
Changing the navigation to MUI `ListItem` and `ListItemButton` components corrected
the structure and eliminated the axe violation.
