using Cads.Cds.BuildingBlocks.Testing.Support.TestFixtures.Containers;
using Cads.Cds.SystemAdmin.Core.DTOs.Generation;
using Cads.Cds.SystemAdmin.Endpoints.Generation.Requests;
using Cads.Cds.SystemAdmin.Testing.Support.ApiClients;
using FluentAssertions;
using System.Globalization;

namespace Cads.Cds.SystemAdmin.Tests.Integration.Generation.Endpoints;

[Collection("SystemAdminIntegration"), Trait("Dependence", "testcontainers")]
public class GenerationEndpointTests(ApiContainerFixture apiContainerFixture)
{
    private HttpClient _httpClient => apiContainerFixture.CreateBasicClient();

    private static readonly string[] s_locationBulkColumnHeaders =
    [
        "RECORD_TYPE", "RECORD_COUNT", "LOC_RECEIVE_PPAF_FLAG", "LOC_ID", "LOC_SLT_ID",
        "LOC_LTY_ID", "LOC_CTY_ID", "LOC_RECEIVE_LABELS_FLAG", "LOC_EFFECTIVE_FROM", "LOC_EFFECTIVE_TO",
        "LOC_CESSATION_REASON", "LOC_PREMISES_TYPE", "LOC_COMMENTS", "LOC_MAP_REFERENCE", "LOC_SOURCE_IDENTIFIER",
        "LOC_SOURCE_REFERENCE", "LOC_TEL_NUMBER", "LOC_MOBILE_NUMBER", "LOC_FAX_NUMBER", "LOC_EMAIL_ADDRESS",
        "LOC_CURRENT_STATUS", "LOC_CURRENT_USER", "LOC_CURRENT_MODIFIED_DATE", "LOC_CURRENT_PID", "LOC_REASON_CODE",
        "LOC_VERSION"
    ];

    private static readonly string[] s_locationDeltaColumnHeaders =
    [
        "RECORD_TYPE", "RECORD_COUNT", "LOC_RECEIVE_PPAF_FLAG", "LOC_ID", "LOC_SLT_ID",
        "LOC_LTY_ID", "LOC_CTY_ID", "LOC_RECEIVE_LABELS_FLAG", "LOC_EFFECTIVE_FROM", "LOC_EFFECTIVE_TO",
        "LOC_CESSATION_REASON", "LOC_PREMISES_TYPE", "LOC_COMMENTS", "LOC_MAP_REFERENCE", "LOC_SOURCE_IDENTIFIER",
        "LOC_SOURCE_REFERENCE", "LOC_TEL_NUMBER", "LOC_MOBILE_NUMBER", "LOC_FAX_NUMBER", "LOC_EMAIL_ADDRESS",
        "LOC_CURRENT_STATUS", "LOC_CURRENT_USER", "LOC_CURRENT_MODIFIED_DATE", "LOC_CURRENT_PID", "LOC_REASON_CODE",
        "LOC_VERSION", "LOC_AUD_ID", "LOC_AUD_TYPE", "LOC_AUD_DATETIME"
    ];

    // # Get scenarios

    private static readonly string[] s_locationPartyRelBulkColumnHeaders =
    [
        "RECORD_TYPE", "RECORD_COUNT", "LPR_ID", "LPR_LOC_ID", "LPR_LPT_ID", "LPR_PAR_ID",
        "LPR_EFFECTIVE_FROM_DATE", "LPR_EFFECTIVE_TO_DATE", "LPR_CESSATION_REASON", "LPR_COMMENTS",
        "LPR_CURRENT_USER", "LPR_CURRENT_MODIFIED_DATE", "LPR_CURRENT_STATUS", "LPR_CURRENT_PID", "LPR_VERSION"
    ];

