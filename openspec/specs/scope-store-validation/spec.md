# scope-store-validation Specification

## Purpose

Defines consistent validation behavior for scope-store entities and identifiers used by the OpenIddict integration.

## Requirements

### Requirement: Scope operations shall reject null entities
The system SHALL reject create, delete, and update operations when the scope entity is null.

#### Scenario: Null scope on create
- **WHEN** a caller passes a null scope to the create operation
- **THEN** the operation SHALL fail before storage is changed

#### Scenario: Null scope on delete or update
- **WHEN** a caller passes a null scope to delete or update
- **THEN** the operation SHALL fail before RavenDB session changes are made

### Requirement: Scope lookups shall reject empty identifiers
The system SHALL reject lookups when the supplied scope identifier, name, or resource is null or empty.

#### Scenario: Empty identifier lookup
- **WHEN** a caller supplies a null or empty identifier to an ID lookup
- **THEN** the operation SHALL reject the identifier

#### Scenario: Empty name lookup
- **WHEN** a caller supplies a null or empty name to a name lookup
- **THEN** the operation SHALL reject the name

#### Scenario: Empty resource lookup
- **WHEN** a caller supplies a null or empty resource to a resource lookup
- **THEN** the operation SHALL reject the resource

### Requirement: Scope lookups shall honor the configured index mode
The system SHALL execute name, names, and resource searches through the configured static-index or auto-index query path. ID lookups SHALL load by document ID and do not require a query index.

#### Scenario: Static indexes enabled
- **WHEN** static indexes are enabled and a scope is found by name, names, or resource
- **THEN** the lookup SHALL use the deployed scope static index

#### Scenario: Static indexes disabled
- **WHEN** static indexes are disabled and a scope is found by name, names, or resource
- **THEN** the lookup SHALL use the provider's auto-index query path

#### Scenario: Scope lookup by ID
- **WHEN** a caller finds a scope by document ID
- **THEN** the store SHALL load it by ID without requiring a static or auto query index

### Requirement: Scope generic queries shall reject null delegates
The system SHALL reject null query delegates passed to scope count or generic list/get operations with an argument-null error before querying RavenDB.

#### Scenario: Null count query
- **WHEN** a caller passes a null generic count query
- **THEN** the operation SHALL fail before querying RavenDB

#### Scenario: Null list or get query
- **WHEN** a caller passes a null generic list or get query
- **THEN** the operation SHALL fail before querying RavenDB

### Requirement: Scope name-list lookups shall handle empty inputs consistently
The system SHALL return no results for an empty or default names collection and reject null or empty names within a non-empty collection.

#### Scenario: Empty or default names collection
- **WHEN** a caller searches with an empty or default names collection
- **THEN** the operation SHALL return an empty result sequence

#### Scenario: Invalid name within collection
- **WHEN** a caller searches with a names collection containing a null or empty name
- **THEN** the operation SHALL reject the collection before querying RavenDB
