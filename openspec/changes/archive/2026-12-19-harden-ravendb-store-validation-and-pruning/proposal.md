# Proposal

## Why

The RavenDB token pruning path could retain or delete the wrong tokens when static indexes were disabled, and the scope store did not consistently reject invalid inputs. The project also currently exposes a high-severity vulnerability through a transitive cryptography package, so dependency and store behavior improvements are needed together.

## What Changes

- Align non-static token pruning behavior with static-index pruning semantics.
- Report the exact number of tokens deleted by non-static pruning.
- Align scope-store null and identifier validation with the other OpenIddict stores.
- Add a regression test for pruning valid tokens whose authorization is inactive.
- Upgrade the transitive `Microsoft.Bcl.Cryptography` dependency to a patched 10.x release.

## Capabilities

### New Capabilities

- `token-pruning`: Defines observable token pruning behavior across static and non-static indexing modes.
- `scope-store-validation`: Defines consistent invalid-input behavior for scope-store operations.

### Modified Capabilities

None.

## Impact

Affected code includes the token and scope stores, the test suite, and the main library package dependencies. The change preserves the public OpenIddict store APIs and introduces no intentional response or configuration format changes.
