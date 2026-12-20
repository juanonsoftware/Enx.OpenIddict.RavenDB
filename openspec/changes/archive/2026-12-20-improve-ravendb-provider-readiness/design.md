# Design

## Context

The provider already implements the four OpenIddict 7.x core store contracts and supports custom entity inheritance, static indexes, pruning, revocation, and RavenDB optimistic concurrency.

The remaining gaps are concrete:

- `FindByNameAsync` bypasses `ScopeQuery`, so it ignores `UseStaticIndexes`.
- The README installation command should use the NuGet IDs `GdNetEnx.OpenIddict.RavenDB` and `GdNetEnx.OpenIddict.RavenDB.Models` without changing the public namespaces or assembly names from `Enx.OpenIddict.RavenDB` and `Enx.OpenIddict.RavenDB.Models`.
- Static-index deployment is documented only by manually constructing each index.
- Scope resource/name-list and generic query paths do not validate every argument consistently; default `ImmutableArray<string>` input also needs defined behavior.
- Custom entities have DI registration tests but no store-level static-index parity tests.
- Integration tests do not demonstrate a real ASP.NET Core OpenIddict server host.
- The integration scenarios do not yet define the required server endpoints, client permissions, refresh-token policy, scope-store coverage, or the HTTP path used to prove revocation through introspection.
- There is no sample application in this change; integration hosting is test-only.

See proposal.md for motivation.

## Goals / Non-Goals

**Goals:**

- Preserve the existing public store interfaces and valid-operation behavior.
- Make static-index and auto-index paths produce equivalent query results.
- Provide clear document-store, async-session, and index deployment setup.
- Verify real OpenIddict flows in both index modes.
- Make 1.0 release requirements explicit and testable.
- Keep integration scaffolding confined to the test project.

**Non-Goals:**

- Adding a new OpenIddict entity or store category.
- Changing the persisted document format as part of this readiness change.
- Replacing OpenIddict managers or introducing a separate server framework.
- Creating a sample application or consumer-facing demo host.
- Performing a broad dependency upgrade unrelated to compatibility or security.

## Decisions

### Route query-based scope searches through the configured query helper

Name, names, and resource searches will use the configured scope query selection helper. ID lookup remains a direct document load and does not require an index. Null/empty resources and null generic query delegates will fail before RavenDB is queried; an empty or default names collection returns no results, while null/empty elements are rejected.

Alternatives considered:

- Leave `FindByNameAsync` on an auto-index query: rejected because it can bypass the configured static index.
- Remove static-index support: rejected because it is a documented production option.

### Keep static-index deployment explicit

This change will not add an automatic index-deployment API or take ownership of `IDocumentStore` initialization. Static indexes remain an optional RavenDB setup step. The implementation and README will use RavenDB's existing `IndexCreation.CreateIndexes` or `ExecuteAsync` APIs.

Default entities use `ApplicationIndex<OpenIddictRavenDBApplication>`, `AuthorizationIndex<OpenIddictRavenDBAuthorization>`, `ScopeIndex<OpenIddictRavenDBScope>`, and `TokenIndex<OpenIddictRavenDBToken>`. Custom entities use the corresponding generic index with the replacement derived type. `UseStaticIndexes` controls whether stores query these index types; it does not deploy them.

Static-index parity means identical observable results, not that every operation is backed by a static index. Direct ID loads, caller-supplied generic queries, and the current revoke methods use document/session queries rather than the dedicated static-index helpers. With static indexes enabled, pruning uses the token static index to select old tokens, then loads each linked authorization by ID before evaluating its status; this also supports custom derived authorization collections.

Lookup parity follows RavenDB's case-insensitive string comparison behavior. Tests verify that static-index and auto-index modes return the same results for case variants of client IDs, redirect URIs, scope names, and token reference IDs. The provider does not add a client-side ordinal comparison filter; OpenIddict's additional filtering remains disabled, so RavenDB query semantics determine the result.

Custom-entity index tests will use the actual DI replacement registrations. At least one combined custom authorization/token case will verify relationship updates and pruning, as the token index reads authorization status as part of the pruning predicate.

