using System.Reflection;
using NetArchTest.Rules;
using Xunit;

namespace ShopZa.ArchitectureTests;

public sealed class ModuleBoundaryTests
{
    private static readonly string[] Layers = ["Api", "Application", "Domain", "Infrastructure", "Contracts"];
    private static readonly Dictionary<string, string[]> AllowedDependencies = new()
    {
        ["Identity"] = [],
        ["Customers"] = ["Identity"],
        ["Vendors"] = ["Identity"],
        ["Stores"] = ["Vendors"],
        ["Catalogue"] = ["Stores", "Vendors"],
        ["Inventory"] = ["Catalogue", "Stores"],
        ["Discovery"] = ["Catalogue", "Inventory", "Stores"],
        ["Shopping"] = ["Catalogue", "Inventory", "Stores", "Deliveries", "Customers"],
        ["Orders"] = ["Shopping", "Inventory", "Payments", "Deliveries"],
        // Payments and Deliveries report facts to Orders through integration events, so they do not depend on Orders.
        ["Payments"] = [],
        ["Deliveries"] = [],
        ["Finance"] = ["Orders", "Payments"],
        ["Notifications"] = [],
        ["Administration"] = ["Identity", "Customers", "Vendors", "Stores", "Catalogue", "Inventory",
            "Discovery", "Shopping", "Orders", "Payments", "Deliveries", "Finance", "Notifications", "Reviews"],
        ["Reviews"] = []
    };

    [Fact]
    public void AllowedDependenciesDoNotContainCycles()
    {
        var finished = new HashSet<string>();

        foreach (var module in AllowedDependencies.Keys)
        {
            Visit(module, []);
        }

        void Visit(string module, List<string> path)
        {
            if (finished.Contains(module))
            {
                return;
            }

            Assert.False(path.Contains(module),
                $"Circular module dependency: {string.Join(" -> ", path.Append(module))}. One direction must use an integration event.");

            path.Add(module);
            foreach (var next in AllowedDependencies[module])
            {
                Visit(next, path);
            }

            path.RemoveAt(path.Count - 1);
            finished.Add(module);
        }
    }

    [Fact]
    public void ModulesOnlyDependOnAllowedModules()
    {
        var assemblies = Layers.Select(layer => Assembly.Load($"ShopZa.{layer}")).ToArray();

        foreach (var (module, allowed) in AllowedDependencies)
        {
            var forbidden = AllowedDependencies.Keys.Except(allowed).Where(name => name != module);
            var targetNamespaces = forbidden
                .SelectMany(name => Layers.Select(layer => $"ShopZa.{layer}.{name}"))
                .ToArray();
            var sourcePattern = $@"^ShopZa\.({string.Join("|", Layers)})\.{module}(\.|$)";
            var result = Types.InAssemblies(assemblies)
                .That().ResideInNamespaceMatching(sourcePattern)
                .Should().NotHaveDependencyOnAny(targetNamespaces)
                .GetResult();

            Assert.True(result.IsSuccessful,
                $"{module} has forbidden module dependencies: {string.Join(", ", result.FailingTypeNames ?? [])}");

            var concreteDependencies = assemblies
                .Where(assembly => assembly.GetName().Name != "ShopZa.Contracts")
                .SelectMany(assembly => assembly.GetTypes())
                .Where(type => !(type.IsInterface && (type.IsPublic || type.IsNestedPublic)) && type.FullName is not null &&
                    allowed.Any(name => Layers.Any(layer =>
                        type.Namespace == $"ShopZa.{layer}.{name}" ||
                        (type.Namespace?.StartsWith($"ShopZa.{layer}.{name}.", StringComparison.Ordinal) ?? false))))
                .Select(type => type.FullName!)
                .ToArray();

            if (concreteDependencies.Length > 0)
            {
                var concreteResult = Types.InAssemblies(assemblies)
                    .That().ResideInNamespaceMatching(sourcePattern)
                    .Should().NotHaveDependencyOnAny(concreteDependencies)
                    .GetResult();

                Assert.True(concreteResult.IsSuccessful,
                    $"{module} depends on another module's implementation: {string.Join(", ", concreteResult.FailingTypeNames ?? [])}");
            }
        }
    }

    [Fact]
    public void RuleDetectsForbiddenDependencyWithinAnAssembly()
    {
        var result = Types.InAssembly(typeof(ModuleBoundaryTests).Assembly)
            .That().ResideInNamespace("ShopZa.ArchitectureTests.Fixtures.Shopping")
            .Should().NotHaveDependencyOn("ShopZa.ArchitectureTests.Fixtures.Payments")
            .GetResult();

        Assert.False(result.IsSuccessful);
        Assert.Contains(result.FailingTypeNames!, name => name.EndsWith("InvalidDependency"));
    }

    [Fact]
    public void RuleAllowsAnInterfaceButRejectsAnImplementation()
    {
        var assembly = typeof(ModuleBoundaryTests).Assembly;
        var result = Types.InAssembly(assembly)
            .That().ResideInNamespace("ShopZa.ArchitectureTests.Fixtures.Shopping")
            .Should().NotHaveDependencyOn("ShopZa.ArchitectureTests.Fixtures.Payments.Payment")
            .GetResult();

        Assert.False(result.IsSuccessful);
        Assert.Contains(result.FailingTypeNames!, name => name.EndsWith("InvalidDependency"));
        Assert.DoesNotContain(result.FailingTypeNames!, name => name.EndsWith("AllowedDependency"));
    }
}
