# Design

## Context

The store implementations support both static and auto-index pruning. Static pruning uses the token index's authorization status projection, while non-static pruning previously prefiltered only by token status and then compared the projection incorrectly. Scope operations need the same argument validation already used elsewhere in the provider.

## Goals / Non-Goals

**Goals:**

- Make non-static pruning match the static-delete predicate exactly.
- Add consistent null and identifier validation to scope operations.
- Prevent the known vulnerable cryptography package from remaining in the dependency graph.
- Preserve public APIs and existing valid-operation behavior.

**Non-Goals:**

- Replacing the RavenDB index strategy.
- Changing OpenIddict status constants or authorization semantics.
- Performing a broad dependency upgrade unrelated to the vulnerability.

## Decisions

### Use one pruning predicate for static and non-static modes

The non-static path will load each candidate token's associated authorization and apply the same status condition used by static index pruning. Candidates without an authorization retain an authorization status of null, so they qualify for pruning unless the token status itself is inactive or valid.

Alternatives considered:

- Reuse static index deletion for every mode: rejected because it would force static-index deployment and change established auto-index behavior.
- Keep separate predicates: rejected because it caused the two modes to diverge.

### Return only actually deleted candidate identifiers

The non-static path will collect eligible identifier values, delete them, save changes, and return the collected count. This avoids returning all candidate rows when only a subset is eligible.

### Pin the vulnerable transitive package at a patched version

The library will declare `Microsoft.Bcl.Cryptography` 10.0.16 directly until the OpenIddict dependency graph resolves a similarly patched version naturally. This is a narrow security remediation rather than a major-version upgrade.

Alternatives considered:

- Upgrade to 11.0.1: not chosen for this change because it creates unnecessary major-line churn despite also fixing the advisory.
- Leave the package transitive: rejected because restore fails warnings-as-errors and the advisory remains relevant.

## Risks / Trade-offs

- [Loading authorization statuses for pruning] -> Mitigation: Bound queries by threshold and status, and keep static mode as the bulk-delete alternative.
- [Direct package pinning may become redundant] -> Mitigation: Remove the explicit reference in a later dependency refresh when the transitive minimum is patched.
- [RavenDB query/load behavior may differ in custom entities] -> Mitigation: Regression tests run for static and non-static modes.

## Migration Plan

Restore dependencies, build the library, run the full test suite, and publish the package normally. No persistent data migration or API migration is required.
