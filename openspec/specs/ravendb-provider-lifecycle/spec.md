# ravendb-provider-lifecycle Specification

## Purpose

Defines registration and startup requirements for using RavenDB-backed OpenIddict stores with scoped sessions and optionally deployed static indexes.

## Requirements

### Requirement: RavenDB session setup shall be documented
The provider SHALL document how to register and scope an asynchronous RavenDB document session for store consumers.

#### Scenario: Valid scoped session
- **WHEN** an application registers one asynchronous session per dependency-injection scope
- **THEN** the OpenIddict stores SHALL resolve and persist entities through that session

#### Scenario: Missing session registration
- **WHEN** an application configures the provider without registering the required session service
- **THEN** dependency resolution SHALL identify the missing RavenDB session dependency

### Requirement: Static index deployment shall be available at startup
The provider SHALL clearly document a host startup mechanism for deploying static indexes before serving requests that require them.

#### Scenario: Startup deployment
- **WHEN** the application uses static indexes and starts the provider
- **THEN** all required default or custom indexes SHALL be deployed before normal store operations begin

#### Scenario: Deployment failure
- **WHEN** the host's explicit RavenDB index deployment call fails
- **THEN** the deployment exception SHALL be surfaced to the host and SHALL NOT be swallowed by the provider

#### Scenario: Query before index deployment
- **WHEN** a store query requires a configured static index that has not been deployed
- **THEN** the RavenDB query failure SHALL propagate without silently switching to an auto-index or returning a success-shaped empty result
