using System.Reflection;
using Xunit;

namespace ShopZa.ArchitectureTests;

public sealed class LayerBoundaryTests
{
    [Theory]
    [InlineData("ShopZa.Application", "ShopZa.Infrastructure")]
    [InlineData("ShopZa.Application", "ShopZa.Api")]
    [InlineData("ShopZa.Domain", "ShopZa.Application")]
    [InlineData("ShopZa.Domain", "ShopZa.Infrastructure")]
    [InlineData("ShopZa.Domain", "ShopZa.Api")]
    [InlineData("ShopZa.Domain", "ShopZa.Contracts")]
    [InlineData("ShopZa.Infrastructure", "ShopZa.Api")]
    public void ProjectDoesNotReferenceForbiddenAssembly(string projectAssembly, string forbiddenAssembly)
    {
        var assembly = Assembly.Load(projectAssembly);
        var references = assembly.GetReferencedAssemblies();

        Assert.DoesNotContain(references, reference => reference.Name == forbiddenAssembly);
    }
}
