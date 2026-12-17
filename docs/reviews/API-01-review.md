# API-01 validation

## 2026-12-17 — Codex

### Scope and acceptance

Working tree against `343c20c`, including untracked source, contracts, tooling,
tests, Docker configuration and related CI and documentation changes.
FND-01 and FND-03 are complete. API-01 remains in progress.

- **AC-API-01 failed.** The typed contract omits response bodies and malformed
  input produced an inconsistent error in the Compose development environment
  setting, reproduced with local Kestrel.
- **TC-API-01 partially passed.** Health, successful serialization, ordinary
  validation, 404 and snapshot parity passed. Malformed JSON and generated
  response coverage failed. See the API-01 backlog test matrix, TECH-05
  and the error conventions in docs/low-level-design.md lines 88 and 97.

### Findings

1. **API01-R01 · P1 · Open — Missing response schemas.**
   `src/Poker.Api/Program.cs:68,90` returns JSON using untyped results.
   Both live 200 responses contain objects, but
   `contracts/generated/poker-api-v1.ts:71,93` declares `content?: never`.
   Echo also lacks its 400 validation contract. Clients cannot type either
   successful response or the validation payload. Declare typed responses
   and problem metadata, then export and regenerate both artifacts.
2. **API01-R02 · P2 · Open — Invalid JSON returns 500 in Development.**
   At `src/Poker.Api/Program.cs:48,72`, POSTing a single opening brace as
   application/json to /api/v1/echo returned 500 without X-Correlation-ID.
   An empty object returned 400 with the header. Preserve binding failures
   as safe 400 problems and apply response headers through error handling.
   Verify malformed bodies and headers in Development and Production.
3. **API01-R03 · P2 · Open — Contract tests miss schema drift.**
   `tests/Poker.Api.IntegrationTests/ApiContractTests.cs:83–84` checks only
   path substrings. All five tests pass despite R01. Compare normalized
   live operations and schemas with the snapshot, require response types
   and verify generated output against the snapshot in CI.
4. **API01-R04 · P2 · Open — Build outputs eligible for commit.**
   `.gitignore:5` omits .NET output exclusions. After building,
   `git ls-files --others --exclude-standard` included 673 bin/obj files.
   Broad staging would include binaries and machine-specific intermediates.
   Ignore nested bin and obj directories and verify the source file list.

### Validation

Passed locally with SDK 10.0.402 and zero build warnings or errors.

```powershell
dotnet restore Poker.slnx
dotnet format Poker.slnx --verify-no-changes
dotnet build Poker.slnx --configuration Release --no-restore
dotnet test Poker.slnx --configuration Release --no-build
docker compose --env-file .env.example config --quiet
python -m unittest discover -s tools/tests -p "test_*.py"
git diff --check
```

Five integration and 22 Python tests passed. From contracts/typescript,
`./node_modules/.bin/openapi-typescript.cmd ../openapi/poker-api-v1.json -o ../generated/poker-api-v1.ts --check`
passed with 7.10.1. This verifies reproducibility only.

Ran `dotnet src/Poker.Api/bin/Release/net10.0/Poker.Api.dll --urls http://127.0.0.1:38471`
in Development via a temporary Python subprocess. GET live health, status
and OpenAPI returned 200. Paths and components matched the snapshot.
Valid echo returned 200, missing and 101-character messages returned 400,
unknown route returned 404. Malformed JSON failed as above. Stopped the host.
Hosted CI, container startup and production error behavior were not verified.

### Decision and follow-up

**Not ready.** Retest API01-R01 through API01-R04 after separately approved
corrections. Validation only was authorized. No task closure or publication.

## 2026-12-17 — Codex revalidation

### Scope and acceptance

Retested the revised working tree against `343c20c`. AC-API-01 and
TC-API-01 passed locally, including the representative HTTP journey,
schema snapshot, generated TypeScript, serialization and validation.

### Findings and follow-up

- **API01-R01 resolved.** Live and exported operations reference ApiStatus,
  EchoResponse and the echo 400 problem schema. Generated TypeScript now
  exposes all three payloads.
- **API01-R02 resolved.** A single opening brace returned 400 problem JSON
  with correlation and nosniff headers in Development and Production.
  Both included a correlationId. Production omitted the optional errors
  map. Tests also verified caller-supplied IDs and safe error text.
- **API01-R03 resolved.** The test compares normalized snapshots excluding
  servers. Response checks and the CI generation check are present.
  A stale temporary TypeScript file failed verification as expected.
- **API01-R04 resolved.** After the build, `git ls-files --others --exclude-standard`
  listed zero files under bin or obj.

### Validation

Reran all seven commands in the original Validation block successfully.
Release build had zero warnings and errors. All 8 .NET and 22 Python tests
passed. Compose configuration passed. Git warned about local-development.md
line endings. `npm.cmd --prefix contracts/typescript run check` passed.
The negative control ran
`node contracts/typescript/node_modules/openapi-typescript/bin/cli.js contracts/openapi/poker-api-v1.json -o <temporary-file> --check`
and exited 1 reporting stale types.

Repeated the prior Kestrel command on loopback ports 38472 (Development)
and 38473 (Production). In each, health, status, OpenAPI and valid echo
returned 200. Paths and components matched the snapshot. Missing message,
malformed JSON and 101-character input returned 400, an unknown route
returned 404 and a 270002-byte body returned 413. Both processes stopped.

### Decision

**Ready with caveats.** No open findings. Hosted CI, a fresh npm install
and container startup were not reverified. This request authorized
revalidation only. Task status remains unchanged.
