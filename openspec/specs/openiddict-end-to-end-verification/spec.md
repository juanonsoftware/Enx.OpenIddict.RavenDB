# openiddict-end-to-end-verification Specification

## Purpose

Defines end-to-end verification scenarios that demonstrate the RavenDB provider works with a real ASP.NET Core OpenIddict server host.

The host is test-only; this capability does not require a consumer-facing sample application.

## Requirements

### Requirement: Authorization flows shall persist through the RavenDB stores
The provider SHALL support successful authorization-code-with-PKCE and client-credentials flows backed by RavenDB.

#### Scenario: Authorization code flow with PKCE
- **WHEN** the test host completes one successful authorization-code flow using required PKCE, a registered redirect URI, and a client with the required endpoint, grant, response-type, and scope permissions
- **THEN** the application, requested RavenDB-backed scope, authorization, and issued tokens SHALL be persisted and retrievable through the provider stores
- **AND** the scope SHALL be created through `IOpenIddictScopeManager`, and the test authorization handler SHALL create or reuse a valid permanent authorization for the client, subject, and granted scopes through `IOpenIddictAuthorizationManager`, then attach its identifier to the principal before sign-in
- **AND** interactive login SHALL use a deterministic test-only endpoint and sign-in-capable cookie scheme with ephemeral signing and encryption credentials

#### Scenario: Client credentials flow
- **WHEN** the test host completes one successful client-credentials flow with the required token-endpoint and grant permissions
- **THEN** the application and token SHALL be persisted and retrievable through RavenDB

### Requirement: Token lifecycle flows shall use RavenDB state
The provider SHALL support refresh, revocation, logout, and introspection behavior backed by RavenDB state. The test host SHALL use OpenIddict's default rolling refresh-token behavior without calling `DisableRollingRefreshTokens()` and SHALL use reference access tokens for introspection.

#### Scenario: Refresh, revocation, and introspection
- **WHEN** one successful test sequence obtains a refresh token from an authorization-code grant requesting the permitted `offline_access` scope, redeems it, revokes the resulting reference access token, and introspects it before and after revocation through a registered confidential test client with the required endpoint permissions and credentials
- **THEN** refresh SHALL persist a replacement token and make the redeemed token unusable, introspection SHALL report the access token active before revocation and inactive after revocation by consulting current server-side token state, and associated RavenDB relationships SHALL remain consistent
- **AND** the validation client SHALL use `UseIntrospection()` with the required client credentials and its HTTP transport SHALL route the introspection request to the test host without requiring an external service

#### Scenario: End-session logout
- **WHEN** one successful request reaches the enabled end-session endpoint with a valid ID token issued by the test server to the same client and user, plus a registered post-logout redirect URI, after test login through a sign-in/sign-out-capable cookie scheme
- **THEN** the cookie scheme SHALL sign out and the server SHALL return the configured end-session response and validated post-logout redirect

### Requirement: End-to-end scenarios shall cover index modes
Each successful integration flow SHALL run against both static-index and auto-index configurations using an isolated test database per mode. The same test cases SHALL be parameterized or otherwise reused across modes rather than duplicated as separate scenario variants.

#### Scenario: Static index mode
- **WHEN** integration scenarios run with static indexes enabled
- **THEN** the tested flows SHALL pass using deployed static indexes

#### Scenario: Auto-index mode
- **WHEN** integration scenarios run with static indexes disabled
- **THEN** the tested flows SHALL pass using RavenDB auto-indexes

### Requirement: The integration host shall remain test-only
The change SHALL keep the OpenIddict host and its test-only dependencies inside the test project.

#### Scenario: Consumer-facing sample boundary
- **WHEN** the change is implemented
- **THEN** it SHALL add integration test infrastructure but SHALL NOT add a runnable sample application project
