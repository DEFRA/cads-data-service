using Cads.Cds.SystemAdmin.Core.DTOs.Generation;
using Cads.Cds.SystemAdmin.Endpoints.Generation.Requests;
using Cads.Cds.SystemAdmin.Testing.Support.ApiClients;
using Cads.Cds.SystemAdmin.Tests.Component.TestFixtures;
using FluentAssertions;
using System.Globalization;

namespace Cads.Cds.SystemAdmin.Tests.Component.Generation.Endpoints;

public class GenerationDependencyEndpointTests(SystemAdminTestFixture testFixture) : IClassFixture<SystemAdminTestFixture>
{
    private readonly SystemAdminTestFixture _testFixture = testFixture;
    private HttpClient _httpClient => _testFixture.HttpClient;

    [Fact]
    public async Task GivenValidGenerationDependencyRequest_For_cts_schema_ctLocations_ShouldSucceed()
    {
        var response = await GenerationTestClient.GetDependenciesAsync(
            _httpClient,
            "cts",
            "ct_locations",
            TestContext.Current.CancellationToken);

        response.IsSuccessStatusCode.Should().BeTrue();

        var dto = await GenerationTestClient.ReadDtoAsync<List<string>>(
            response,
            TestContext.Current.CancellationToken);

        dto.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task GivenValidGenerationDependencyRequest_For_ctsaudit_schema_ctLocations_ShouldSucceed()
    {
        var response = await GenerationTestClient.GetDependenciesAsync(
            _httpClient,
            "cts-audit",
            "ct_locations",
            TestContext.Current.CancellationToken);

        response.IsSuccessStatusCode.Should().BeTrue();

        var dto = await GenerationTestClient.ReadDtoAsync<List<string>>(
            response,
            TestContext.Current.CancellationToken);

        dto.Should().BeEmpty();
    }

    [Fact]
    public async Task GivenValidGenerationDependencyRequest_For_ctstransactions_schema_ctLocations_ShouldSucceed()
    {
        var response = await GenerationTestClient.GetDependenciesAsync(
            _httpClient,
            "cts-transactions",
            "ct_locations",
            TestContext.Current.CancellationToken);

        response.IsSuccessStatusCode.Should().BeTrue();

        var dto = await GenerationTestClient.ReadDtoAsync<List<string>>(
            response,
            TestContext.Current.CancellationToken);

        dto.Should().BeEmpty();
    }

    [Fact]
    public async Task GivenDependencyGenerationRequest_WithChildOverride_ShouldGenerateChildRowsReferencingParentKeys()
    {
        var request = new CreateDependencyGenerationRequest
        {
            Scenario = "ct_location_bulk_scenario",
            RowCount = 2,
            BatchId = 400,
            DependencyOverrides = new Dictionary<string, CreateGenerationRequest>
            {
                ["ct_location_identifier_bulk_scenario"] = new()
                {
                    Scenario = "ct_location_identifier_bulk_scenario",
                    RowCount = 3,
                    BatchId = 401
                }
            }
        };

        var response = await GenerationTestClient.CreateWithDependenciesAsync(
            _httpClient,
            request,
            TestContext.Current.CancellationToken);

        response.IsSuccessStatusCode.Should().BeTrue();

        var dto = await GenerationTestClient.ReadDtoAsync<CreateDependencyGenerationResponseDto>(
            response,
            TestContext.Current.CancellationToken);

        dto.Should().NotBeNull();

        var results = dto.Results.ToArray();
        results.Should().HaveCountGreaterThanOrEqualTo(1);

        var parent = results[0];
        var child1 = results[1];
        var child2 = results[2];

        parent.FileName.Should().Contain("CT_LOCATIONS").And.Contain("BULK").And.Contain("_00400_");
        child1.FileName.Should().Contain("CT_LOCATION_IDENTIFIERS").And.Contain("BULK").And.Contain("_00401_");
        child2.FileName.Should().Contain("CT_LOCATION_PARTY_RELS").And.Contain("BULK").And.Contain("_00401_");

        var parentKeys = parent.BusinessKeys.ToArray();
        parentKeys.Should().HaveCount(2);

        child1.BusinessKeys.Should().HaveCount(6);      // 2 parents x 3 child rows each
        child1.BusinessKeys.Should().OnlyHaveUniqueItems();
        child1.BusinessKeys.Should().NotIntersectWith(parentKeys);

        child2.BusinessKeys.Should().HaveCount(6);      // 2 parents x 3 child rows each
        child2.BusinessKeys.Should().OnlyHaveUniqueItems();
        child2.BusinessKeys.Should().NotIntersectWith(parentKeys);

        GetDecimalColumn(parent, "LOC_ID").Should().Equal(parentKeys);
        GetDecimalColumn(child1, "LID_ID").Should().Equal(child1.BusinessKeys);

        // Each parent key is referenced by its own block of 3 child rows, in order
        GetDecimalColumn(child1, "LID_LOC_ID").Should().Equal(
           parentKeys[0], parentKeys[0], parentKeys[0],
           parentKeys[1], parentKeys[1], parentKeys[1]);

        GetDecimalColumn(child2, "LPR_LOC_ID").Should().Equal(
            parentKeys[0], parentKeys[0], parentKeys[0],
            parentKeys[1], parentKeys[1], parentKeys[1]);
    }

    [Fact]
    public async Task GivenDependencyGenerationRequest_WithoutChildOverride_ShouldDefaultChildRowCountAndBatchIdFromRoot()
    {
        var request = new CreateDependencyGenerationRequest
        {
            Scenario = "ct_location_bulk_scenario",
            RowCount = 2,
            BatchId = 402
        };

        var response = await GenerationTestClient.CreateWithDependenciesAsync(
            _httpClient,
            request,
            TestContext.Current.CancellationToken);

        response.IsSuccessStatusCode.Should().BeTrue();

        var dto = await GenerationTestClient.ReadDtoAsync<CreateDependencyGenerationResponseDto>(
            response,
            TestContext.Current.CancellationToken);

        var results = dto!.Results.ToArray();
        results.Should().HaveCountGreaterThanOrEqualTo(3);

        var parent = results[0];
        var child1 = results[1];
        var child2 = results[2];

        child1.FileName.Should().Contain("CT_LOCATION_IDENTIFIERS").And.Contain("_00402_");

        child2.FileName.Should().Contain("CT_LOCATION_PARTY_RELS").And.Contain("_00402_");

        var parentKeys = parent.BusinessKeys.ToArray();
        child1.BusinessKeys.Should().HaveCount(4);      // 2 parents x 2 child rows each

        GetDecimalColumn(child1, "LID_LOC_ID").Should().Equal(
            parentKeys[0], parentKeys[0],
            parentKeys[1], parentKeys[1]);

        GetDecimalColumn(child2, "LPR_LOC_ID").Should().Equal(
            parentKeys[0], parentKeys[0],
            parentKeys[1], parentKeys[1]);
    }

    [Fact]
    public async Task GivenDependencyGenerationRequest_WithoutRowCount_ShouldFail()
    {
        var request = new CreateDependencyGenerationRequest
        {
            Scenario = "ct_location_bulk_scenario",
            BatchId = 400
        };

        var response = await GenerationTestClient.CreateWithDependenciesAsync(
            _httpClient,
            request,
            TestContext.Current.CancellationToken);

        response.IsSuccessStatusCode.Should().BeFalse();
    }

    [Fact]
    public async Task GivenDependencyGenerationRequest_WithUpdateKeys_ShouldFail()
    {
        var request = new CreateDependencyGenerationRequest
        {
            Scenario = "ct_location_bulk_scenario",
            RowCount = 1,
            BatchId = 400,
            UpdateBusinessKeys = [1]
        };

        var response = await GenerationTestClient.CreateWithDependenciesAsync(
            _httpClient,
            request,
            TestContext.Current.CancellationToken);

        response.IsSuccessStatusCode.Should().BeFalse();
    }

    [Fact]
    public async Task GivenDependencyGenerationRequest_WithDeleteKeys_ShouldFail()
    {
        var request = new CreateDependencyGenerationRequest
        {
            Scenario = "ct_location_bulk_scenario",
            RowCount = 1,
            BatchId = 400,
            DeleteBusinessKeys = [1]
        };

        var response = await GenerationTestClient.CreateWithDependenciesAsync(
            _httpClient,
            request,
            TestContext.Current.CancellationToken);

        response.IsSuccessStatusCode.Should().BeFalse();
    }

    [Fact]
    public async Task GivenDependencyGenerationRequest_WithUpdateKeysInChildOverride_ShouldFail()
    {
        var request = new CreateDependencyGenerationRequest
        {
            Scenario = "ct_location_bulk_scenario",
            RowCount = 1,
            BatchId = 400,
            DependencyOverrides = new Dictionary<string, CreateGenerationRequest>
            {
                ["ct_location_identifier_bulk_scenario"] = new()
                {
                    Scenario = "ct_location_identifier_bulk_scenario",
                    RowCount = 1,
                    BatchId = 401,
                    UpdateBusinessKeys = [1]
                }
            }
        };

        var response = await GenerationTestClient.CreateWithDependenciesAsync(
            _httpClient,
            request,
            TestContext.Current.CancellationToken);

        response.IsSuccessStatusCode.Should().BeFalse();
    }

    [Fact]
    public async Task GivenDependencyGenerationRequest_ForScenarioWithoutDependencyGraph_ShouldFail()
    {
        var request = new CreateDependencyGenerationRequest
        {
            Scenario = "ct_location_identifier_bulk_scenario",
            RowCount = 1,
            BatchId = 400
        };

        var response = await GenerationTestClient.CreateWithDependenciesAsync(
            _httpClient,
            request,
            TestContext.Current.CancellationToken);

        response.IsSuccessStatusCode.Should().BeFalse();
    }

    private static decimal[] GetDecimalColumn(CreateGenerationResponseDto generation, string column)
    {
        var lines = generation.Content.Split('\n', StringSplitOptions.RemoveEmptyEntries);

        // The header row has a leading "C" prefix that data rows don't, so data index = header index - 1.
        var index = Array.IndexOf(lines[1].TrimEnd('\r').Split('|'), column) - 1;
        index.Should().BeGreaterThanOrEqualTo(0, $"column {column} should exist in the file");

        return [.. lines
        .Where(line => line.StartsWith("D|", StringComparison.Ordinal))
        .Select(line => decimal.Parse(line.TrimEnd('\r').Split('|')[index], CultureInfo.InvariantCulture))];
    }
}