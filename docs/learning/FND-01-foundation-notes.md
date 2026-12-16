# FND-01 learning notes

## The purpose of a repository map

A repository map distinguishes what exists now from what the architecture intends to build later. Poker AI currently contains documentation and contributor guidance; a diagram of future projects is not evidence that a solution, API, React app, database, test suite, or cloud deployment exists.

This distinction is especially important while learning: a plan can be accurate without a command being runnable. Keep actual paths and future logical boundaries clearly labelled.

## Modular monolith and Clean Architecture

- **Modular monolith:** one primary .NET deployment with internal modules that own distinct business capabilities. It keeps early deployment simpler than multiple backend services while preserving clear ownership boundaries.
- **Clean Architecture dependency rule:** domain policies should not depend on frameworks or infrastructure. Application use cases coordinate policies. Infrastructure implements persistence/provider adapters. The API host composes the pieces.
- **Service boundary:** computer-vision inference is separate because its Python/model runtime differs. The API-side Vision module is an adapter and review boundary; the inference service returns candidates, not authoritative financial writes.
- **Client boundary:** web and future native clients call the authenticated API. They present data and request actions but do not determine balances, permissions, or settlement truth.
- **Decision records:** D001–D145 are the approved baseline. ADRs are for lower-level implementation trade-offs; they cannot be used to silently replace an approved decision.

## Angular to React

| Angular concept | React direction | Key distinction |
|---|---|---|
| Component + template | Function component + JSX | React uses JavaScript/TypeScript expressions in JSX; it does not require Angular's template syntax. |
| NgModule / feature module | File/folder boundaries and component composition | React does not impose an NgModule system. Organize by feature/domain needs. |
| Dependency injection services | Explicit module imports, context or hooks when useful | React has no built-in application DI container. Avoid inventing a service locator. |
| RxJS / async pipes | Promises, hooks and a server-state library such as approved TanStack Query | Choose lifecycle/async tools intentionally; do not subscribe during render. |
| Angular Router guards | React router plus server authorization | Route guards improve UX, but only the API can enforce access. |
| Angular Material | Material UI (MUI) | Both provide components; theme/accessibility usage differs. |

These are learning comparisons, not reasons to copy the legacy Angular architecture or create React code in FND-01.

## EditorConfig

`.editorconfig` is a small, tool-neutral source of editor defaults. It can align encoding, line endings, indentation, final newlines and whitespace across editors. It does not replace formatters, linters, compiler settings or code review, and should not encode many overlapping style rules before projects exist.

The FND-01 defaults use UTF-8 and LF for cross-platform consistency; spaces throughout; four spaces for C# and Python; and two spaces for other files. Future project tooling should be checked for conflicts before adding rules.

## Debugging the foundation

1. Confirm a path exists before describing it as implemented.
2. Follow relative links from the file containing them; link-check failures often come from resolving a link relative to the wrong directory.
3. Compare the project map against high-/low-level designs and D142; resolve mismatches by preserving the approved baseline, not by guessing.
4. Inspect the final diff and `git diff --check`; confirm only the new repository changed and no secrets/player data appear.
5. Do not run `dotnet test`, `npm test`, or a deployment command until the corresponding project/environment exists and its task is authorized.

## Interview questions and answers

1. **Why choose a modular monolith over microservices initially?**
   It gives clear domain boundaries with one deployable unit, limiting operational and distributed-transaction complexity while the product and workload are small. A module can be extracted later only if measured needs justify the added network, deployment and data-ownership costs.

2. **What does the Clean Architecture dependency rule mean here?**
   Domain rules should not depend on the API, EF Core, Azure, React, or model providers. Application use cases depend on domain policies; infrastructure implements interfaces needed by inner layers; the host wires them together.

3. **Why must financial rules remain on the server?**
   A client can be modified or stale, and multiple clients must agree on one authoritative result. The server validates identity, authorization, version and domain invariants atomically, records audit history, and returns canonical state.

4. **How does a React component differ from an Angular component?**
   Both represent UI, but Angular provides a more opinionated framework (templates, DI, modules and RxJS integration). React centers on function components and hooks, with routing, server-state and dependency patterns selected separately.

5. **What belongs in an ADR versus the approved decision register?**
   The decision register holds approved product/business behavior and the baseline technical package. An ADR records a material implementation choice and its alternatives/consequences. An ADR cannot silently alter an approved D decision; conflicts require explicit owner approval.

