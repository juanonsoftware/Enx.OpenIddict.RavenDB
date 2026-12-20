# Proposal

## Why

The provider implements the complete OpenIddict 7.x application, authorization, scope, and token store contracts, but production adoption is still held back by inconsistent static-index behavior, incomplete lifecycle guidance, package-name ambiguity, and insufficient end-to-end verification.

The change will turn the existing store implementation into a predictable and supportable production package without changing its public store contracts or persisted document shape.

## What Changes

- Fix package and configuration documentation so NuGet installation IDs use `GdNetEnx.OpenIddict.RavenDB` and `GdNetEnx.OpenIddict.RavenDB.Models`, while public namespaces, assembly names, and source references remain `Enx.OpenIddict.RavenDB` and `Enx.OpenIddict.RavenDB.Models`.
- Route query-based scope searches (name, names, and resource) through the configured RavenDB query/index path; keep ID lookup as a direct document load.
- Add static-index parity coverage for default entities across lookup, revoke, and prune paths, including RavenDB's case-insensitive string matching behavior.
- Add custom-entity coverage for derived application, authorization, scope, and token types through the configured DI registrations.
- Document scoped `IAsyncDocumentSession` registration and explicit static-index deployment; do not introduce a new document-store lifecycle ownership model.
- Complete scope-store validation for entity arguments, resource/name inputs, default/empty name collections, and generic query delegates.
- Verify authorization/token relationship behavior and pruning edge cases without changing the persisted relationship model or adding undocumented cascade semantics.
- Add a focused ASP.NET Core OpenIddict integration suite with one successful path each for authorization code with PKCE (including scope persistence), client credentials, refresh/revocation/introspection, and logout; run the same paths in both index modes.
- Document supported OpenIddict, RavenDB.Client, RavenDB Server, and target-framework versions separately from the versions exercised by CI.
- Keep the runnable host test-only; this change does not create a consumer-facing sample application.

## Capabilities

### New Capabilities

- `ravendb-static-indexing`: Defines consistent static-index behavior for default and custom RavenDB entities.
- `ravendb-provider-lifecycle`: Defines host-owned document-store/session setup and explicit static-index deployment behavior.
- `openiddict-end-to-end-verification`: Defines integration scenarios that verify the provider in real ASP.NET Core OpenIddict flows.
- `package-release-readiness`: Defines package identity, documentation, compatibility, migration, and release verification.

### Modified Capabilities

- `scope-store-validation`: Scope resource and name lookups must use the configured query/index path and remain consistent for invalid inputs.
- `token-pruning`: Pruning behavior must remain consistent for static and auto indexes, custom entities, missing authorization documents, and returned deletion counts.

## Impact

Affected areas include the RavenDB stores and static indexes, dependency-injection extensions and options, README/package documentation, unit and integration tests, and CI release verification.

The public OpenIddict store interfaces remain unchanged. No breaking API or persistent document format change is planned.
