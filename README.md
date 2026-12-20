# GdNetEnx.OpenIddict.RavenDB

RavenDB storage provider for [OpenIddict](https://github.com/openiddict/openiddict-core) — the flexible, standards-compliant OpenID Connect/OAuth 2.0 server framework for ASP.NET Core.

[![NuGet](https://img.shields.io/nuget/v/GdNetEnx.OpenIddict.RavenDB.svg)](https://www.nuget.org/packages/GdNetEnx.OpenIddict.RavenDB)
[![CI](https://github.com/juanonsoftware/Enx.OpenIddict.RavenDB/actions/workflows/dotnet.yml/badge.svg)](https://github.com/juanonsoftware/Enx.OpenIddict.RavenDB/actions/workflows/dotnet.yml)
[![codecov](https://codecov.io/gh/juanonsoftware/Enx.OpenIddict.RavenDB/graph/badge.svg?token=3EKSCB86VR)](https://codecov.io/gh/juanonsoftware/Enx.OpenIddict.RavenDB)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

> **Repository moved:** This project is now maintained at [juanonsoftware/Enx.OpenIddict.RavenDB](https://github.com/juanonsoftware/Enx.OpenIddict.RavenDB).

## Overview

`Enx.OpenIddict.RavenDB` implements all four OpenIddict core store interfaces backed by RavenDB, enabling you to use a document-oriented database as the persistence layer for your OpenID Connect / OAuth 2.0 server.

| OpenIddict entity | Store implemented |
|---|---|
| Application | `OpenIddictRavenDBApplicationStore<T>` |
| Authorization | `OpenIddictRavenDBAuthorizationStore<T>` |
| Scope | `OpenIddictRavenDBScopeStore<T>` |
| Token | `OpenIddictRavenDBTokenStore<T>` |

## Requirements

| Compatibility area | Supported range |
|---|---|
| Target frameworks | `netstandard2.0`, `netstandard2.1`, `net8.0`, `net10.0` |
| OpenIddict | `>= 7.0.0` and `< 8.0.0` |
| RavenDB.Client | `>= 7.1.12` and `< 8.0.0` |
| RavenDB Server | `>= 7.1.12` and `< 8.0.0`, compatible with the selected RavenDB.Client release |

The published package dependencies establish the lower bounds above. CI compiles all target frameworks and runs tests against the baseline versions below.

### CI-tested baseline

The current CI-tested baseline is OpenIddict 7.0.0 and RavenDB.Client 7.1.12. Integration tests use RavenDB.TestDriver 7.1.12, which runs the matching embedded RavenDB Server version. CI does not run a separate compatibility matrix for other dependency versions.

## Installation

```shell
dotnet add package GdNetEnx.OpenIddict.RavenDB
```

The models package is included transitively. If you need to reference the entity types directly from another project, install:

```shell
dotnet add package GdNetEnx.OpenIddict.RavenDB.Models
```

The NuGet package IDs intentionally differ from their code identities:

| NuGet package ID | Assembly | C# namespace |
|---|---|---|
| `GdNetEnx.OpenIddict.RavenDB` | `Enx.OpenIddict.RavenDB.dll` | `Enx.OpenIddict.RavenDB` |
| `GdNetEnx.OpenIddict.RavenDB.Models` | `Enx.OpenIddict.RavenDB.Models.dll` | `Enx.OpenIddict.RavenDB.Models` |

## Getting started

### 1. Configure RavenDB

The host owns the singleton `IDocumentStore` and its lifetime. Register one asynchronous session per dependency-injection scope; the provider consumes this session and does not create or dispose the document store:

```csharp
using Raven.Client.Documents;
using Raven.Client.Documents.Session;

builder.Services.AddSingleton<IDocumentStore>(_ =>
{
    var store = new DocumentStore
    {
        Urls = ["http://localhost:8080"],
        Database = "MyApp"
    };
    store.Initialize();
    return store;
});

builder.Services.AddScoped<IAsyncDocumentSession>(provider =>
    provider.GetRequiredService<IDocumentStore>().OpenAsyncSession());
```

### 2. Register OpenIddict with the RavenDB provider

```csharp
using Enx.OpenIddict.RavenDB;
using Microsoft.Extensions.DependencyInjection;

builder.Services.AddOpenIddict()
    .AddCore(options =>
    {
        options.UseRavenDB();
    })
    .AddServer(options =>
    {
        // ... your server configuration
    });
```

### 3. (Optional) Use static indexes

By default the stores rely on RavenDB auto-indexes. To use static indexes, enable the option and deploy the indexes during startup before accepting requests. Index deployment errors should fail startup; the provider does not deploy indexes or silently fall back to auto-indexes.

```csharp
using Enx.OpenIddict.RavenDB.Indexes;
using Enx.OpenIddict.RavenDB.Models;
using Raven.Client.Documents.Indexes;

builder.Services.AddOpenIddict()
    .AddCore(options =>
    {
        options.UseRavenDB(ravendb =>
        {
            ravendb.Configure(o => o.UseStaticIndexes = true);
        });
    });
```

```csharp
var store = app.Services.GetRequiredService<IDocumentStore>();
IndexCreation.CreateIndexes(
[
    new ApplicationIndex<OpenIddictRavenDBApplication>(),
    new AuthorizationIndex<OpenIddictRavenDBAuthorization>(),
    new ScopeIndex<OpenIddictRavenDBScope>(),
    new TokenIndex<OpenIddictRavenDBToken>()
], store);
```

For custom entities, deploy the index for each selected replacement type instead of its default type. For example:

```csharp
IndexCreation.CreateIndexes([new ApplicationIndex<MyApplication>()], store);
```

Each store kind has a fixed index name. Use only one selected entity type per store kind in a database; do not deploy the default and custom index for that kind side by side.

## Custom entities

All entity types are extensible. Inherit from the base model, then tell OpenIddict to use your custom type:

```csharp
public class MyApplication : OpenIddictRavenDBApplication
{
    public string? Tenant { get; set; }
}
```

```csharp
builder.Services.AddOpenIddict()
    .AddCore(options =>
    {
        options.UseRavenDB(ravendb =>
        {
            ravendb.ReplaceDefaultApplicationEntity<MyApplication>();
        });
    });
```

The same pattern applies to `ReplaceDefaultAuthorizationEntity<T>`, `ReplaceDefaultScopeEntity<T>`, and `ReplaceDefaultTokenEntity<T>`.

## Entity models

| Model | Key properties |
|---|---|
| `OpenIddictRavenDBApplication` | ApplicationType, ClientId, ClientSecret, ConsentType, DisplayName, DisplayNames, JsonWebKeySet, Permissions, PostLogoutRedirectUris, Properties, RedirectUris, Requirements, Settings, Type |
| `OpenIddictRavenDBAuthorization` | ApplicationId, CreationDate, Properties, Scopes, Tokens, Status, Subject, Type |
| `OpenIddictRavenDBScope` | Name, DisplayName, DisplayNames, Description, Descriptions, Properties, Resources |
| `OpenIddictRavenDBToken` | ApplicationId, AuthorizationId, CreationDate, ExpirationDate, Payload, Properties, RedemptionDate, ReferenceId, Status, Subject, Type |

## Upgrading and rollback

This release does not change the persisted entity document shape and requires no document migration. If static indexes are enabled, deploy the index types matching the configured entity types before serving traffic. A deployment failure should stop startup rather than be ignored.

To roll back to auto-index queries, set `UseStaticIndexes = false`; existing documents remain usable and need no rollback migration. If reverting to an older package, keep the same entity types and follow that release's index requirements. Future document-shape or index changes that require migration will be documented in the corresponding release notes.

## Roadmap

The library is currently in pre-release. Consult the compatibility table above and the release notes for supported package versions and upgrade guidance.

Contributions to the test suite are especially welcome.

## Contributing

Contributions are welcome. Please open an issue before submitting a pull request for significant changes.

## License

This project is licensed under the [MIT License](LICENSE). Copyright © 2026 Jean-François Pustay.