Alternatives considered:

- Deploy indexes automatically during every store registration: rejected because DI construction may happen without a usable live RavenDB connection.
- Add a package-owned startup helper: rejected as unnecessary public API; host startup code can use RavenDB's standard index deployment APIs.

### Keep session ownership with the host application

The provider will continue to consume a scoped `IAsyncDocumentSession`; it will not own or replace `IDocumentStore` lifecycle. The README will show the required registration:

`builder.Services.AddScoped(provider => provider.GetRequiredService<IDocumentStore>().OpenAsyncSession());`

Missing session registration should fail through normal dependency-injection resolution rather than silently opening a separate store or session. A singleton session is not supported.

Alternatives considered:

- Have the package create and initialize `IDocumentStore`: rejected because it duplicates application infrastructure ownership.
- Register singleton sessions: rejected because RavenDB sessions are request/operation scoped.

### Verify relationships without changing their contract

Pruning and revocation changes will preserve existing method signatures and status constants. Existing relationship behavior is:

- Creating a token with an authorization ID patches the authorization's `Tokens` list.
- Deleting a token removes its ID from that list.
- Deleting an authorization removes only the authorization document.
- An old token whose authorization is absent (no authorization ID or dangling ID) is pruned regardless of token status, because the current predicate considers a missing authorization non-valid.

The pruning eligibility is exactly: `CreationDate < threshold` AND (`Status` is neither inactive nor valid OR authorization status is not valid). A missing creation date is not older than the threshold and is retained. The static and auto-index paths must implement the same predicate and report the number deleted.

This change will test that behavior for static and auto-index modes and custom entities. It will not add cascade deletion or reinterpret the authorization `Tokens` list as a complete foreign-key constraint.

Alternatives considered:

- Cascade delete every related token when deleting an authorization: deferred because it is a behavioral change not required by the existing store contract and would require explicit custom-token and concurrency semantics.
- Remove the authorization `Tokens` relationship list: rejected because it is already used by pruning and persisted state.

### Use integration tests as the release gate

The test host will be a test-only `WebApplication`/`TestServer` fixture using the existing RavenDB embedded test driver and a real ASP.NET Core OpenIddict server configuration. The test project will reference the ASP.NET Core shared framework and add `Microsoft.AspNetCore.TestHost`, `OpenIddict.Server.AspNetCore`, `OpenIddict.Validation.AspNetCore`, and `OpenIddict.Validation.SystemNetHttp` as test-only dependencies, all on versions compatible with the project's .NET 10 target and OpenIddict 7.0.0. No sample project or production host is created. Store unit tests remain fast contract checks; integration tests cover complete grant and lifecycle behavior.

The host will explicitly enable authorization, token, revocation, end-session, and introspection endpoints and the authorization-code, client-credentials, and refresh-token grants used by tests. It will require PKCE for authorization-code exchanges. Test applications and scopes will be created through OpenIddict managers with the endpoint, grant-type, response-type, scope, redirect-URI, and post-logout-redirect permissions needed by each flow. The authorization-code client will also be permitted to request `offline_access` for the refresh-token scenario. The test authorization handler will create or reuse a valid permanent authorization for the client, subject, and granted scopes through `IOpenIddictAuthorizationManager`, then attach its identifier to the principal before sign-in; scopes will be created through `IOpenIddictScopeManager`. A deterministic test-only login endpoint will authenticate through a sign-in/sign-out-capable cookie scheme. Signing and encryption credentials will be ephemeral, and no external identity provider or fixed secret is required.

The host integration suite is deliberately limited to one successful representative path for each of four flows: authorization code with PKCE (including retrieval of its requested RavenDB-backed scope), client credentials, a refresh/revocation/introspection sequence, and end-session logout. The lifecycle path will obtain a refresh token through authorization code with permitted `offline_access`, redeem it using OpenIddict's default rolling behavior (without calling `DisableRollingRefreshTokens()`), revoke the resulting reference access token, and verify introspection changes from active to inactive. A registered confidential test client with the required endpoint permissions and credentials will call the revocation endpoint; the validation client will use `UseIntrospection()` with configured credentials. Its HTTP transport must route to the TestServer handler (or a test-only loopback host), since local signature validation alone does not demonstrate current store-backed revocation state. Logout will use an ID token issued by the test server to the same client and user, plus a registered post-logout redirect URI, exercise cookie sign-out, and assert the end-session response and redirect.