    [Fact]
    public async Task GivenValidGetScenariosRequest_WhenCreateRequested_ShouldSucceed()
    {
        var response = await GenerationTestClient.GetScenarios(
            _httpClient,
            TestContext.Current.CancellationToken);

        response.IsSuccessStatusCode.Should().BeTrue();

        var dto = await GenerationTestClient.ReadDtoAsync<GetScenariosResponseDto>(
            response,
            TestContext.Current.CancellationToken);

        dto.Should().NotBeNull();
        dto.Scenarios.Should().NotBeNull();
        dto.Scenarios.Should().HaveCountGreaterThanOrEqualTo(1);

        dto.Scenarios.Should().Contain(scenario =>
            scenario.Name == "ct_location_bulk_scenario" &&
            scenario.TableName == "ct_locations");

        dto.Scenarios.Should().Contain(scenario =>
            scenario.Name == "ct_location_daily_delta_scenario" &&
            scenario.TableName == "ct_locations");

        dto.Scenarios.Should().Contain(scenario =>
            scenario.Name == "ct_location_identifier_bulk_scenario" &&
            scenario.TableName == "ct_location_identifiers");

        dto.Scenarios.Should().Contain(scenario =>
            scenario.Name == "ct_location_party_rel_bulk_scenario" &&
            scenario.TableName == "ct_location_party_rels");

        dto.Scenarios.Should().Contain(scenario =>
            scenario.Name == "ct_location_relationship_bulk_scenario" &&
            scenario.TableName == "ct_location_relationships");

        dto.Scenarios.Should().Contain(scenario =>
            scenario.Name == "ct_location_identifier_delta_scenario" &&
            scenario.TableName == "ct_location_identifiers");

        dto.Scenarios.Should().Contain(scenario =>
            scenario.Name == "ct_location_party_rel_delta_scenario" &&
            scenario.TableName == "ct_location_party_rels");
    }

    // # BULK

    // ## BULK: Sad

    [Fact]
    public async Task GivenInvalidGenerationRequest_WhenCreateRequested_ShouldFail()
    {
        var request = new CreateGenerationRequest
        {
            Scenario = "invalid_scenario",
        };

        var response = await GenerationTestClient.CreateAsync(
            _httpClient,
            request,
            TestContext.Current.CancellationToken);

        response.IsSuccessStatusCode.Should().BeFalse();
    }

    [Fact]
    public async Task GivenBulkRequestWithUpdateKeys_WhenCreateRequested_ShouldFail()
    {
        var request = new CreateGenerationRequest
        {
            Scenario = "ct_location_bulk_scenario",
            BatchId = 2,
            RowCount = 1,
            UpdateBusinessKeys = [1]
        };

        var response = await GenerationTestClient.CreateAsync(
            _httpClient, request,
            TestContext.Current.CancellationToken);

        response.IsSuccessStatusCode.Should().BeFalse();
    }

    [Fact]
    public async Task GivenBulkRequestWithoutRowCount_WhenCreateRequested_ShouldFail()
    {
        var request = new CreateGenerationRequest
        {
            Scenario = "ct_location_bulk_scenario",
            BatchId = 2
        };

        var response = await GenerationTestClient.CreateAsync(
            _httpClient,
            request,
            TestContext.Current.CancellationToken);

        response.IsSuccessStatusCode.Should().BeFalse();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(100000)]
    public async Task GivenBulkRequestWithInvalidBatchId_WhenCreateRequested_ShouldFail(int batchId)
    {
        var request = new CreateGenerationRequest
        {
            Scenario = "ct_location_bulk_scenario",
            BatchId = batchId,
            RowCount = 1
        };

        var response = await GenerationTestClient.CreateAsync(
            _httpClient,
            request,
            TestContext.Current.CancellationToken);

        response.IsSuccessStatusCode.Should().BeFalse();
    }

    [Fact]
    public async Task GivenBulkRequestWithDuplicateUpdateKeys_WhenCreateRequested_ShouldFail()
    {
        var request = new CreateGenerationRequest
        {
            Scenario = "ct_location_bulk_scenario",
            BatchId = 2,
            RowCount = 1,
            UpdateBusinessKeys = [1, 1]
        };

        var response = await GenerationTestClient.CreateAsync(
            _httpClient,
            request,
            TestContext.Current.CancellationToken);

        response.IsSuccessStatusCode.Should().BeFalse();
    }

