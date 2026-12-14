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
/// </summary>
public class ConventionTests
{
    public const string InnerLayerDependencies = "inner-layer-dependencies";
    public const string BusinessRuleNames = "business-rule-names";
    public const string QueryNames = "query-names";
    public const string DirectRequestHandlers = "direct-request-handlers";
    public const string MutableRequests = "mutable-requests";
    public const string MutableDomainTypes = "mutable-domain-types";

    private static readonly IReadOnlyList<Assembly> s_assemblies =
    [
        .. Directory.EnumerateFiles(AppContext.BaseDirectory, "Cads.Cds*.dll")
            .Select(path => Path.GetFileNameWithoutExtension(path))
            .Where(name => !name.Contains(".Tests", StringComparison.Ordinal)
                && !name.Contains(".Testing.", StringComparison.Ordinal))
            .Select(name => Assembly.Load(name))
    ];

    private static readonly IReadOnlyList<Type> s_concreteTypes =
    [
        .. s_assemblies.SelectMany(assembly => assembly.GetTypes())
            .Where(type => type.IsClass && !type.IsAbstract)
    ];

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

    [Fact]
    public void GivenABusinessRule_ThenItsNameEndsWithRule()
    {
        var result = Types.InAssemblies(s_assemblies)
            .That().ImplementInterface(typeof(IBusinessRule))
            .Should().HaveNameEndingWith("Rule")
            .GetResult();

        AssertMatchesKnown(BusinessRuleNames, result.FailingTypeNames ?? []);
    }

    [Fact]
    public void GivenACommand_ThenItsNameEndsWithCommand()
    {
        var commands = Implementing(typeof(ICommand<>));

        commands.Should().NotBeEmpty();
        commands.Where(type => !BaseName(type).EndsWith("Command", StringComparison.Ordinal))
            .Should().BeEmpty();
    }

    [Fact]
    public void GivenAQuery_ThenItsNameEndsWithQuery()
    {
        var queries = Implementing(typeof(IQuery<>));

        queries.Should().NotBeEmpty();
        AssertMatchesKnown(QueryNames, queries
            .Where(type => !BaseName(type).EndsWith("Query", StringComparison.Ordinal))
            .Select(FullName));
    }

    [Fact]
    public void GivenAMediatRHandler_ThenItUsesTheCommandOrQueryAbstractions()
    {
        var handlers = Implementing(typeof(IRequestHandler<,>));

        handlers.Should().NotBeEmpty();
        AssertMatchesKnown(DirectRequestHandlers, handlers.Where(type => !UsesSharedAbstraction(type)).Select(FullName));
    }

    [Fact]
    public void GivenACommandOrQuery_ThenItHasNoPublicSetters()
    {
        var requests = Implementing(typeof(ICommand<>)).Concat(Implementing(typeof(IQuery<>))).ToList();

        // Include shared base classes such as PagedQuery.
        var withBases = requests.SelectMany(SelfAndCadsBaseTypes).Distinct();

        AssertMatchesKnown(MutableRequests, withBases.Where(HasPublicSetter).Select(FullName));
    }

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

    private static void AssertMatchesKnown(string rule, IEnumerable<string> failing)
    {
        var found = failing.Select(name => name.Split('`')[0]).Distinct().Order(StringComparer.Ordinal).ToList();
        var known = KnownExceptions.ByRule[rule];

        found.Except(known).Should().BeEmpty("the '{0}' rule applies to new code (see architecture-review)", rule);
        known.Except(found).Should().BeEmpty("fixed '{0}' entries must be removed from KnownExceptions", rule);
    }
}