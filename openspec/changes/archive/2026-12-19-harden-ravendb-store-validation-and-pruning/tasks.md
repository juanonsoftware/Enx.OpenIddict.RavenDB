# Tasks

## 1. Token Pruning

- [x] 1.1 Update non-static token pruning to evaluate token status and associated authorization status consistently with static pruning, and verify the focused pruning tests pass.
- [x] 1.2 Add a regression test for old valid tokens associated with inactive authorizations, and verify it passes in static and non-static index modes.
- [x] 1.3 Verify pruning returns exactly the number of eligible tokens deleted, and verify the focused token-store test suite passes.

## 2. Scope Store Validation

- [x] 2.1 Add null-entity validation to scope create, delete, and update operations, and verify existing scope-store tests cover null inputs.
- [x] 2.2 Add null-or-empty identifier validation to scope ID and name lookups, and verify invalid-input tests pass.

## 3. Dependency Security

- [x] 3.1 Replace the vulnerable transitive cryptography package resolution with the patched 10.0.16 release and verify restore succeeds.
- [x] 3.2 Run the solution package vulnerability scan and verify no vulnerable packages remain.

## 4. Integration Verification

- [x] 4.1 Run the complete solution test suite and verify all tests pass.
- [x] 4.2 Validate the OpenSpec change and verify no proposal, spec, design, or tasks errors remain.
