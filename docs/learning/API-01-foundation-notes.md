# API-01 foundation learning notes

## Modular monolith and project boundaries

The API host composes the application and infrastructure projects. Domain types
remain framework-independent, application interfaces describe use cases, and
infrastructure implements application-owned providers. A real database adapter
belongs in Infrastructure later; it must not move business policy into the API host.

## OpenAPI and typed clients

OpenAPI describes the HTTP contract, while generated TypeScript types provide
compile-time transport shapes. Neither source replaces server validation or
authorization. The OpenAPI snapshot and generated contract must remain reviewable
and change together.

## Consistent HTTP failures

RFC 9457 problem details provide a stable machine-readable error shape. Request
limits, rate limiting, correlation IDs and security headers reduce abuse and make
failures diagnosable without exposing stack traces or secrets.

## Debugging lesson

The scaffold showed that project references and package additions can duplicate
entries when CLI and file edits are combined. Verify the final `.csproj` files
and run `dotnet format` before adding test or integration evidence.
