using Xunit;

namespace ShopZa.UnitTests;

public sealed class FoundationTests
{
    [Fact]
    public void DomainAssemblyLoads()
    {
        var assembly = typeof(ShopZa.Domain.AssemblyMarker).Assembly;

        Assert.NotNull(assembly);
    }
}
