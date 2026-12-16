using Cads.Cds.SystemAdmin.Endpoints.Generation.Requests;
using Cads.Cds.SystemAdmin.Endpoints.Generation.Validators;
using FluentAssertions;

namespace Cads.Cds.SystemAdmin.Tests.Component.Generation.Validators;

public class CreateDependencyGenerationRequestValidatorTests
{
    private readonly CreateDependencyGenerationRequestValidator _sut = new();

    private static CreateDependencyGenerationRequest ValidRequest() => new()
    {
        Scenario = "ct_location_bulk_scenario",
        BatchId = 1,
        RowCount = 2
    };

    [Fact]
    public void GivenRowCountOnly_WhenValidated_ShouldBeValid()
    {
        var result = _sut.Validate(ValidRequest());

        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void GivenRowCountWithChildOverride_WhenValidated_ShouldBeValid()
    {
        var request = ValidRequest();
        request.DependencyOverrides = new Dictionary<string, CreateGenerationRequest>
        {
            ["ct_location_identifier_bulk_scenario"] = new()
            {
                Scenario = "ct_location_identifier_bulk_scenario",
                RowCount = 3,
                BatchId = 2
            }
        };

        var result = _sut.Validate(request);

        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void GivenMissingScenario_WhenValidated_ShouldBeInvalid()
    {
        var request = ValidRequest();
        request.Scenario = string.Empty;

        var result = _sut.Validate(request);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(error => error.PropertyName == "Scenario");
    }

    [Fact]
    public void GivenNoRowCount_WhenValidated_ShouldBeInvalid()
    {
        var request = ValidRequest();
        request.RowCount = null;

        var result = _sut.Validate(request);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(error => error.PropertyName == "RowCount");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void GivenNonPositiveRowCount_WhenValidated_ShouldBeInvalid(int rowCount)
    {
        var request = ValidRequest();
        request.RowCount = rowCount;

        var result = _sut.Validate(request);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(error => error.PropertyName == "RowCount");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(100000)]
    public void GivenBatchIdOutsideSupportedRange_WhenValidated_ShouldBeInvalid(int batchId)
    {
        var request = ValidRequest();
        request.BatchId = batchId;

        var result = _sut.Validate(request);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(error => error.PropertyName == "BatchId");
    }

    [Fact]
    public void GivenUpdateBusinessKeys_WhenValidated_ShouldBeInvalid()
    {
        var request = ValidRequest();
        request.UpdateBusinessKeys = [1m];

        var result = _sut.Validate(request);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(error => error.PropertyName == "UpdateBusinessKeys");
    }

    [Fact]
    public void GivenDeleteBusinessKeys_WhenValidated_ShouldBeInvalid()
    {
        var request = ValidRequest();
        request.DeleteBusinessKeys = [1m];

        var result = _sut.Validate(request);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(error => error.PropertyName == "DeleteBusinessKeys");
    }

    [Fact]
    public void GivenEmptyUpdateBusinessKeys_WhenValidated_ShouldBeInvalid()
    {
        var request = ValidRequest();
        request.UpdateBusinessKeys = [];

        var result = _sut.Validate(request);

        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public void GivenUpdateBusinessKeysInChildOverride_WhenValidated_ShouldBeInvalid()
    {
        var request = ValidRequest();
        request.DependencyOverrides = new Dictionary<string, CreateGenerationRequest>
        {
            ["ct_location_identifier_bulk_scenario"] = new()
            {
                Scenario = "ct_location_identifier_bulk_scenario",
                RowCount = 1,
                BatchId = 2,
                UpdateBusinessKeys = [1m]
            }
        };

        var result = _sut.Validate(request);

        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public void GivenDeleteBusinessKeysInChildOverride_WhenValidated_ShouldBeInvalid()
    {
        var request = ValidRequest();
        request.DependencyOverrides = new Dictionary<string, CreateGenerationRequest>
        {
            ["ct_location_identifier_bulk_scenario"] = new()
            {
                Scenario = "ct_location_identifier_bulk_scenario",
                RowCount = 1,
                BatchId = 2,
                DeleteBusinessKeys = [1m]
            }
        };

        var result = _sut.Validate(request);

        result.IsValid.Should().BeFalse();
    }
}