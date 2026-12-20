# ravendb-static-indexing Specification

## Purpose

Defines observable static-index behavior for RavenDB-backed OpenIddict stores so default and custom entities work consistently in production.

## Requirements

### Requirement: Static indexes shall cover the indexed store searches
When static indexes are enabled, each bundled index SHALL expose the fields used by the store's corresponding dedicated search methods.

#### Scenario: Default entity lookup
- **WHEN** static indexes are enabled and the application uses default entity types
- **THEN** client ID and redirect URI searches; authorization subject, application ID, status, type, and scope searches; scope name and resource searches; and token subject, application ID, authorization ID, status, type, and reference ID searches SHALL return the same matches as auto-index mode; token pruning SHALL use creation date, token status, and authorization status consistently

#### Scenario: RavenDB string comparison semantics
- **WHEN** a lookup compares client IDs, redirect URIs, scope names, or token reference IDs
- **THEN** static-index and auto-index modes SHALL return the same results according to RavenDB's case-insensitive string comparison behavior

#### Scenario: Custom entity lookup
- **WHEN** static indexes are enabled and the application replaces an entity with a custom derived type
- **THEN** the corresponding static index SHALL support the store's base lookup fields through the configured DI replacement registrations

#### Scenario: Direct ID and generic query operations
- **WHEN** a store loads by document ID or accepts a generic caller-supplied LINQ query
- **THEN** it SHALL preserve the same result behavior in static and auto-index modes, without requiring the dedicated static index to serve that operation

#### Scenario: Custom authorization and token indexes
- **WHEN** custom authorization and token entities are configured together
- **THEN** their indexes SHALL support token-authorization relationship updates and pruning without requiring default and custom index mappings with the same fixed name to coexist

### Requirement: Static index deployment shall be explicit
The provider SHALL document deployment of the bundled static indexes using RavenDB's standard index deployment APIs.

#### Scenario: Default entity deployment
- **WHEN** the application enables static indexes for default entities
- **THEN** it SHALL be able to deploy the four default entity index types before serving requests

#### Scenario: Custom entity deployment
- **WHEN** the application enables static indexes for custom entities
- **THEN** it SHALL be able to deploy or configure indexes for each replacement entity type

#### Scenario: One replacement entity per store kind
- **WHEN** an application replaces a default entity type with a custom derived type
- **THEN** deployment instructions and tests SHALL use the selected entity mapping for that store kind and SHALL NOT require default and custom indexes with the same fixed index name to coexist in one database
