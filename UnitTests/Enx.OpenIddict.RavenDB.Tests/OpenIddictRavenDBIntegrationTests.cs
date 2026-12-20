using System.Collections.Immutable;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Enx.OpenIddict.RavenDB.Indexes;
using Enx.OpenIddict.RavenDB.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using OpenIddict.Server.AspNetCore;
using OpenIddict.Validation.AspNetCore;
using Raven.Client.Documents;
using Raven.Client.Documents.Indexes;
using Raven.Client.Documents.Session;
using Raven.Embedded;
using Raven.TestDriver;

namespace Enx.OpenIddict.RavenDB.Tests;

public class OpenIddictRavenDBIntegrationTests : RavenBaseTest
{
    private const string Issuer = "https://localhost/";
    private const string ApiScope = "provider_api";
    private const string Subject = "integration-user";
    private const string UserClientId = "authorization-client";
    private const string ClientCredentialsClientId = "client-credentials-client";
    private const string ValidationClientId = "validation-client";
    private const string RedirectUri = "https://client.example.test/callback";
    private const string PostLogoutRedirectUri = "https://client.example.test/signout-callback";
    private const string CookieScheme = CookieAuthenticationDefaults.AuthenticationScheme;

    protected override void SetupDatabase(IDocumentStore documentStore)
    {
        IndexCreation.CreateIndexes([
            new ApplicationIndex<OpenIddictRavenDBApplication>(),
            new AuthorizationIndex<OpenIddictRavenDBAuthorization>(),
            new ScopeIndex<OpenIddictRavenDBScope>(),
            new TokenIndex<OpenIddictRavenDBToken>()
        ], documentStore);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Should_RunFourSuccessfulOpenIddictFlows(bool useStaticIndexes)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var documentStore = GetDocumentStore();
        var holder = new TestServerHolder();
        await using var application = BuildApplication(documentStore, holder, useStaticIndexes);
        await application.StartAsync(cancellationToken);
        holder.Server = application.GetTestServer();

        using var client = application.GetTestClient();
        client.BaseAddress = new Uri(Issuer);
        var (userSecret, clientCredentialsSecret) =
            await CreateApplicationsAndScopeAsync(application.Services, holder.ValidationSecret);

        var standardFlow = await RequestAuthorizationCodeAsync(client, $"{Scopes.OpenId} {ApiScope}");
        WaitForIndexing(documentStore);
        var standardTokenResponse = await ExchangeAuthorizationCodeAsync(
            client, standardFlow, UserClientId, userSecret);
        Assert.True(standardTokenResponse.TryGetProperty("access_token", out _));
        Assert.True(standardTokenResponse.TryGetProperty("id_token", out _));
        WaitForIndexing(documentStore);
        await AssertAuthorizationCodeStateAsync(application.Services);

        using (var clientCredentialsResponse = await PostTokenRequestAsync(
                   client,
                   new Dictionary<string, string>
                   {
                       ["grant_type"] = GrantTypes.ClientCredentials,
                       ["scope"] = ApiScope
                   },
                   ClientCredentialsClientId,
                   clientCredentialsSecret))
        {
            Assert.Equal(HttpStatusCode.OK, clientCredentialsResponse.StatusCode);
            using var payload = await JsonDocument.ParseAsync(
                await clientCredentialsResponse.Content.ReadAsStreamAsync(cancellationToken),
                cancellationToken: cancellationToken);
            Assert.True(payload.RootElement.TryGetProperty("access_token", out _));
            WaitForIndexing(documentStore);
            await AssertApplicationTokenStateAsync(application.Services, ClientCredentialsClientId);
        }

        var lifecycleFlow = await RequestAuthorizationCodeAsync(client, $"{Scopes.OpenId} {Scopes.OfflineAccess} {ApiScope}");
        WaitForIndexing(documentStore);
        var lifecycleTokenResponse = await ExchangeAuthorizationCodeAsync(
            client, lifecycleFlow, UserClientId, userSecret);
        var initialRefreshToken = lifecycleTokenResponse.GetProperty("refresh_token").GetString()!;
        var idToken = lifecycleTokenResponse.GetProperty("id_token").GetString()!;

        using var refreshResponse = await PostTokenRequestAsync(
            client,
            new Dictionary<string, string>
            {
                ["grant_type"] = GrantTypes.RefreshToken,
                ["refresh_token"] = initialRefreshToken
            },
            UserClientId,
            userSecret);
        Assert.Equal(HttpStatusCode.OK, refreshResponse.StatusCode);
        using var refreshedPayload = await JsonDocument.ParseAsync(
            await refreshResponse.Content.ReadAsStreamAsync(cancellationToken),
            cancellationToken: cancellationToken);
        var refreshedAccessToken = refreshedPayload.RootElement.GetProperty("access_token").GetString()!;
        var refreshedRefreshToken = refreshedPayload.RootElement.GetProperty("refresh_token").GetString()!;
        Assert.NotEqual(initialRefreshToken, refreshedRefreshToken);
        WaitForIndexing(documentStore);
        await AssertRefreshTokenRotationAsync(application.Services, initialRefreshToken, refreshedRefreshToken);
        await AssertReferenceTokenStateAsync(application.Services, refreshedAccessToken);

        using var activeResponse = await ValidateAccessTokenAsync(client, refreshedAccessToken);
        Assert.True(holder.IntrospectionRequests > 0);
        Assert.True(holder.ResolvableIntrospectionTokens > 0);
        Assert.Equal(HttpStatusCode.OK, activeResponse.StatusCode);

        using var revocationResponse = await PostTokenRequestAsync(
            client,
            new Dictionary<string, string>
            {
                ["token"] = refreshedAccessToken
            },
            UserClientId,
            userSecret,
            "/connect/revoke");
        Assert.Equal(HttpStatusCode.OK, revocationResponse.StatusCode);

        WaitForIndexing(documentStore);
        using var inactiveResponse = await ValidateAccessTokenAsync(client, refreshedAccessToken);
        Assert.Equal(HttpStatusCode.Unauthorized, inactiveResponse.StatusCode);
        Assert.True(holder.IntrospectionRequests > 1);
        Assert.True(holder.ResolvableIntrospectionTokens > 1);
        await AssertLifecycleTokenStateAsync(application.Services);

        var endSessionUri = QueryHelpers.AddQueryString("/connect/endsession", new Dictionary<string, string?>
        {
            ["id_token_hint"] = idToken,
            ["post_logout_redirect_uri"] = PostLogoutRedirectUri,
            ["state"] = "end-session-state"
        });
        using var endSessionResponse = await client.GetAsync(endSessionUri, cancellationToken);
        Assert.Equal(HttpStatusCode.Redirect, endSessionResponse.StatusCode);
        Assert.Equal(PostLogoutRedirectUri, endSessionResponse.Headers.Location?.ToString());
        Assert.Contains(endSessionResponse.Headers.GetValues("Set-Cookie"),
            value => value.StartsWith(".AspNetCore.Cookies=", StringComparison.Ordinal));
    }

