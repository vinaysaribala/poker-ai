# Generated TypeScript API contract

The API-01 foundation exports versioned OpenAPI JSON from
`/openapi/v1.json`. Generate the typed TypeScript contract from that snapshot:

```powershell
npm install
npm run generate
```

The output belongs in `contracts/generated/poker-api-v1.ts`. A generated client
is a transport contract only. It must not calculate balances, own authorization
or infer financial results; the server remains authoritative.

Use the generated contract snapshot to detect breaking changes in API-01 review.
Future web tasks should add their own TanStack Query and component integration
and must pin the generation tool and generated output.
