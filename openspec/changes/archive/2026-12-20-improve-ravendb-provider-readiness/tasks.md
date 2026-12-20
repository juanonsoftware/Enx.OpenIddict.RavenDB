# Tasks

## Execution and Dependencies

Tasks are not all independent. Dependencies are stated per task. Work may be parallelized only where tasks have no prerequisite relationship and use separate source/test files. In particular, custom pruning depends on custom entity fixtures; integration flows depend on the test host; full validation depends on all implementation tracks. README work is consolidated to avoid concurrent edits to the same file.

## 1. Scope Store Contract

- [x] 1.1 Route name, names, and resource searches through the configured query path; validate null/empty resources, invalid names, default/empty name collections, and null generic query delegates. Add focused tests and verify static-index and auto-index scope-store suites pass. Depends on: none.

## 2. Static-Index Parity

- [x] 2.1 Add application lookup parity tests for client ID, redirect URI, and post-logout redirect URI; verify identical RavenDB case-insensitive matching results with static and auto indexes. Depends on: none; use the application-store test class.
- [x] 2.2 Add authorization lookup parity tests for subject, application ID, status, type, and scopes, plus revoke and prune outcome assertions; verify identical observable results with static and auto indexes. Depends on: none; use the authorization-store test class.
- [x] 2.3 Add token lookup parity tests for subject, application ID, authorization ID, status, type, and reference ID, plus revoke outcome assertions; verify identical observable results with static and auto indexes. Depends on: none; use the token-store test class.
- [x] 2.4 Add scope name, names, and resource lookup parity tests; verify identical RavenDB case-insensitive matching results with static and auto indexes. Depends on: 1.1.
- [x] 2.5 Add custom derived entity fixtures and static-index tests through the actual DI replacement registrations, using a RavenDB test-driver fixture that deploys only the selected custom index types; verify each generic index supports the base lookup fields without deploying colliding default/custom index names together. Depends on: none.

## 3. Token Pruning and Relationships

- [x] 3.1 Add pruning cases for null, inactive, valid, and revoked token statuses with a missing authorization (no ID and dangling ID), the same statuses with a valid authorization, plus missing/equal/newer creation dates; assert the exact predicate and deleted count in both index modes. Depends on: 2.3 because these tests share the token-store test file.
- [x] 3.2 Test token creation/deletion patches and authorization deletion semantics; verify token create adds its ID, token delete removes it, authorization delete removes only the authorization, and no cascade is introduced. Depends on: 3.1 because these tests share the token/authorization store test files.
- [x] 3.3 Add a concurrent token relationship-patch test and verify concurrent creates/deletes do not silently lose unrelated token IDs. Depends on: 3.2.
- [x] 3.4 Add custom-entity revoke and prune tests, including a custom authorization and token configured together through DI; verify relationship patches and pruning results match default entities in both index modes. Depends on: 2.5 and 3.1.

## 4. Test-Only OpenIddict Host

- [x] 4.1 Add the ASP.NET Core shared-framework reference and centrally managed test-only references for `Microsoft.AspNetCore.TestHost`, `OpenIddict.Server.AspNetCore`, `OpenIddict.Validation.AspNetCore`, and `OpenIddict.Validation.SystemNetHttp`; use versions compatible with .NET 10 and OpenIddict 7.0.0, then verify restore succeeds. Depends on: none.
- [x] 4.2 Build a test-only ASP.NET Core `TestServer` host using the existing RavenDB test driver, scoped `IAsyncDocumentSession`, isolated database setup, explicit authorization/token/revocation/end-session/introspection endpoints and client permissions, a deterministic login endpoint backed by a sign-in/sign-out-capable cookie scheme, and ephemeral signing/encryption credentials. Configure the test authorization handler to create or reuse valid permanent authorizations through `IOpenIddictAuthorizationManager` and attach their IDs to principals; verify startup and teardown without external services or fixed secrets. Depends on: 4.1.
- [x] 4.3 Add one successful authorization-code flow with required PKCE (create and retrieve its RavenDB-backed scope through `IOpenIddictScopeManager`, create/reuse a permanent authorization for its client, subject, and scopes through `IOpenIddictAuthorizationManager`, and associate the authorization ID with the principal) and one successful client-credentials flow; verify persisted scope/application/authorization/token state through the provider stores. Depends on: 4.2.
- [x] 4.4 Add one successful lifecycle sequence that obtains a refresh token through authorization code with permitted `offline_access`, uses OpenIddict's default rolling behavior without calling `DisableRollingRefreshTokens()`, revokes the resulting reference access token using a registered confidential client with the required endpoint permissions and credentials, and verifies active-to-inactive state through a validation client configured with `UseIntrospection()` and credentials. Route its HTTP transport to the TestServer handler (or a test-only loopback host). Add one successful end-session path using an ID token issued by the test server to the same client and user, cookie sign-out, and registered post-logout redirect. Do not add invalid-request permutations or additional host-level error-path cases. Depends on: 4.2.
- [x] 4.5 Run the same four successful integration paths from 4.3-4.4 against isolated static-index and auto-index databases, reusing or parameterizing the cases rather than duplicating test logic; deploy the selected indexes before static-mode requests and verify the same protocol outcomes in both modes. Depends on: 4.3 and 4.4.

## 5. Consumer Documentation

- [x] 5.1 Update the README in one pass: exact NuGet package IDs; unchanged assembly and namespace identities; supported OpenIddict and RavenDB.Client ranges, compatible RavenDB Server versions, target frameworks, and the separate CI-tested baseline; host-owned `IDocumentStore` and scoped session setup; default/custom index deployment; and migration/rollback notes. Align documented compatibility with package dependency requirements and release-test evidence. Verify every code snippet compiles or is exercised by a test; keep sample-app exclusion explicit in this change's planning docs, not as consumer setup guidance. Depends on: none.

## 6. CI and Release Verification

- [x] 6.1 Update pull-request CI to run restore, Release build, tests, and `dotnet list package --vulnerable --include-transitive` against the baseline dependency versions; fail the job when a vulnerability is reported or a build/test fails. Keep tag-only packing and publishing dependent on successful tests. Depends on: 4.1.
- [x] 6.2 Run targeted store and integration suites, including both index modes, and verify all cases from tasks 1-4 pass. Depends on: 1.1, 2.1-2.5, 3.1-3.4, and 4.3-4.5.
- [x] 6.3 Run the Release build and pack all target frameworks; verify that packing succeeds. Depends on: 1.1-4.5, 5.1, and 6.1.
- [x] 6.4 Run strict OpenSpec validation and verify the proposal, all delta specs, design, and task dependencies are valid. Depends on: all preceding tasks.

## Workflow follow-up

- Archive the change after implementation and review are complete.
- Verify the archived change preserves the intended main specs.