    [Fact]
    public async Task GivenBulkRequestWithEmptyUpdateKeys_WhenCreateRequested_ShouldFail()
    {
        var request = new CreateGenerationRequest
        {
            Scenario = "ct_location_bulk_scenario",
            BatchId = 2,
            RowCount = 1,
            UpdateBusinessKeys = []
        };

        var response = await GenerationTestClient.CreateAsync(
            _httpClient,
            request,
            TestContext.Current.CancellationToken);

        response.IsSuccessStatusCode.Should().BeFalse();
    }

    // ## BULK: Happy

    [Fact]
    public async Task GivenValidBatchGenerationRequest_WhenCreateRequested_ShouldSucceed()
    {
        var request = new CreateGenerationRequest
        {
            Scenario = "ct_location_bulk_scenario",
            RowCount = 10,
            BatchId = 123
        };

        var response = await GenerationTestClient.CreateAsync(
            _httpClient,
            request,
            TestContext.Current.CancellationToken);

        response.IsSuccessStatusCode.Should().BeTrue();

        var dto = await GenerationTestClient.ReadDtoAsync(
            response,
            TestContext.Current.CancellationToken);

        dto.Should().NotBeNull();
        dto.FileName.Should().NotBeNullOrEmpty();
        dto.FileName.Should().Contain("CT_LOCATIONS");
        dto.FileName.Should().Contain("BULK");
        dto.FileName.Should().Contain("_00123_");
        dto.GroupKey.Should().NotBeNullOrEmpty();
        dto.GroupKey.Should().Contain("CT_LOCATIONS");
        dto.GroupKey.Should().Contain("BULK");
        dto.BusinessKeys.Should().NotBeNull();
        dto.BusinessKeys.Should().HaveCount(10);

        var content = dto.Content.Split("\n");

        content.Should().NotBeNull();
        content.Length.Should().Be(13);

        var header = content[0];
        header.Should().NotBeNullOrEmpty();
        header.Should().Contain("H|");

        var columnHeader = content[1];
        columnHeader.Should().NotBeNullOrEmpty();
        columnHeader.Should().Contain("C|");

        var data = content.Where(i => i.StartsWith("D|"));
        data.Should().NotBeNullOrEmpty();
        data.Count().Should().Be(10);

        AssertColumnHeaders(columnHeader, content[2], s_locationBulkColumnHeaders);

        var footer = content[12];
        footer.Should().NotBeNullOrEmpty();
        footer.Should().Contain("T|");
    }

    [Fact]
    public async Task GivenLocationBulkGenerationRequest_WhenGenerated_ShouldWriteAllocatedSequenceKeysToRows()
    {
        var generation = await GenerateLocationBulkAsync(batchId: 321, rowCount: 3);
        var businessKeys = generation.BusinessKeys.ToArray();

        businessKeys.Should().HaveCount(3);
        businessKeys.Should().OnlyHaveUniqueItems();
        businessKeys.Should().BeInAscendingOrder();
        AssertGeneratedBusinessKeysMatchRows(generation, "LOC_ID");
    }

    [Fact]
    public async Task GivenLocationIdentifierBulkGenerationRequest_WhenGenerated_ShouldWriteAllocatedSequenceKeysToRows()
    {
        var generation = await GenerateLocationIdentifierBulkAsync(batchId: 321, rowCount: 3);
        var businessKeys = generation.BusinessKeys.ToArray();

        businessKeys.Should().HaveCount(3);
        businessKeys.Should().OnlyHaveUniqueItems();
        businessKeys.Should().BeInAscendingOrder();
        AssertGeneratedBusinessKeysMatchRows(generation, "LID_ID");
    }

