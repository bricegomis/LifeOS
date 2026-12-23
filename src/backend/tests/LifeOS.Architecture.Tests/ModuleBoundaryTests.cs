using System.Reflection;
using LifeOS.Domain.Common;
using LifeOS.Infrastructure.Persistence;
using NetArchTest.Rules;

namespace LifeOS.Architecture.Tests;

/// <summary>
/// Enforces ADR 0009 on compiled code (IL, so method bodies count). A module lives in
/// <c>LifeOS.&lt;Layer&gt;.&lt;Module&gt;</c>. Outside modules remain only the shared technical
/// pieces: <c>Domain.Common</c>, persistence plumbing, authentication, error handling, validation.
/// </summary>
public sealed class ModuleBoundaryTests
{
    private const string Core = "Households";
    /// <summary>Domain modules. Add a module here when its folder is created.</summary>
    private static readonly string[] DomainModules = ["Food", "Sports", "Tasks", "Notes", "Health", "Reading", "Screen", "Games", "VideoGames"];
    private const string Planning = "Planning";
    /// <summary>Synthesis modules (ADR 0020) read published contracts only; no domain module reads them, Reminders reads Budget's (ADR 0034).
    /// The planner (ADR 0009, ADR 0035) is one of them: it reads and writes a meal's content through Food's published contract.</summary>
    private static readonly string[] SynthesisModules = ["Budget", "Reminders", Planning];
    private static readonly string[] Layers = ["Domain", "Application", "Infrastructure", "Api"];

    private static readonly Assembly[] Assemblies =
    [
        typeof(Entity).Assembly,
        typeof(LifeOS.Application.Households.ResolveHouseholdForUserQuery).Assembly,
        typeof(LifeOSDbContext).Assembly,
        typeof(Program).Assembly,
    ];

    private static string[] Namespaces(string module) => Layers.Select(layer => $"LifeOS.{layer}.{module}").ToArray();

    private static void AssertNoDependency(string module, IEnumerable<string> forbiddenModules)
    {
        var forbidden = forbiddenModules.SelectMany(Namespaces).ToArray();
        foreach (var assembly in Assemblies)
        {
            foreach (var ns in Namespaces(module))
            {
                var result = Types.InAssembly(assembly).That().ResideInNamespaceStartingWith(ns)
                    .ShouldNot().HaveDependencyOnAny(forbidden).GetResult();
                Assert.True(result.IsSuccessful,
                    $"{ns} must not depend on {string.Join(", ", forbiddenModules)}: " +
                    string.Join(", ", result.FailingTypeNames ?? []));
            }
        }
    }

    public static TheoryData<string> Modules => new(DomainModules);

    [Theory]
    [MemberData(nameof(Modules))]
    public void A_domain_module_knows_neither_the_other_domain_modules_nor_planning(string module) =>
        AssertNoDependency(module, DomainModules.Where(other => other != module).Concat(SynthesisModules));

    [Fact]
    public void The_household_core_depends_on_no_domain_module_and_not_on_planning() =>
        AssertNoDependency(Core, DomainModules.Concat(SynthesisModules));

    public static TheoryData<string> Syntheses => new(SynthesisModules);

