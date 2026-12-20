using Enx.OpenIddict.RavenDB.Models;

namespace Enx.OpenIddict.RavenDB.Tests;

public class PackageIdentityTests
{
    [Fact]
    public void AssembliesAndNamespacesShouldRetainTheirPublishedIdentities()
    {
        var storeType = typeof(OpenIddictRavenDBApplicationStore<>);
        var modelType = typeof(OpenIddictRavenDBApplication);

        Assert.Equal("Enx.OpenIddict.RavenDB", storeType.Assembly.GetName().Name);
        Assert.Equal("Enx.OpenIddict.RavenDB", storeType.Namespace);
        Assert.Equal("Enx.OpenIddict.RavenDB.Models", modelType.Assembly.GetName().Name);
        Assert.Equal("Enx.OpenIddict.RavenDB.Models", modelType.Namespace);
    }
}
