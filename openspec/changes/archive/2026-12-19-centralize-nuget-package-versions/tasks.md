# Tasks

## 1. Central Package Configuration

- [x] 1.1 Create `Directory.Packages.props` at the repository root with central package management enabled and PackageVersion entries for all existing package identities and versions; verify the file parses and contains exactly the current package versions.
- [x] 1.2 Remove `Version` attributes from all `PackageReference` entries in the library, models, and test project files while preserving existing asset metadata; verify no project PackageReference still declares a version.
- [x] 1.3 Add `Directory.Packages.props` to the solution `/Solution Items/` folder if supported by the existing `.slnx` format; verify it appears in solution configuration.

## 2. Verification

- [x] 2.1 Restore and build the solution; verify there are no central-package or missing-package errors and no package warnings.
- [x] 2.2 Run the existing unit test project; verify the test target completes successfully.
- [x] 2.3 Inspect the final package-reference diff and resolved restore output; verify package identities and versions are unchanged and only package declarations moved centrally.

## Workflow follow-up

- Archive the change after implementation and verification are complete.
- Verify the archived change is listed and the active change is removed.