The same four successful paths will run against isolated static-index and auto-index databases, preferably by parameterizing or reusing the test cases rather than duplicating them. No invalid-redirect/PKCE permutations or additional host-level error-path cases are included. Scope validation, token relationship edge cases, pruning, and custom entities remain covered by focused store tests; custom entity indexes still use one configured type per store kind per database because bundled indexes have fixed names. Discovery, device flows, and a consumer-facing sample application are explicitly out of scope.

Alternatives considered:

- Validate only store methods: rejected because it does not demonstrate interoperability with OpenIddict managers and handlers.
- Require an external RavenDB cluster for CI: rejected because it would reduce local and CI reproducibility.

### Correct release identity and compatibility documentation

The README and package metadata will distinguish NuGet package IDs from code identities:

- NuGet package IDs: `GdNetEnx.OpenIddict.RavenDB` and `GdNetEnx.OpenIddict.RavenDB.Models`.
- Assembly names: `Enx.OpenIddict.RavenDB.dll` and `Enx.OpenIddict.RavenDB.Models.dll`.
- Root namespaces and public C# namespaces: `Enx.OpenIddict.RavenDB` and `Enx.OpenIddict.RavenDB.Models`.

`PackageId` may differ from `AssemblyName` and `RootNamespace`; this change must not rename source namespaces or public types. The project files declare the exact package IDs, and a test checks the compiled assembly names and namespaces. Pull-request CI verifies restore, build, tests, and vulnerability status against the baseline dependencies; the tag-only publish job packs and publishes packages after tests pass. CI does not run a separate compatibility matrix or unpack generated packages for an artifact identity check. Compatibility documentation will distinguish the current CI-tested baseline (OpenIddict 7.0.0 and RavenDB.Client 7.1.12) from the supported version ranges, list compatible RavenDB Server versions and target frameworks, and remain within the package's published dependency requirements and release-test evidence.

## Risks / Trade-offs

- [Static-index deployment remains manual] -> Mitigation: Document exact default/custom calls and test that deployment completes before store operations.
- [Static-index deployment timing differs across hosting models] -> Mitigation: Document startup-only deployment and fail startup when deployment throws.
- [Custom entity indexes may not match custom collection names] -> Mitigation: Reuse generic index types and test derived entity registration.
- [RavenDB string comparisons are case-insensitive] -> Mitigation: Document and test this behavior consistently in static-index and auto-index modes; consumers must account for it when choosing identifier casing.
- [All generic index types currently expose fixed index names, so deploying default and custom mappings for the same entity kind in one database can collide] -> Mitigation: Test one configured entity type per kind per database and document that replacement entities, not parallel default/custom mappings, are the supported deployment model.
- [A TestServer's in-memory HTTP transport may not be used automatically by the validation introspection client] -> Mitigation: Explicitly route its HTTP handler to TestServer (or use a test-only loopback host) and assert that the introspection request reaches the server.
- [End-to-end tests may be slower than store tests] -> Mitigation: Keep store unit suites separate and run integration scenarios in a focused test class.
- [Relationship patches can fail if the authorization document changes concurrently] -> Mitigation: Preserve RavenDB optimistic concurrency and add targeted concurrency tests.
- [A 1.0 package name or compatibility change could surprise users] -> Mitigation: No API break or package rename is proposed; documentation only aligns existing identities.

## Migration Plan

This change does not require a document migration or a public API migration.

Deployments that enable static indexes must deploy the default or custom index types before accepting traffic. Existing packages retain their package identities and persisted entity document shape. No rollback data migration is required; removing a static-index option returns the provider to the auto-index path.