    private static WebApplication BuildApplication(
        IDocumentStore documentStore,
        TestServerHolder holder,
        bool useStaticIndexes)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.SetMinimumLevel(LogLevel.Warning);
        builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
        builder.Services.AddScoped<IAsyncDocumentSession>(_ => documentStore.OpenAsyncSession());
        builder.Services.AddAuthentication(CookieScheme)
            .AddCookie(CookieScheme, options => options.LoginPath = "/login");

        var openIddict = builder.Services.AddOpenIddict();
        openIddict.AddCore()
            .UseRavenDB(options => options.Configure(settings => settings.UseStaticIndexes = useStaticIndexes));

        openIddict.AddServer(options =>
        {
            options.SetIssuer(new Uri(Issuer));
            options.SetAuthorizationEndpointUris("/connect/authorize");
            options.SetTokenEndpointUris("/connect/token");
            options.SetRevocationEndpointUris("/connect/revoke");
            options.SetEndSessionEndpointUris("/connect/endsession");
            options.SetIntrospectionEndpointUris("/connect/introspect");
            options.AllowAuthorizationCodeFlow()
                .AllowClientCredentialsFlow()
                .AllowRefreshTokenFlow()
                .RequireProofKeyForCodeExchange()
                .RegisterScopes(Scopes.OpenId, Scopes.OfflineAccess, ApiScope)
                .UseReferenceAccessTokens()
                .AddEphemeralEncryptionKey()
                .AddEphemeralSigningKey()
                .UseAspNetCore()
                .EnableAuthorizationEndpointPassthrough()
                .EnableTokenEndpointPassthrough()
                .EnableEndSessionEndpointPassthrough();
        });

