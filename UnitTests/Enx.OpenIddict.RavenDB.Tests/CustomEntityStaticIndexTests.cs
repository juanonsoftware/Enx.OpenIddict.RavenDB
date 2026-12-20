using System.Collections.Immutable;
using Enx.OpenIddict.RavenDB.Indexes;
using Enx.OpenIddict.RavenDB.Models;
using Microsoft.Extensions.DependencyInjection;
using Raven.Client.Documents;
using Raven.Client.Documents.Indexes;
using Raven.Client.Documents.Session;
using Raven.Embedded;
using Raven.TestDriver;

namespace Enx.OpenIddict.RavenDB.Tests;

public class CustomEntityStaticIndexTests : RavenTestDriver
{
    static CustomEntityStaticIndexTests()
    {
        ConfigureServer(new TestServerOptions
        {
            Licensing = new ServerOptions.LicensingOptions
            {
                ThrowOnInvalidOrMissingLicense = false
            }
        });
    }

    protected override void SetupDatabase(IDocumentStore documentStore)
    {
        IndexCreation.CreateIndexes([
            new ApplicationIndex<CustomApplication>(),
            new AuthorizationIndex<CustomAuthorization>(),
            new ScopeIndex<CustomScope>(),
            new TokenIndex<CustomToken>()
        ], documentStore);
    }

