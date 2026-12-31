using Cads.Cds.BuildingBlocks.Application.Commands;
using Cads.Cds.BuildingBlocks.Application.Queries;
using Cads.Cds.BuildingBlocks.Core.Domain.BusinessRules;
using FluentAssertions;
using MediatR;
using NetArchTest.Rules;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Cads.Cds.Tests.Unit.Architecture;

/// <summary>
/// Rules that need compiled types. Current violations are listed in <see cref="KnownExceptions"/>.
/// <para>
/// These tests load every Cads.Cds assembly in the test output folder (test and test-support assemblies are skipped)
/// and inspect the types with reflection and NetArchTest. A failure lists full type names.
/// </para>
/// <para>
/// If a test says a new type breaks a rule, fix the type; the fix for each rule is given on its constant below and in
/// <see cref="KnownExceptions"/>. If it says an entry is fixed, delete that entry from <see cref="KnownExceptions"/>.
/// </para>
/// </summary>
public class ConventionTests
{
    /// <summary>
    /// Checks: Core assemblies do not depend on any Application or Infrastructure assembly or on ApiSurface, and
    /// Application assemblies do not depend on any Infrastructure assembly. Inner layers define interfaces; outer layers implement them.
    /// Fix: move the type, or depend on an interface declared in the inner layer.
    /// </summary>
    public const string InnerLayerDependencies = "inner-layer-dependencies";
    /// <summary>
    /// Checks: every class that implements IBusinessRule has a name ending in "Rule".
    /// Fix: rename the class, for example MarkFailed becomes MarkFailedRule.
    /// </summary>
    public const string BusinessRuleNames = "business-rule-names";
    /// <summary>
    /// Checks: every class that implements IQuery has a name ending in "Query".
    /// Fix: rename the query and its handler.
    /// </summary>
    public const string QueryNames = "query-names";
    /// <summary>
    /// Checks: handlers use the shared command and query abstractions, not MediatR IRequestHandler directly,
    /// so logging, tracking and error handling apply to every request.
    /// Fix: implement ICommandHandler, ITrackedCommandHandler or IQueryHandler, or derive from a shared query handler base class.
    /// </summary>
    public const string DirectRequestHandlers = "direct-request-handlers";
    /// <summary>
    /// Checks: commands, queries and the shared base classes they inherit (such as PagedQuery) have no public setters.
    /// An init setter is allowed.
    /// Fix: use init or constructor parameters.
    /// </summary>
    public const string MutableRequests = "mutable-requests";
    /// <summary>
    /// Checks: classes in BuildingBlocks.Core.Domain have no public setters. State changes go through methods that apply the business rules.
    /// An init setter is allowed.
    /// Fix: make the setter private and add a method for the change.
    /// </summary>
    public const string MutableDomainTypes = "mutable-domain-types";

    // Production assemblies only: names starting Cads.Cds, minus test and test-support assemblies.
    private static readonly IReadOnlyList<Assembly> s_assemblies =
    [
        .. Directory.EnumerateFiles(AppContext.BaseDirectory, "Cads.Cds*.dll")
            .Select(path => Path.GetFileNameWithoutExtension(path))
            .Where(name => !name.Contains(".Tests", StringComparison.Ordinal)
                && !name.Contains(".Testing.", StringComparison.Ordinal))
            .Select(name => Assembly.Load(name))
    ];

    // Concrete classes only, so interfaces and abstract base types are not judged by these rules.
    private static readonly IReadOnlyList<Type> s_concreteTypes =
    [
        .. s_assemblies.SelectMany(assembly => assembly.GetTypes())
            .Where(type => type.IsClass && !type.IsAbstract)
    ];

    // Rule: inner-layer-dependencies. Uses NetArchTest to look for dependencies between assemblies.
    [Fact]
    public void GivenCoreAndApplicationLayers_ThenTheyDoNotDependOnOuterLayers()
    {
        var infrastructure = AssemblyNames(".Infrastructure");
        var outerThanCore = infrastructure
            .Concat(AssemblyNames(".Application"))
            .Append("Cads.Cds.ApiSurface")
            .ToArray();

        var failing = FailingDependencies(".Core", outerThanCore)
            .Concat(FailingDependencies(".Application", infrastructure));

        AssertMatchesKnown(InnerLayerDependencies, failing);
    }

    // Rule: business-rule-names.
    [Fact]
    public void GivenABusinessRule_ThenItsNameEndsWithRule()
    {
        var result = Types.InAssemblies(s_assemblies)
            .That().ImplementInterface(typeof(IBusinessRule))
            .Should().HaveNameEndingWith("Rule")
            .GetResult();

        AssertMatchesKnown(BusinessRuleNames, result.FailingTypeNames ?? []);
    }

    // Names commands consistently. There are no known exceptions, so any failure is a new breach: rename the command.
    [Fact]
    public void GivenACommand_ThenItsNameEndsWithCommand()
    {
        var commands = Implementing(typeof(ICommand<>));

        commands.Should().NotBeEmpty();
        commands.Where(type => !BaseName(type).EndsWith("Command", StringComparison.Ordinal))
            .Should().BeEmpty();
    }