    [Theory]
    [MemberData(nameof(Syntheses))]
    public void A_synthesis_module_reads_domain_modules_through_their_published_contracts_only(string module)
    {
        // Domain, Infrastructure and Api of a domain module are forbidden, and so is its Application layer except Contracts.
        // Another synthesis module (Reminders reads Budget, ADR 0034) is read through its published contracts too.
        var others = DomainModules.Concat(SynthesisModules.Where(m => m != module)).ToArray();
        var applicationTypes = Types.InAssembly(typeof(LifeOS.Application.Households.ResolveHouseholdForUserQuery).Assembly).GetTypes()
            .Where(t => t.Namespace is { } ns && others.Any(m => ns == $"LifeOS.Application.{m}" || ns.StartsWith($"LifeOS.Application.{m}.", StringComparison.Ordinal))
                && !others.Any(m => ns == $"LifeOS.Application.{m}.Contracts"))
            .Select(t => t.FullName!).ToArray();
        var forbidden = others.SelectMany(m => new[] { $"LifeOS.Domain.{m}", $"LifeOS.Infrastructure.{m}", $"LifeOS.Api.{m}" })
            .Concat(applicationTypes).ToArray();
        foreach (var assembly in Assemblies)
        {
            foreach (var ns in Namespaces(module))
            {
                var result = Types.InAssembly(assembly).That().ResideInNamespaceStartingWith(ns).ShouldNot().HaveDependencyOnAny(forbidden).GetResult();
                Assert.True(result.IsSuccessful, $"{ns} may only read published contracts: " + string.Join(", ", result.FailingTypeNames ?? []));
            }
        }
        Assert.NotEmpty(Types.InAssembly(typeof(Program).Assembly).That().ResideInNamespaceStartingWith($"LifeOS.Api.{module}").GetTypes());
    }

    [Fact]
    public void The_domain_layer_has_no_persistence_or_http_dependency()
    {
        var result = Types.InAssembly(typeof(Entity).Assembly)
            .ShouldNot().HaveDependencyOnAny("Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore", "Npgsql", "LifeOS.Application", "LifeOS.Infrastructure", "LifeOS.Api")
            .GetResult();
        Assert.True(result.IsSuccessful, string.Join(", ", result.FailingTypeNames ?? []));
    }

    [Fact]
    public void The_application_layer_depends_on_neither_infrastructure_nor_http()
    {
        var result = Types.InAssembly(typeof(LifeOS.Application.Households.ResolveHouseholdForUserQuery).Assembly)
            .ShouldNot().HaveDependencyOnAny("Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore", "Npgsql", "LifeOS.Infrastructure", "LifeOS.Api")
            .GetResult();
        Assert.True(result.IsSuccessful, string.Join(", ", result.FailingTypeNames ?? []));
    }

    [Fact]
    public void Module_endpoints_take_the_household_from_HouseholdContext()
    {
        // Resolving the household by hand is how isolation used to be forgotten (audit D1).
        var result = Types.InAssembly(typeof(Program).Assembly).That()
            .ResideInNamespaceStartingWith("LifeOS.Api.Food").Or().ResideInNamespaceStartingWith("LifeOS.Api.Sports")
            .ShouldNot().HaveDependencyOn("LifeOS.Application.Households.ResolveHouseholdForUserQuery")
            .GetResult();
        Assert.True(result.IsSuccessful, string.Join(", ", result.FailingTypeNames ?? []));
    }

    [Fact]
    public void The_rules_see_the_modules_that_already_exist()
    {
        // Guards against a rename silently emptying the rules above.
        Assert.NotEmpty(Types.InAssembly(typeof(Entity).Assembly).That().ResideInNamespaceStartingWith("LifeOS.Domain.Food").GetTypes());
        Assert.NotEmpty(Types.InAssembly(typeof(Entity).Assembly).That().ResideInNamespaceStartingWith("LifeOS.Domain.Households").GetTypes());
        Assert.NotEmpty(Types.InAssembly(typeof(Entity).Assembly).That().ResideInNamespaceStartingWith("LifeOS.Domain.Sports").GetTypes());
        Assert.NotEmpty(Types.InAssembly(typeof(Program).Assembly).That().ResideInNamespaceStartingWith("LifeOS.Api.Food").GetTypes());
        Assert.NotEmpty(Types.InAssembly(typeof(Program).Assembly).That().ResideInNamespaceStartingWith("LifeOS.Api.Sports").GetTypes());
        Assert.NotEmpty(Types.InAssembly(typeof(LifeOSDbContext).Assembly).That().ResideInNamespaceStartingWith("LifeOS.Infrastructure.Food").GetTypes());
    }
}
