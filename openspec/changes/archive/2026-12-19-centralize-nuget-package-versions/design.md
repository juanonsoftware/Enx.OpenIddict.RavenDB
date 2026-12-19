# Design

## Context

See proposal.md for the motivation. The repository currently has ten package references spread across three project files, with no existing central package file. MSBuild imports `Directory.Packages.props` automatically at the repository root.

## Goals / Non-Goals

**Goals:**
- Make package versions available in one repository-level file.
- Preserve every package identity and version currently declared.
- Preserve asset metadata on the polyfill and test runner packages.
- Verify restore and test behavior remain unchanged.

**Non-Goals:**
- Upgrade, downgrade, or remove packages.
- Add transitive package version locking or package source configuration.
- Change runtime, public API, or test behavior.

## Decisions

- Create `Directory.Packages.props` at the repository root with `ManagePackageVersionsCentrally` enabled and `PackageVersion` entries for the ten existing packages.
- Remove only `Version` attributes from project `PackageReference` elements. Keep all asset metadata unchanged.
- Use one version entry per package identity. RavenDB is represented once at version 7.2.7 even though both the library and test project reference it.
- Register `Directory.Packages.props` in solution items for discoverability, because `.slnx` already lists repository-wide configuration files.

## Risks / Trade-offs

- **Central package management may expose an undeclared package reference** → Restore all projects and build the solution after migration.
- **Version removal may accidentally change resolved packages** → Compare restore package lists and rerun the test suite.
- **Editing XML metadata may alter package behavior** → Preserve private/include asset metadata exactly.

## Migration Plan

1. Add the central package file and package versions.
2. Remove versions from project references.
3. Restore and run the focused test project.
4. Build the solution and confirm no package-management warnings or resolved-version changes.
5. Revert only the migration changes if validation fails and document the failure.
