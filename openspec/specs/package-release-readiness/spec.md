# package-release-readiness Specification

## Purpose

Defines package identity and release artifacts needed for a supportable 1.0 RavenDB OpenIddict provider.

## Requirements

### Requirement: Package documentation shall use the published package identity
Consumer-facing documentation SHALL identify the exact NuGet package IDs and distinguish them from assembly names and C# namespaces.

#### Scenario: Main package installation
- **WHEN** a consumer follows the installation instructions
- **THEN** the documented command SHALL install the package published by this repository

#### Scenario: Direct models reference
- **WHEN** a consumer needs entity types outside the server package
- **THEN** the documentation SHALL identify `GdNetEnx.OpenIddict.RavenDB.Models` and preserve `Enx.OpenIddict.RavenDB.Models` as the assembly/namespace

#### Scenario: Package and namespace separation
- **WHEN** a consumer installs the main package or references public types
- **THEN** installation SHALL use `GdNetEnx.OpenIddict.RavenDB` while C# imports and public types SHALL remain in `Enx.OpenIddict.RavenDB` or `Enx.OpenIddict.RavenDB.Models`

### Requirement: Release documentation shall declare compatibility
The package SHALL document supported OpenIddict and RavenDB.Client version ranges, compatible RavenDB Server versions, and target frameworks for each release line. Documentation SHALL distinguish supported ranges from the exact versions exercised by CI and SHALL agree with the dependency requirements published in the NuGet package.

#### Scenario: Consumer compatibility review
- **WHEN** a consumer reviews package requirements
- **THEN** the README or release notes SHALL state the supported OpenIddict and RavenDB.Client ranges, compatible RavenDB Server versions, and netstandard2.0/netstandard2.1/net8.0/net10.0 target-framework compatibility

#### Scenario: Tested baseline is distinguished from supported range
- **WHEN** a consumer reviews the compatibility information
- **THEN** the documentation SHALL identify OpenIddict 7.0.0 and RavenDB.Client 7.1.12 as the current CI-tested baseline without implying that those exact versions are the complete supported range
- **AND** the documented compatibility SHALL not exceed the versions and server combinations verified by the project's release checks

### Requirement: Data migration changes shall be documented
The provider SHALL document persistent document or index changes that require consumer migration.

#### Scenario: Schema or index upgrade
- **WHEN** a release changes document shape or index requirements
- **THEN** the release notes SHALL describe upgrade and rollback steps