    [Fact]
    public async Task GivenValidLocationPartyRelBulkGenerationRequest_WhenGenerated_ShouldReturnDataAndAllocatedBusinessKeys()
    {
        var request = new CreateGenerationRequest
        {
            Scenario = "ct_location_party_rel_bulk_scenario",
            RowCount = 3,
            BatchId = 321
        };

        var response = await GenerationTestClient.CreateAsync(
            _httpClient,
            request,
            TestContext.Current.CancellationToken);

        var responseBody = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        response.IsSuccessStatusCode.Should().BeTrue(responseBody);

        var generation = await GenerationTestClient.ReadDtoAsync(
            response,
            TestContext.Current.CancellationToken);

        generation.Should().NotBeNull();
        generation.FileName.Should().Contain("CT_LOCATION_PARTY_RELS");
        generation.GroupKey.Should().Contain("CT_LOCATION_PARTY_RELS");
        generation.BusinessKeys.Should().HaveCount(3);
        generation.BusinessKeys.Should().OnlyHaveUniqueItems();
        generation.BusinessKeys.Should().BeInAscendingOrder();

        var content = generation.Content.Split("\n", StringSplitOptions.RemoveEmptyEntries);
        content.Should().HaveCount(6);
        AssertColumnHeaders(content[1], content[2], s_locationPartyRelBulkColumnHeaders);
        content.Count(line => line.StartsWith("D|", StringComparison.Ordinal)).Should().Be(3);
        AssertGeneratedBusinessKeysMatchRows(generation, "LPR_ID");
    }

    [Fact]
    public async Task GivenMultipleLocationBulkGenerationRequests_WhenGenerated_ShouldAllocateNewSequenceKeys()
    {
        var firstGeneration = await GenerateLocationBulkAsync(batchId: 322, rowCount: 3);
        var secondGeneration = await GenerateLocationBulkAsync(batchId: 323, rowCount: 3);
        var firstBusinessKeys = firstGeneration.BusinessKeys.ToArray();
        var secondBusinessKeys = secondGeneration.BusinessKeys.ToArray();

        secondBusinessKeys.Should().OnlyContain(key => key > firstBusinessKeys.Max());
        AssertGeneratedBusinessKeysMatchRows(firstGeneration, "LOC_ID");
        AssertGeneratedBusinessKeysMatchRows(secondGeneration, "LOC_ID");
    }

    [Fact]
    public async Task GivenMultipleLocationIdentifierBulkGenerationRequests_WhenGenerated_ShouldAllocateNewSequenceKeys()
    {
        var firstGeneration = await GenerateLocationIdentifierBulkAsync(batchId: 322, rowCount: 3);
        var secondGeneration = await GenerateLocationIdentifierBulkAsync(batchId: 323, rowCount: 3);
        var firstBusinessKeys = firstGeneration.BusinessKeys.ToArray();
        var secondBusinessKeys = secondGeneration.BusinessKeys.ToArray();

        secondBusinessKeys.Should().OnlyContain(key => key > firstBusinessKeys.Max());
        AssertGeneratedBusinessKeysMatchRows(firstGeneration, "LID_ID");
        AssertGeneratedBusinessKeysMatchRows(secondGeneration, "LID_ID");
    }

    [Fact]
    public async Task GivenValidLocationRelationshipBulkGenerationRequest_WhenGenerated_ShouldReturnDataAndAllocatedBusinessKeys()
    {
        var request = new CreateGenerationRequest
        {
            Scenario = "ct_location_relationship_bulk_scenario",
            RowCount = 3,
            BatchId = 321
        };

        var response = await GenerationTestClient.CreateAsync(
            _httpClient,
            request,
            TestContext.Current.CancellationToken);

        var responseBody = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        response.IsSuccessStatusCode.Should().BeTrue(responseBody);

        var generation = await GenerationTestClient.ReadDtoAsync(
            response,
            TestContext.Current.CancellationToken);

        generation.Should().NotBeNull();
        generation.FileName.Should().Contain("CT_LOCATION_RELATIONSHIPS");
        generation.GroupKey.Should().Contain("CT_LOCATION_RELATIONSHIPS");
        generation.BusinessKeys.Should().HaveCount(3);
        generation.BusinessKeys.Should().OnlyHaveUniqueItems();
        generation.BusinessKeys.Should().BeInAscendingOrder();

        var lines = generation.Content.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        lines.Should().HaveCount(6);
        lines[0].Should().StartWith("H|");
        lines[1].Should().StartWith("C|");
        lines[^1].Should().StartWith("T|");
        lines.Count(line => line.StartsWith("D|", StringComparison.Ordinal)).Should().Be(3);
        AssertGeneratedBusinessKeysMatchRows(generation, "LLR_ID");
    }