        var validationConfiguration = new OpenIddictConfiguration
        {
            Issuer = new Uri(Issuer),
            IntrospectionEndpoint = new Uri(new Uri(Issuer), "connect/introspect")
        };
        openIddict.AddValidation(options =>
        {
            options.SetIssuer(Issuer);
            options.SetConfiguration(validationConfiguration);
            options.SetClientId(ValidationClientId);
            options.SetClientSecret(holder.ValidationSecret);
            options.UseIntrospection();
            options.UseSystemNetHttp();
            options.UseAspNetCore();
        });

        builder.Services.AddSingleton(holder);
        builder.Services.Replace(ServiceDescriptor.Singleton<IHttpClientFactory, TestServerHttpClientFactory>());

        var application = builder.Build();
        application.Use(async (context, next) =>
        {
            if (context.Request.Path == "/connect/introspect")
            {
                Interlocked.Increment(ref holder.IntrospectionRequests);
                var form = await context.Request.ReadFormAsync(context.RequestAborted);
                var manager = context.RequestServices.GetRequiredService<IOpenIddictTokenManager>();
                if (await manager.FindByReferenceIdAsync(
                        form["token"].ToString(), context.RequestAborted) is not null)
                    Interlocked.Increment(ref holder.ResolvableIntrospectionTokens);
            }

            await next();
        });
        application.UseAuthentication();

