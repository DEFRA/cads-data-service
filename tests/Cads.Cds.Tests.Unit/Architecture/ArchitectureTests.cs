using FluentAssertions;

namespace Cads.Cds.Tests.Unit.Architecture;

public class ArchitectureTests
{
    private static readonly Lazy<IReadOnlyDictionary<string, IReadOnlyList<string>>> s_violations =
        new(() => ArchitectureRules.FindViolations(ArchitectureRules.FindRepositoryRoot()));

    [Theory]
    [InlineData(ArchitectureRules.ProjectReferences)]
    [InlineData(ArchitectureRules.InnerLayerUsings)]
    [InlineData(ArchitectureRules.ThinEndpoints)]
    [InlineData(ArchitectureRules.ModuleTypeNames)]
    [InlineData(ArchitectureRules.SharedNameClashes)]
    [InlineData(ArchitectureRules.ModelsInServices)]
    [InlineData(ArchitectureRules.SharedEntityConfiguration)]
    [InlineData(ArchitectureRules.DbContextLocation)]
    [InlineData(ArchitectureRules.FolderSpelling)]
    public void GivenAnArchitectureRule_ThenThereAreNoNewViolations(string rule)
    {
        var newViolations = s_violations.Value[rule].Except(KnownExceptions.ByRule[rule]);

        newViolations.Should().BeEmpty("the '{0}' rule applies to new code (see architecture-review)", rule);
    }

    [Theory]
    [InlineData(ArchitectureRules.ProjectReferences)]
    [InlineData(ArchitectureRules.InnerLayerUsings)]
    [InlineData(ArchitectureRules.ThinEndpoints)]
    [InlineData(ArchitectureRules.ModuleTypeNames)]
    [InlineData(ArchitectureRules.SharedNameClashes)]
    [InlineData(ArchitectureRules.ModelsInServices)]
    [InlineData(ArchitectureRules.SharedEntityConfiguration)]
    [InlineData(ArchitectureRules.DbContextLocation)]
    [InlineData(ArchitectureRules.FolderSpelling)]
    public void GivenAKnownException_ThenItStillApplies(string rule)
    {
        var fixedEntries = KnownExceptions.ByRule[rule].Except(s_violations.Value[rule]);

        fixedEntries.Should().BeEmpty("fixed '{0}' entries must be removed from KnownExceptions", rule);
    }
}