    // # DELTA

    // # DELTA: Sad

    [Fact]
    public async Task GivenUpdateAndDeleteOverlap_WhenCreateRequested_ShouldFail()
    {
        var request = new CreateGenerationRequest
        {
            Scenario = "ct_location_daily_delta_scenario",
            BatchId = 2,
            UpdateBusinessKeys = [1],
            DeleteBusinessKeys = [1]
        };

        var response = await GenerationTestClient.CreateAsync(
            _httpClient,
            request,
            TestContext.Current.CancellationToken);

        response.IsSuccessStatusCode.Should().BeFalse();
    }

    // # DELTA: Happy

    [Fact]
    public async Task GivenMixedLocationDeltaGenerationRequest_WhenCreateRequested_ShouldSucceed()
    {
        var request = new CreateGenerationRequest
        {
            Scenario = "ct_location_daily_delta_scenario",
            BatchId = 1,
            RowCount = 2,
            UpdateBusinessKeys = [900000004, 900000005],
            DeleteBusinessKeys = [900000006]
        };

        var response = await GenerationTestClient.CreateAsync(
            _httpClient,
            request,
            TestContext.Current.CancellationToken);

        response.IsSuccessStatusCode.Should().BeTrue();

        var dto = await GenerationTestClient.ReadDtoAsync(
            response,
            TestContext.Current.CancellationToken);

        dto.Should().NotBeNull();
        dto.FileName.Should().NotBeNullOrEmpty();
        dto.FileName.Should().Contain("CT_LOCATIONS");
        dto.FileName.Should().Contain("ETE");

        dto.GroupKey.Should().NotBeNullOrEmpty();
        dto.GroupKey.Should().Contain("CT_LOCATIONS");
        dto.GroupKey.Should().Contain("ETE");

        dto.BusinessKeys.Should().HaveCount(5);
        dto.InsertedBusinessKeys.Should().HaveCount(2);
        dto.BusinessKeys.Skip(2).Should().Equal(900000004m, 900000005m, 900000006m);

        var lines = dto.Content.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        lines.Should().HaveCount(2 + 5 + 1);   // H, C, 5 data rows, T

        lines[0].Should().StartWith("H|");
        lines[1].Should().StartWith("C|");
        lines[^1].Should().StartWith("T|");

        AssertColumnHeaders(lines[1].TrimEnd('\r'), lines[2].TrimEnd('\r'), s_locationDeltaColumnHeaders);

        GetAuditTypes(lines).Should().Equal("I", "I", "U", "U", "D");
    }

    [Fact]
    public async Task GivenLocationDeltaGenerationRequest_WithDeleteKeysOnly_WhenCreateRequested_ShouldWriteDeleteRows()
    {
        var request = new CreateGenerationRequest
        {
            Scenario = "ct_location_daily_delta_scenario",
            BatchId = 1,
            DeleteBusinessKeys = [21, 22, 23]
        };

        var response = await GenerationTestClient.CreateAsync(
            _httpClient,
            request,
            TestContext.Current.CancellationToken);

        response.IsSuccessStatusCode.Should().BeTrue();

        var dto = await GenerationTestClient.ReadDtoAsync(
            response,
            TestContext.Current.CancellationToken);

        dto.Should().NotBeNull();
        dto.FileName.Should().Contain("CT_LOCATIONS").And.Contain("ETE");
        dto.GroupKey.Should().Contain("CT_LOCATIONS").And.Contain("ETE");
        dto.BusinessKeys.Should().Equal(21m, 22m, 23m);
        dto.InsertedBusinessKeys.Should().BeEmpty();

        var lines = dto.Content.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        lines.Should().HaveCount(6); // H, C, 3 data rows, T
        AssertColumnHeaders(lines[1].TrimEnd('\r'), lines[2].TrimEnd('\r'), s_locationDeltaColumnHeaders);
        GetAuditTypes(lines).Should().AllBe("D").And.HaveCount(3);
    }

