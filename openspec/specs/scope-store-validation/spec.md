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
The system SHALL reject lookups when the supplied scope identifier or name is null or empty.

#### Scenario: Empty identifier lookup
- **WHEN** a caller supplies a null or empty identifier to an ID lookup
- **THEN** the operation SHALL reject the identifier

#### Scenario: Empty name lookup
- **WHEN** a caller supplies a null or empty name to a name lookup
- **THEN** the operation SHALL reject the name