    [Fact]
    public async Task CustomEntityStoresShouldSupportBaseLookupFieldsThroughStaticIndexes()
    {
        using var documentStore = GetDocumentStore();
        using var session = documentStore.OpenAsyncSession();
        var suffix = Guid.NewGuid().ToString();

        var services = new ServiceCollection();
        services.AddOptions();
        services.Configure<OpenIddictRavenDBOptions>(options => options.UseStaticIndexes = true);
        services.AddScoped<IAsyncDocumentSession>(_ => session);
        services.AddOpenIddict()
            .AddCore()
            .UseRavenDB(builder =>
            {
                builder.ReplaceDefaultApplicationEntity<CustomApplication>();
                builder.ReplaceDefaultAuthorizationEntity<CustomAuthorization>();
                builder.ReplaceDefaultScopeEntity<CustomScope>();
                builder.ReplaceDefaultTokenEntity<CustomToken>();
            });

        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();

        var applicationStore =
            scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationStore<CustomApplication>>();
        var authorizationStore =
            scope.ServiceProvider.GetRequiredService<IOpenIddictAuthorizationStore<CustomAuthorization>>();
        var scopeStore =
            scope.ServiceProvider.GetRequiredService<IOpenIddictScopeStore<CustomScope>>();
        var tokenStore =
            scope.ServiceProvider.GetRequiredService<IOpenIddictTokenStore<CustomToken>>();

        var application = new CustomApplication
        {
            ClientId = $"client-{suffix}",
            RedirectUris = [$"https://example.test/callback/{suffix}"],
            PostLogoutRedirectUris = [$"https://example.test/logout/{suffix}"]
        };
        await applicationStore.CreateAsync(application, CancellationToken.None);

        var authorization = new CustomAuthorization
        {
            ApplicationId = application.Id,
            Subject = $"subject-{suffix}",
            Status = "valid",
            Type = "permanent",
            Scopes = [$"scope-{suffix}"]
        };
        await authorizationStore.CreateAsync(authorization, CancellationToken.None);

        var customScope = new CustomScope
        {
            Name = $"scope-{suffix}",
            Resources = [$"resource-{suffix}"]
        };
        await scopeStore.CreateAsync(customScope, CancellationToken.None);

        var token = new CustomToken
        {
            ApplicationId = application.Id,
            AuthorizationId = authorization.Id,
            Subject = authorization.Subject,
            Status = "valid",
            Type = "access_token",
            ReferenceId = $"reference-{suffix}"
        };
        await tokenStore.CreateAsync(token, CancellationToken.None);

        WaitForIndexing(documentStore);

        Assert.NotNull(await applicationStore.FindByClientIdAsync(application.ClientId!, CancellationToken.None));
        var redirectMatches = new List<CustomApplication>();
        await foreach (var match in applicationStore.FindByRedirectUriAsync(
                           application.RedirectUris[0], CancellationToken.None))
            redirectMatches.Add(match);
        Assert.NotEmpty(redirectMatches);

        var postLogoutMatches = new List<CustomApplication>();
        await foreach (var match in applicationStore.FindByPostLogoutRedirectUriAsync(
                           application.PostLogoutRedirectUris[0], CancellationToken.None))
            postLogoutMatches.Add(match);
        Assert.NotEmpty(postLogoutMatches);

        var subjectMatches = new List<CustomAuthorization>();
        await foreach (var match in authorizationStore.FindBySubjectAsync(
                           authorization.Subject!, CancellationToken.None))
            subjectMatches.Add(match);
        Assert.NotEmpty(subjectMatches);

        var applicationMatches = new List<CustomAuthorization>();
        await foreach (var match in authorizationStore.FindByApplicationIdAsync(
                           authorization.ApplicationId!, CancellationToken.None))
            applicationMatches.Add(match);
        Assert.NotEmpty(applicationMatches);

        var authorizationMatches = new List<CustomAuthorization>();
        await foreach (var match in authorizationStore.FindAsync(
                           authorization.Subject, authorization.ApplicationId, authorization.Status,
                           authorization.Type, authorization.Scopes.ToImmutableArray(), CancellationToken.None))
            authorizationMatches.Add(match);
        Assert.Contains(authorizationMatches, match => match.Id == authorization.Id);

        Assert.NotNull(await scopeStore.FindByNameAsync(customScope.Name!, CancellationToken.None));
        var scopeNameMatches = new List<CustomScope>();
        await foreach (var match in scopeStore.FindByNamesAsync([customScope.Name!], CancellationToken.None))
            scopeNameMatches.Add(match);
        Assert.NotEmpty(scopeNameMatches);

        var scopeResourceMatches = new List<CustomScope>();
        await foreach (var match in scopeStore.FindByResourceAsync(
                           customScope.Resources[0], CancellationToken.None))
            scopeResourceMatches.Add(match);
        Assert.NotEmpty(scopeResourceMatches);

        var tokenSubjectMatches = new List<CustomToken>();
        await foreach (var match in tokenStore.FindBySubjectAsync(token.Subject!, CancellationToken.None))
            tokenSubjectMatches.Add(match);
        Assert.NotEmpty(tokenSubjectMatches);

        var tokenApplicationMatches = new List<CustomToken>();
        await foreach (var match in tokenStore.FindByApplicationIdAsync(token.ApplicationId!, CancellationToken.None))
            tokenApplicationMatches.Add(match);
        Assert.NotEmpty(tokenApplicationMatches);

        var tokenAuthorizationMatches = new List<CustomToken>();
        await foreach (var match in tokenStore.FindByAuthorizationIdAsync(token.AuthorizationId!, CancellationToken.None))
            tokenAuthorizationMatches.Add(match);
        Assert.NotEmpty(tokenAuthorizationMatches);
        Assert.Equal(token.Id, (await tokenStore.FindByReferenceIdAsync(token.ReferenceId!, CancellationToken.None))?.Id);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CustomAuthorizationAndTokenStoresShouldPreserveRevokePruneAndRelationships(
        bool useStaticIndexes)
    {
        using var documentStore = GetDocumentStore();
        using var session = documentStore.OpenAsyncSession();
        var services = new ServiceCollection();
        services.AddOptions();
        services.Configure<OpenIddictRavenDBOptions>(options => options.UseStaticIndexes = useStaticIndexes);
        services.AddScoped<IAsyncDocumentSession>(_ => session);
        services.AddScoped<OpenIddictRavenDBTokenStore<CustomToken>>();
        services.AddOpenIddict()
            .AddCore()
            .UseRavenDB(builder =>
            {
                builder.ReplaceDefaultAuthorizationEntity<CustomAuthorization>();
                builder.ReplaceDefaultTokenEntity<CustomToken>();
            });

        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var authorizationStore =
            scope.ServiceProvider.GetRequiredService<IOpenIddictAuthorizationStore<CustomAuthorization>>();
        var tokenStore =
            scope.ServiceProvider.GetRequiredService<IOpenIddictTokenStore<CustomToken>>();
        var tokenManagementStore =
            scope.ServiceProvider.GetRequiredService<OpenIddictRavenDBTokenStore<CustomToken>>();

        var relatedAuthorization = new CustomAuthorization { Status = Statuses.Valid };
        await authorizationStore.CreateAsync(relatedAuthorization, CancellationToken.None);
        var relatedToken = new CustomToken
        {
            AuthorizationId = relatedAuthorization.Id,
            ApplicationId = "relationship-app",
            Status = Statuses.Valid,
            CreationDate = DateTime.UtcNow,
        };
        await tokenStore.CreateAsync(relatedToken, CancellationToken.None);

        using (var verificationSession = documentStore.OpenAsyncSession())
        {
            var storedAuthorization = await verificationSession.LoadAsync<CustomAuthorization>(
                relatedAuthorization.Id!, CancellationToken.None);
            Assert.NotNull(storedAuthorization);
            Assert.Contains(relatedToken.Id!, storedAuthorization!.Tokens);
        }

        var revokeCount = await tokenStore.RevokeByApplicationIdAsync(
            "relationship-app", CancellationToken.None);
        Assert.Equal(1, revokeCount);
        Assert.Equal(Statuses.Revoked,
            (await tokenManagementStore.FindByIdAsync(relatedToken.Id!, CancellationToken.None))?.Status);

        await tokenStore.DeleteAsync(relatedToken, CancellationToken.None);
        using (var verificationSession = documentStore.OpenAsyncSession())
        {
            var storedAuthorization = await verificationSession.LoadAsync<CustomAuthorization>(
                relatedAuthorization.Id!, CancellationToken.None);
            Assert.NotNull(storedAuthorization);
            Assert.DoesNotContain(relatedToken.Id!, storedAuthorization!.Tokens);
            Assert.Null(await verificationSession.LoadAsync<CustomToken>(
                relatedToken.Id!, CancellationToken.None));
        }

        var inactiveAuthorization = new CustomAuthorization { Status = Statuses.Inactive };
        await authorizationStore.CreateAsync(inactiveAuthorization, CancellationToken.None);
        var pruneToken = new CustomToken
        {
            AuthorizationId = inactiveAuthorization.Id,
            Status = Statuses.Valid,
            CreationDate = DateTime.UtcNow.AddDays(-10),
        };
        await tokenStore.CreateAsync(pruneToken, CancellationToken.None);
        var retainedAuthorization = new CustomAuthorization { Status = Statuses.Valid };
        await authorizationStore.CreateAsync(retainedAuthorization, CancellationToken.None);
        var retainedToken = new CustomToken
        {
            AuthorizationId = retainedAuthorization.Id,
            Status = Statuses.Valid,
            CreationDate = DateTime.UtcNow.AddDays(-10),
        };
        await tokenStore.CreateAsync(retainedToken, CancellationToken.None);

        WaitForIndexing(documentStore);

        var deleted = await tokenManagementStore.PruneAsync(
            DateTimeOffset.UtcNow.AddDays(-5), CancellationToken.None);

        Assert.Equal(1, deleted);
        Assert.Null(await tokenManagementStore.FindByIdAsync(pruneToken.Id!, CancellationToken.None));
        Assert.NotNull(await tokenManagementStore.FindByIdAsync(retainedToken.Id!, CancellationToken.None));
    }

    public class CustomApplication : OpenIddictRavenDBApplication { }
    public class CustomAuthorization : OpenIddictRavenDBAuthorization { }
    public class CustomScope : OpenIddictRavenDBScope { }
    public class CustomToken : OpenIddictRavenDBToken { }
}