        application.MapGet("/login", async context =>
        {
            var returnUrl = context.Request.Query["ReturnUrl"].ToString();
            if (!returnUrl.StartsWith("/connect/authorize", StringComparison.Ordinal))
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                return;
            }

            var identity = new ClaimsIdentity(CookieScheme);
            identity.AddClaim(new Claim(Claims.Subject, Subject));
            identity.AddClaim(new Claim(Claims.Name, "Integration User"));
            await context.SignInAsync(CookieScheme, new ClaimsPrincipal(identity));
            context.Response.Redirect(returnUrl);
        });

        application.MapGet("/connect/authorize", async context =>
        {
            var request = context.GetOpenIddictServerRequest()
                ?? throw new InvalidOperationException("The OpenIddict authorization request is unavailable.");
            var authentication = await context.AuthenticateAsync(CookieScheme);
            if (!authentication.Succeeded)
            {
                await context.ChallengeAsync(
                    CookieScheme,
                    new AuthenticationProperties { RedirectUri = context.Request.Path + context.Request.QueryString });
                return;
            }

            var principal = new ClaimsPrincipal(new ClaimsIdentity(
                authentication.Principal!.Claims,
                CookieScheme,
                Claims.Name,
                Claims.Role));
            var scopes = request.GetScopes();
            principal.SetScopes(scopes);

            var scopeManager = context.RequestServices.GetRequiredService<IOpenIddictScopeManager>();
            var resources = new HashSet<string>(StringComparer.Ordinal);
            await foreach (var resource in scopeManager.ListResourcesAsync(
                               scopes.ToImmutableArray(), context.RequestAborted))
                resources.Add(resource);
            principal.SetResources(resources);

            var applicationManager =
                context.RequestServices.GetRequiredService<IOpenIddictApplicationManager>();
            if (await applicationManager.FindByClientIdAsync(request.ClientId!, context.RequestAborted) is null)
                throw new InvalidOperationException("The authorization client was not registered.");

            var authorizationManager =
                context.RequestServices.GetRequiredService<IOpenIddictAuthorizationManager>();
            var authorization = await authorizationManager.CreateAsync(
                principal,
                Subject,
                request.ClientId!,
                AuthorizationTypes.Permanent,
                scopes.ToImmutableArray(),
                context.RequestAborted);
            principal.SetAuthorizationId(
                await authorizationManager.GetIdAsync(authorization, context.RequestAborted));
            principal.SetDestinations(claim => claim.Type switch
            {
                Claims.Subject or Claims.Name => [Destinations.AccessToken, Destinations.IdentityToken],
                _ => []
            });

            await context.SignInAsync(
                OpenIddictServerAspNetCoreDefaults.AuthenticationScheme,
                principal);
        });

        application.MapPost("/connect/token", async context =>
        {
            var request = context.GetOpenIddictServerRequest()
                ?? throw new InvalidOperationException("The OpenIddict token request is unavailable.");
            ClaimsPrincipal principal;
            if (request.IsClientCredentialsGrantType())
            {
                var identity = new ClaimsIdentity(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
                identity.AddClaim(new Claim(Claims.Subject, request.ClientId!));
                identity.AddClaim(new Claim(Claims.Name, request.ClientId!));
                principal = new ClaimsPrincipal(identity);

                var scopes = request.GetScopes();
                principal.SetScopes(scopes);
                var scopeManager = context.RequestServices.GetRequiredService<IOpenIddictScopeManager>();
                var resources = new HashSet<string>(StringComparer.Ordinal);
                await foreach (var resource in scopeManager.ListResourcesAsync(
                                   scopes.ToImmutableArray(), context.RequestAborted))
                    resources.Add(resource);
                principal.SetResources(resources);
                principal.SetDestinations(_ => [Destinations.AccessToken]);
            }
            else
            {
                var authentication = await context.AuthenticateAsync(
                    OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
                if (!authentication.Succeeded || authentication.Principal is null)
                    throw new InvalidOperationException("The OpenIddict token request principal is unavailable.");

                principal = authentication.Principal;
            }

            await context.SignInAsync(
                OpenIddictServerAspNetCoreDefaults.AuthenticationScheme,
                principal);
        });

        application.MapGet("/connect/endsession", async context =>
        {
            var request = context.GetOpenIddictServerRequest()
                ?? throw new InvalidOperationException("The OpenIddict end-session request is unavailable.");
            await context.SignOutAsync(CookieScheme);
            context.Response.Redirect(request.PostLogoutRedirectUri!);
        });

        application.MapGet("/validate", async context =>
        {
            var result = await context.AuthenticateAsync(
                OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme);
            context.Response.StatusCode = result.Succeeded
                ? StatusCodes.Status200OK
                : StatusCodes.Status401Unauthorized;
        });

        return application;
    }

    private static async Task<(string UserSecret, string ClientCredentialsSecret)>
        CreateApplicationsAndScopeAsync(IServiceProvider services, string validationSecret)
    {
        await using var scope = services.CreateAsyncScope();
        var applicationManager = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
        var scopeManager = scope.ServiceProvider.GetRequiredService<IOpenIddictScopeManager>();

        await scopeManager.CreateAsync(new OpenIddictScopeDescriptor
        {
            Name = ApiScope,
            DisplayName = "Provider integration API",
            Resources = { ValidationClientId }
        });

        var userSecret = CreateSecret();
        await applicationManager.CreateAsync(new OpenIddictApplicationDescriptor
        {
            ClientId = UserClientId,
            ClientSecret = userSecret,
            ClientType = ClientTypes.Confidential,
            ConsentType = ConsentTypes.Explicit,
            RedirectUris = { new Uri(RedirectUri) },
            PostLogoutRedirectUris = { new Uri(PostLogoutRedirectUri) },
            Permissions =
            {
                Permissions.Endpoints.Authorization,
                Permissions.Endpoints.Token,
                Permissions.Endpoints.Revocation,
                Permissions.Endpoints.EndSession,
                Permissions.GrantTypes.AuthorizationCode,
                Permissions.GrantTypes.RefreshToken,
                Permissions.ResponseTypes.Code,
                Permissions.Prefixes.Scope + Scopes.OfflineAccess,
                Permissions.Prefixes.Scope + ApiScope
            }
        });

        var clientCredentialsSecret = CreateSecret();
        await applicationManager.CreateAsync(new OpenIddictApplicationDescriptor
        {
            ClientId = ClientCredentialsClientId,
            ClientSecret = clientCredentialsSecret,
            ClientType = ClientTypes.Confidential,
            Permissions =
            {
                Permissions.Endpoints.Token,
                Permissions.GrantTypes.ClientCredentials,
                Permissions.Prefixes.Scope + ApiScope
            }
        });

        await applicationManager.CreateAsync(new OpenIddictApplicationDescriptor
        {
            ClientId = ValidationClientId,
            ClientSecret = validationSecret,
            ClientType = ClientTypes.Confidential,
            Permissions = { Permissions.Endpoints.Introspection }
        });

        return (userSecret, clientCredentialsSecret);
    }

    private static async Task<AuthorizationCodeResponse> RequestAuthorizationCodeAsync(
        HttpClient client,
        string scopes)
    {
        var verifier = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        var challenge = WebEncoders.Base64UrlEncode(
            SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
        var parameters = new Dictionary<string, string?>
        {
            ["response_type"] = ResponseTypes.Code,
            ["client_id"] = UserClientId,
            ["redirect_uri"] = RedirectUri,
            ["scope"] = scopes,
            ["state"] = Guid.NewGuid().ToString("N"),
            ["code_challenge"] = challenge,
            ["code_challenge_method"] = "S256"
        };
        var authorizationUri = QueryHelpers.AddQueryString("/connect/authorize", parameters);
        using var response = await client.GetAsync(authorizationUri);
        if (response.StatusCode == HttpStatusCode.Redirect &&
            response.Headers.Location?.AbsolutePath == "/login")
        {
            using var loginResponse = await client.GetAsync(response.Headers.Location);
            Assert.Equal(HttpStatusCode.Redirect, loginResponse.StatusCode);
            var cookie = loginResponse.Headers.GetValues("Set-Cookie").First();
            client.DefaultRequestHeaders.Remove("Cookie");
            client.DefaultRequestHeaders.TryAddWithoutValidation(
                "Cookie", cookie[..cookie.IndexOf(';')]);
            using var authorizationResponse = await client.GetAsync(loginResponse.Headers.Location);
            Assert.Equal(HttpStatusCode.Redirect, authorizationResponse.StatusCode);
            return new AuthorizationCodeResponse(
                GetQueryParameter(authorizationResponse.Headers.Location!, "code"),
                verifier);
        }

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return new AuthorizationCodeResponse(GetQueryParameter(response.Headers.Location!, "code"), verifier);
    }

    private static async Task<JsonElement> ExchangeAuthorizationCodeAsync(
        HttpClient client,
        AuthorizationCodeResponse authorizationCode,
        string clientId,
        string clientSecret)
    {
        using var response = await PostTokenRequestAsync(
            client,
            new Dictionary<string, string>
            {
                ["grant_type"] = GrantTypes.AuthorizationCode,
                ["code"] = authorizationCode.Code,
                ["redirect_uri"] = RedirectUri,
                ["code_verifier"] = authorizationCode.Verifier
            },
            clientId,
            clientSecret);
        Assert.True(
            response.StatusCode == HttpStatusCode.OK,
            $"Expected token exchange to succeed, but received {(int)response.StatusCode} {response.StatusCode}: " +
            await response.Content.ReadAsStringAsync());
        using var payload = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        return payload.RootElement.Clone();
    }

    private static async Task<HttpResponseMessage> PostTokenRequestAsync(
        HttpClient client,
        IDictionary<string, string> parameters,
        string clientId,
        string clientSecret,
        string endpoint = "/connect/token")
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = new FormUrlEncodedContent(parameters)
        };
        request.Headers.Authorization = new AuthenticationHeaderValue(
            "Basic",
            Convert.ToBase64String(Encoding.ASCII.GetBytes($"{clientId}:{clientSecret}")));
        return await client.SendAsync(request);
    }

    private static async Task<HttpResponseMessage> ValidateAccessTokenAsync(HttpClient client, string accessToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/validate");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return await client.SendAsync(request);
    }

    private static async Task AssertAuthorizationCodeStateAsync(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var applicationStore = scope.ServiceProvider
            .GetRequiredService<IOpenIddictApplicationStore<OpenIddictRavenDBApplication>>();
        var scopeStore = scope.ServiceProvider
            .GetRequiredService<IOpenIddictScopeStore<OpenIddictRavenDBScope>>();
        var authorizationStore = scope.ServiceProvider
            .GetRequiredService<IOpenIddictAuthorizationStore<OpenIddictRavenDBAuthorization>>();
        var tokenStore = scope.ServiceProvider
            .GetRequiredService<IOpenIddictTokenStore<OpenIddictRavenDBToken>>();

        var application = await applicationStore.FindByClientIdAsync(UserClientId, CancellationToken.None);
        Assert.NotNull(application);
        var scopeEntity = await scopeStore.FindByNameAsync(ApiScope, CancellationToken.None);
        Assert.NotNull(scopeEntity);

        var authorizations = new List<OpenIddictRavenDBAuthorization>();
        await foreach (var authorization in authorizationStore.FindBySubjectAsync(Subject, CancellationToken.None))
            authorizations.Add(authorization);
        var storedAuthorization = Assert.Single(authorizations);
        Assert.Equal(UserClientId, storedAuthorization.ApplicationId);
        Assert.Equal(Statuses.Valid, storedAuthorization.Status);
        Assert.Equal(AuthorizationTypes.Permanent, storedAuthorization.Type);
        Assert.Contains(ApiScope, storedAuthorization.Scopes);

        var tokens = new List<OpenIddictRavenDBToken>();
        await foreach (var token in tokenStore.FindBySubjectAsync(Subject, CancellationToken.None))
            tokens.Add(token);
        Assert.NotEmpty(tokens);
        Assert.Contains(tokens, token => token.AuthorizationId == authorizations[0].Id);
    }

    private static async Task AssertApplicationTokenStateAsync(IServiceProvider services, string clientId)
    {
        await using var scope = services.CreateAsyncScope();
        var applicationStore = scope.ServiceProvider
            .GetRequiredService<IOpenIddictApplicationStore<OpenIddictRavenDBApplication>>();
        var tokenStore = scope.ServiceProvider
            .GetRequiredService<IOpenIddictTokenStore<OpenIddictRavenDBToken>>();
        var application = await applicationStore.FindByClientIdAsync(clientId, CancellationToken.None);
        Assert.NotNull(application);

        var tokens = new List<OpenIddictRavenDBToken>();
        await foreach (var token in tokenStore.FindByApplicationIdAsync(application!.Id!, CancellationToken.None))
            tokens.Add(token);
        Assert.Contains(tokens, token => token.Status == Statuses.Valid);
    }

    private static async Task AssertLifecycleTokenStateAsync(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var tokenStore = scope.ServiceProvider
            .GetRequiredService<IOpenIddictTokenStore<OpenIddictRavenDBToken>>();
        var tokens = new List<OpenIddictRavenDBToken>();
        await foreach (var token in tokenStore.FindBySubjectAsync(Subject, CancellationToken.None))
            tokens.Add(token);
        Assert.Contains(tokens, token => token.Type == TokenTypeIdentifiers.AccessToken && token.Status == Statuses.Revoked);
        Assert.Contains(tokens, token => token.Type == TokenTypeIdentifiers.RefreshToken);
    }

    private static async Task AssertReferenceTokenStateAsync(IServiceProvider services, string accessToken)
    {
        await using var scope = services.CreateAsyncScope();
        var tokenManager = scope.ServiceProvider.GetRequiredService<IOpenIddictTokenManager>();
        var token = await tokenManager.FindByReferenceIdAsync(accessToken, CancellationToken.None);
        Assert.NotNull(token);
        Assert.Equal(Statuses.Valid, await tokenManager.GetStatusAsync(token, CancellationToken.None));
        Assert.Equal(TokenTypeIdentifiers.AccessToken, await tokenManager.GetTypeAsync(token, CancellationToken.None));
    }

    private static async Task AssertRefreshTokenRotationAsync(
        IServiceProvider services,
        string previousRefreshToken,
        string currentRefreshToken)
    {
        await using var scope = services.CreateAsyncScope();
        var tokenStore = scope.ServiceProvider
            .GetRequiredService<IOpenIddictTokenStore<OpenIddictRavenDBToken>>();
        var refreshTokens = new List<OpenIddictRavenDBToken>();
        await foreach (var token in tokenStore.FindBySubjectAsync(Subject, CancellationToken.None))
        {
            if (token.Type == TokenTypeIdentifiers.RefreshToken)
                refreshTokens.Add(token);
        }

        Assert.NotEqual(previousRefreshToken, currentRefreshToken);
        Assert.Contains(refreshTokens, token => token.Status == Statuses.Valid);
        Assert.Contains(refreshTokens, token => token.Status != Statuses.Valid);
    }

    private static string GetQueryParameter(Uri uri, string name)
    {
        var query = uri.IsAbsoluteUri ? uri.Query : new Uri(new Uri(Issuer), uri).Query;
        return QueryHelpers.ParseQuery(query)[name].ToString();
    }

    private static string CreateSecret() =>
        WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));

    private sealed record AuthorizationCodeResponse(string Code, string Verifier);

    private sealed class TestServerHolder
    {
        public TestServer? Server { get; set; }

        public string ValidationSecret { get; } = CreateSecret();

        public int IntrospectionRequests;

        public int ResolvableIntrospectionTokens;
    }

    private sealed class TestServerHttpClientFactory(TestServerHolder holder) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) =>
            holder.Server?.CreateClient()
            ?? throw new InvalidOperationException("The test server has not started.");
    }
}
