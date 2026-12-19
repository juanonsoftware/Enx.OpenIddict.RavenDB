# Proposal

## Why

NuGet package versions are currently declared in individual project files across the solution. Centralizing them reduces version drift and gives maintainers one location to audit and update dependencies.

## What Changes

- Add a repository-root `Directory.Packages.props` file.
- Enable central package version management for the solution.
- Declare the existing package versions centrally while preserving their exact current values.
- Remove version attributes from `PackageReference` elements in the library, models, and test projects.
- Preserve package asset metadata for build-only and test runner dependencies.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

None. This is a build and dependency-management refactor with no runtime or public API behavior changes.

## Impact

- Affects `Directory.Build.props` descendants and all project files under `Sources/` and `UnitTests/`.
- Adds `Directory.Packages.props` as the central source of NuGet package versions.
- Does not change package identities or resolved versions.