    // Rule: query-names.
    [Fact]
    public void GivenAQuery_ThenItsNameEndsWithQuery()
    {
        var queries = Implementing(typeof(IQuery<>));

        queries.Should().NotBeEmpty();
        AssertMatchesKnown(QueryNames, queries
            .Where(type => !BaseName(type).EndsWith("Query", StringComparison.Ordinal))
            .Select(FullName));
    }

    // Rule: direct-request-handlers.
    [Fact]
    public void GivenAMediatRHandler_ThenItUsesTheCommandOrQueryAbstractions()
    {
        var handlers = Implementing(typeof(IRequestHandler<,>));

        handlers.Should().NotBeEmpty();
        AssertMatchesKnown(DirectRequestHandlers, handlers.Where(type => !UsesSharedAbstraction(type)).Select(FullName));
    }

    // Rule: mutable-requests.
    [Fact]
    public void GivenACommandOrQuery_ThenItHasNoPublicSetters()
    {
        var requests = Implementing(typeof(ICommand<>)).Concat(Implementing(typeof(IQuery<>))).ToList();

        // Include shared base classes such as PagedQuery.
        var withBases = requests.SelectMany(SelfAndCadsBaseTypes).Distinct();

        AssertMatchesKnown(MutableRequests, withBases.Where(HasPublicSetter).Select(FullName));
    }

    // Rule: mutable-domain-types.
    [Fact]
    public void GivenASharedDomainType_ThenItHasNoPublicSetters()
    {
        var domainTypes = s_concreteTypes
            .Where(type => type.Namespace?.StartsWith("Cads.Cds.BuildingBlocks.Core.Domain", StringComparison.Ordinal) == true)
            .ToList();

        domainTypes.Should().NotBeEmpty();
        AssertMatchesKnown(MutableDomainTypes, domainTypes.Where(HasPublicSetter).Select(FullName));
    }

    private static string[] AssemblyNames(string suffix) =>
    [
        .. s_assemblies.Select(assembly => assembly.GetName().Name!)
            .Where(name => name.EndsWith(suffix, StringComparison.Ordinal))
    ];

    private static IEnumerable<string> FailingDependencies(string layerSuffix, string[] forbidden)
    {
        var layer = s_assemblies.Where(assembly => assembly.GetName().Name!.EndsWith(layerSuffix, StringComparison.Ordinal));

        var result = Types.InAssemblies(layer)
            .ShouldNot().HaveDependencyOnAny(forbidden)
            .GetResult();

        return result.FailingTypeNames ?? [];
    }

    private static List<Type> Implementing(Type openInterface) =>
    [
        .. s_concreteTypes.Where(type => type.GetInterfaces()
            .Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == openInterface))
    ];

    private static bool UsesSharedAbstraction(Type type)
    {
        Type[] interfaces = [typeof(ICommandHandler<,>), typeof(ITrackedCommandHandler<,>), typeof(IQueryHandler<,>)];

        var usesInterface = type.GetInterfaces()
            .Any(i => i.IsGenericType && interfaces.Contains(i.GetGenericTypeDefinition()));

        // The shared query handler base classes live beside the query abstractions.
        var usesBaseClass = SelfAndCadsBaseTypes(type).Skip(1)
            .Any(baseType => baseType.Namespace?.StartsWith("Cads.Cds.BuildingBlocks.Application.Queries", StringComparison.Ordinal) == true);

        return usesInterface || usesBaseClass;
    }

    private static IEnumerable<Type> SelfAndCadsBaseTypes(Type type)
    {
        for (var current = type; current?.Namespace?.StartsWith("Cads.Cds", StringComparison.Ordinal) == true; current = current.BaseType)
        {
            yield return current.IsGenericType ? current.GetGenericTypeDefinition() : current;
        }
    }

    private static bool HasPublicSetter(Type type) =>
        type.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Any(property => property.SetMethod is { IsPublic: true } setter
                && !setter.ReturnParameter.GetRequiredCustomModifiers().Contains(typeof(IsExternalInit)));

    private static string BaseName(Type type) => type.Name.Split('`')[0];

    private static string FullName(Type type) => type.FullName!.Split('`')[0];

    // Compares in both directions: a failing type missing from KnownExceptions is a new breach (fix the code),
    // and a listed type that no longer fails is a fixed breach (delete the entry).
    private static void AssertMatchesKnown(string rule, IEnumerable<string> failing)
    {
        var found = failing.Select(name => name.Split('`')[0]).Distinct().Order(StringComparer.Ordinal).ToList();
        var known = KnownExceptions.ByRule[rule];

        found.Except(known).Should().BeEmpty("the '{0}' rule applies to new code (see architecture-review)", rule);
        known.Except(found).Should().BeEmpty("fixed '{0}' entries must be removed from KnownExceptions", rule);
    }
}