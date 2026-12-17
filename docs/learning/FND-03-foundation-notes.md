# FND-03 quality-gate learning notes

## CI, local parity and failure

Continuous integration runs repeatable checks on a change. A local command helps
the developer see the same failure before waiting for a CI runner. A check must
return a nonzero exit status when it cannot complete or detects an error; otherwise
a broken change can look successful.

GitHub Actions uses workflows, jobs and steps. Each job runs on a runner; the
checkout action supplies the files. A workflow reports a result, while a repository
ruleset or branch protection independently decides whether that result blocks a
merge. A check cannot protect a branch if it has not been configured as required
or if a user can bypass the rule.

## Comparison with other tooling

- Angular CLI lint, build and test commands serve the same purpose as the future
  React checks: they are fast feedback before integration. The commands and tools
  differ; React does not impose Angular's CLI structure.
- `dotnet test` returns a failing exit status when tests fail. The API task will
  supply actual .NET commands rather than pretending a project exists today.
- A GitHub Actions job is similar to a stage in an AWS CodePipeline/CodeBuild
  delivery process: it executes checks. Deployment permissions and environment
  approvals are separate concerns.

## Security and reproducibility

Pin a third-party action to a reviewed commit, give the workflow only the permissions
it needs and do not expose secrets to untrusted pull requests. A fixed runner label
and shared local commands reduce drift, but hosted runner images and tool versions
still change; a passing run is evidence for that run, not permanent reproducibility.

## Caching trade-offs

A cache hit reuses stored outputs or dependencies and can reduce repeated downloads
and build time. A miss downloads or rebuilds them and should affect speed, not
correctness. Lockfile- or key-based invalidation avoids reusing dependencies after
the dependency definition changes, but a poor key can leave stale entries around.

Caches are performance data, not a trusted source of dependencies. Untrusted pull
requests must not be able to poison cache content later consumed by privileged
workflows; scope keys and access carefully. Avoid caching generated results whose
validity depends on inputs not represented in the cache key.

The current checks are small and deterministic, and Docker Compose configuration
validation does not pull/build application artifacts, so cache complexity has no
measured benefit here. When .NET restore/build/test and React package/build/test
projects exist, measure the uncached baseline first. Evaluate NuGet and package
manager caches only if dependency transfer is a material bottleneck; include the
relevant lockfiles, runtime/tool versions and OS in keys, and verify warm and cold
runs produce the same test/build result.

## Review questions

1. **Why mirror commands locally and in CI?** A developer can reproduce the same
   check before pushing; the CI runner independently validates the change.
2. **Why isn't a green workflow enough to block a merge?** GitHub must separately
   require its status on the target branch, and bypass permissions matter.
3. **Why test the checker itself?** A gate that silently passes a broken link
   offers false confidence; a controlled failure tests its failure path.
4. **Why avoid API and UI checks now?** Those projects do not exist yet, so
   placeholder success would falsely suggest they were tested.
5. **When should CI use dependency caching?** Only after measuring a costly repeated
   restore; keys must cover dependency lockfiles and tool/runtime inputs, and a cache
   must never be treated as trusted build output.