    [Fact]
    public async Task GivenLocationDeltaGenerationRequest_WithEmptyDeleteKeys_WhenCreateRequested_ShouldFail()
    {
        var request = new CreateGenerationRequest
        {
            Scenario = "ct_location_daily_delta_scenario",
            BatchId = 1,
            DeleteBusinessKeys = []
        };

        var response = await GenerationTestClient.CreateAsync(
            _httpClient,
            request,
            TestContext.Current.CancellationToken);

        response.IsSuccessStatusCode.Should().BeFalse();
    }

    [Fact]
    public async Task GivenLocationDeltaGenerationRequest_WithDuplicateDeleteKeys_WhenCreateRequested_ShouldFail()
    {
        var request = new CreateGenerationRequest
        {
            Scenario = "ct_location_daily_delta_scenario",
            BatchId = 1,
            DeleteBusinessKeys = [21, 21]
        };

        var response = await GenerationTestClient.CreateAsync(
            _httpClient,
            request,
            TestContext.Current.CancellationToken);

        response.IsSuccessStatusCode.Should().BeFalse();
    }

    [Fact]
    public async Task GivenLocationDeltaGenerationRequest_WithUpdateKeysOnly_WhenCreateRequested_ShouldWriteUpdateRows()
    {
        var request = new CreateGenerationRequest
        {
            Scenario = "ct_location_daily_delta_scenario",
            BatchId = 1,
            UpdateBusinessKeys = [11, 12, 13, 14, 15, 16, 17, 18, 19, 20]
        };

        var response = await GenerationTestClient.CreateAsync(
            _httpClient,
            request,
            TestContext.Current.CancellationToken);

        response.IsSuccessStatusCode.Should().BeTrue();

        var dto = await GenerationTestClient.ReadDtoAsync(
            response,
            TestContext.Current.CancellationToken);

        dto.Should().NotBeNull();
        dto.FileName.Should().Contain("CT_LOCATIONS");
        dto.FileName.Should().Contain("ETE");
        dto.GroupKey.Should().Contain("CT_LOCATIONS");
        dto.GroupKey.Should().Contain("ETE");

        dto.BusinessKeys.Should().Equal(11m, 12m, 13m, 14m, 15m, 16m, 17m, 18m, 19m, 20m);
        dto.InsertedBusinessKeys.Should().BeEmpty();

        var lines = dto.Content.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        lines.Should().HaveCount(2 + 10 + 1);  // H, C, 10 data rows, T

        lines[0].Should().StartWith("H|");
        lines[1].Should().StartWith("C|");
        lines[^1].Should().StartWith("T|");

        AssertColumnHeaders(lines[1].TrimEnd('\r'), lines[2].TrimEnd('\r'), s_locationDeltaColumnHeaders);

        GetAuditTypes(lines).Should().AllBe("U").And.HaveCount(10);
    }

    [Fact]
    public async Task GivenLocationIdentifierDeltaGenerationRequest_WithUpdateKeys_WhenCreateRequested_ShouldSucceed()
    {
        var request = new CreateGenerationRequest
        {
            Scenario = "ct_location_identifier_delta_scenario",
            BatchId = 324,
            UpdateBusinessKeys = [31, 32]
        };

        var response = await GenerationTestClient.CreateAsync(
            _httpClient,
            request,
            TestContext.Current.CancellationToken);

        var responseBody = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        response.IsSuccessStatusCode.Should().BeTrue(responseBody);

        var generation = await GenerationTestClient.ReadDtoAsync(
            response,
            TestContext.Current.CancellationToken);

        generation.Should().NotBeNull();
        generation.FileName.Should().Contain("CT_LOCATION_IDENTIFIERS").And.Contain("ETE");
        generation.BusinessKeys.Should().Equal(31m, 32m);
        generation.InsertedBusinessKeys.Should().BeEmpty();

        var lines = generation.Content.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        lines.Count(line => line.StartsWith("D|", StringComparison.Ordinal)).Should().Be(2);
    }

