# token-pruning Specification

## Purpose

Defines how the provider prunes expired tokens consistently whether static RavenDB indexes are enabled or disabled.

## Requirements

### Requirement: Token pruning shall consider token and authorization status
The system SHALL prune an old token when its status is neither inactive nor valid, or when its associated authorization is not valid.

#### Scenario: Valid token with inactive authorization
- **WHEN** a token is older than the pruning threshold, has valid status, and its authorization is inactive
- **THEN** the system SHALL delete the token

#### Scenario: Valid token with valid authorization
- **WHEN** a token is older than the pruning threshold, has valid status, and its authorization is valid
- **THEN** the system SHALL retain the token

#### Scenario: Missing authorization
- **WHEN** a token is older than the pruning threshold and has no associated authorization
- **THEN** the system SHALL apply the token status rule and prune it unless the token status is inactive or valid

### Requirement: Token pruning shall return the deleted token count
The system SHALL return a count containing the number of tokens deleted by the pruning operation.

#### Scenario: Mixed token set
- **WHEN** pruning is performed for a set containing both eligible and retained tokens
- **THEN** the returned count SHALL equal the number of eligible tokens deleted
