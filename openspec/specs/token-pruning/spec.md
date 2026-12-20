# token-pruning Specification

## Purpose

Defines how the provider prunes expired tokens consistently whether static RavenDB indexes are enabled or disabled.

## Requirements

### Requirement: Token pruning shall consider token and authorization status
The system SHALL prune a token only when its creation date is earlier than the supplied threshold and either its status is neither inactive nor valid or its associated authorization is not valid.

#### Scenario: Valid token with inactive authorization
- **WHEN** a token is older than the pruning threshold, has valid status, and its authorization is inactive
- **THEN** the system SHALL delete the token

#### Scenario: Valid token with valid authorization
- **WHEN** a token is older than the pruning threshold, has valid status, and its authorization is valid
- **THEN** the system SHALL retain the token

#### Scenario: Missing authorization
- **WHEN** a token is older than the pruning threshold and has no authorization ID or its authorization document is missing
- **THEN** the system SHALL prune the token regardless of its token status because no valid associated authorization exists

#### Scenario: Custom token entity
- **WHEN** pruning is performed for a custom token entity in either index mode
- **THEN** the system SHALL apply the same token and authorization status rules

#### Scenario: Token at or after threshold
- **WHEN** a token has no creation date or its creation date is equal to or later than the pruning threshold
- **THEN** the system SHALL retain the token regardless of token or authorization status

### Requirement: Token pruning shall return the deleted token count
The system SHALL return a count containing the number of tokens deleted by the pruning operation.

#### Scenario: Mixed token set
- **WHEN** pruning is performed for a set containing both eligible and retained tokens
- **THEN** the returned count SHALL equal the number of eligible tokens deleted