    [Fact]
    public async Task GivenLocationPartyRelDeltaGenerationRequest_WithDeleteKeys_WhenCreateRequested_ShouldSucceed()
    {
        var request = new CreateGenerationRequest
        {
            Scenario = "ct_location_party_rel_delta_scenario",
            BatchId = 325,
            DeleteBusinessKeys = [41, 42]
        };

        var response = await GenerationTestClient.CreateAsync(
            _httpClient,
            request,
            TestContext.Current.CancellationToken);

        var responseBody = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        response.IsSuccessStatusCode.Should().BeTrue(responseBody);

        var generation = await GenerationTestClient.ReadDtoAsync(
            response,
            TestContext.Current.CancellationToken);

        generation.Should().NotBeNull();
        generation.FileName.Should().Contain("CT_LOCATION_PARTY_RELS").And.Contain("ETE");
        generation.BusinessKeys.Should().Equal(41m, 42m);
        generation.InsertedBusinessKeys.Should().BeEmpty();

        var lines = generation.Content.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        lines.Count(line => line.StartsWith("D|", StringComparison.Ordinal)).Should().Be(2);
    }

    // # Private methods

    private static IEnumerable<string> GetAuditTypes(string[] lines)
    {
        var columns = lines[1].TrimEnd('\r').Split('|');

        // The header row has a leading "C" prefix that data rows don't, so data index = header index - 1.
        var audTypeIndex = Array.IndexOf(columns, "LOC_AUD_TYPE") - 1;

        return lines
            .Where(l => l.StartsWith("D|", StringComparison.Ordinal))
            .Select(l => l.TrimEnd('\r').Split('|')[audTypeIndex]);
    }

    private async Task<CreateGenerationResponseDto> GenerateLocationIdentifierBulkAsync(int batchId, int rowCount)
    {
        var request = new CreateGenerationRequest
        {
            Scenario = "ct_location_identifier_bulk_scenario",
            RowCount = rowCount,
            BatchId = batchId
        };

        var response = await GenerationTestClient.CreateAsync(
            _httpClient,
            request,
            TestContext.Current.CancellationToken);

        response.IsSuccessStatusCode.Should().BeTrue();

        return await GenerationTestClient.ReadDtoAsync(
            response,
            TestContext.Current.CancellationToken)
            ?? throw new InvalidOperationException("Generation response did not contain a result.");
    }

    private async Task<CreateGenerationResponseDto> GenerateLocationBulkAsync(int batchId, int rowCount)
    {
        var request = new CreateGenerationRequest
        {
            Scenario = "ct_location_bulk_scenario",
            RowCount = rowCount,
            BatchId = batchId
        };

        var response = await GenerationTestClient.CreateAsync(
            _httpClient,
            request,
            TestContext.Current.CancellationToken);

        response.IsSuccessStatusCode.Should().BeTrue();

        return await GenerationTestClient.ReadDtoAsync(
            response,
            TestContext.Current.CancellationToken)
            ?? throw new InvalidOperationException("Generation response did not contain a result.");
    }

    private static void AssertGeneratedBusinessKeysMatchRows(CreateGenerationResponseDto generation, string businessKeyColumn)
    {
        var lines = generation.Content.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        var headerColumns = lines[1].TrimEnd('\r').Split('|');
        var businessKeyColumnIndex = Array.IndexOf(headerColumns, businessKeyColumn);
        businessKeyColumnIndex.Should().BeGreaterThan(0);

        var generatedBusinessKeys = lines
            .Where(line => line.StartsWith("D|", StringComparison.Ordinal))
            .Select(line => decimal.Parse(
                line.TrimEnd('\r').Split('|')[businessKeyColumnIndex - 1],
                CultureInfo.InvariantCulture));

        generatedBusinessKeys.Should().Equal(generation.BusinessKeys);
    }

    private static void AssertColumnHeaders(string columnHeader, string dataRow, string[] expectedColumns)
    {
        var headerColumns = columnHeader.TrimEnd('\r').Split('|').Skip(1);
        headerColumns.Should().Equal(expectedColumns);

        var dataColumns = dataRow.Split('|');
        dataColumns.Should().HaveCount(expectedColumns.Length);
    }
}