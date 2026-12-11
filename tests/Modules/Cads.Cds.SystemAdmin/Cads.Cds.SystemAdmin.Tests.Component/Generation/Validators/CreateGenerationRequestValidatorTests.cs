using Cads.Cds.SystemAdmin.Endpoints.Generation.Requests;
using Cads.Cds.SystemAdmin.Endpoints.Generation.Validators;
using FluentAssertions;

namespace Cads.Cds.SystemAdmin.Tests.Component.Generation.Validators;

public class CreateGenerationRequestValidatorTests
{
    private readonly CreateGenerationRequestValidator _sut = new();

    [Fact]
    public void GivenRowCountOnly_WhenValidated_ShouldBeValid()
    {
        var request = new CreateGenerationRequest
        {
            Scenario = "test-scenario",
            BatchId = 1,
            RowCount = 1
        };

        var result = _sut.Validate(request);

        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void GivenUpdateBusinessKeysOnly_WhenValidated_ShouldBeValid()
    {
        var request = new CreateGenerationRequest
        {
            Scenario = "test-scenario",
            BatchId = 1,
            UpdateBusinessKeys = [1m]
        };

        var result = _sut.Validate(request);

        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void GivenDeleteBusinessKeysOnly_WhenValidated_ShouldBeValid()
    {
        var request = new CreateGenerationRequest
        {
            Scenario = "test-scenario",
            BatchId = 1,
            DeleteBusinessKeys = [1m]
        };

        var result = _sut.Validate(request);

        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void GivenRowCountWithUpdateAndDeleteBusinessKeys_WhenValidated_ShouldBeValid()
    {
        var request = new CreateGenerationRequest
        {
            Scenario = "test-scenario",
            BatchId = 1,
            RowCount = 3,
            UpdateBusinessKeys = [1m, 2m],
            DeleteBusinessKeys = [3m]
        };

        var result = _sut.Validate(request);

        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void GivenNoRowCountAndNoBusinessKeys_WhenValidated_ShouldBeInvalid()
    {
        var request = new CreateGenerationRequest
        {
            Scenario = "test-scenario",
            BatchId = 1
        };

        var result = _sut.Validate(request);

        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public void GivenMissingScenario_WhenValidated_ShouldBeInvalid()
    {
        var request = new CreateGenerationRequest
        {
            Scenario = string.Empty,
            BatchId = 1,
            RowCount = 1
        };

        var result = _sut.Validate(request);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(error => error.PropertyName == "Scenario");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void GivenNonPositiveRowCount_WhenValidated_ShouldBeInvalid(int rowCount)
    {
        var request = new CreateGenerationRequest
        {
            Scenario = "test-scenario",
            BatchId = 1,
            RowCount = rowCount
        };

        var result = _sut.Validate(request);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(error => error.PropertyName == "RowCount");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(100000)]
    public void GivenBatchIdOutsideSupportedRange_WhenValidated_ShouldBeInvalid(int batchId)
    {
        var request = new CreateGenerationRequest
        {
            Scenario = "test-scenario",
            RowCount = 1,
            BatchId = batchId
        };

        var result = _sut.Validate(request);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(error => error.PropertyName == "BatchId");
    }

    [Fact]
    public void GivenEmptyUpdateBusinessKeys_WhenValidated_ShouldBeInvalid()
    {
        var request = new CreateGenerationRequest
        {
            Scenario = "test-scenario",
            BatchId = 1,
            RowCount = 1,
            UpdateBusinessKeys = []
        };

        var result = _sut.Validate(request);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(error => error.PropertyName == "UpdateBusinessKeys");
    }

    [Fact]
    public void GivenEmptyDeleteBusinessKeys_WhenValidated_ShouldBeInvalid()
    {
        var request = new CreateGenerationRequest
        {
            Scenario = "test-scenario",
            BatchId = 1,
            RowCount = 1,
            DeleteBusinessKeys = []
        };

        var result = _sut.Validate(request);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(error => error.PropertyName == "DeleteBusinessKeys");
    }

    [Fact]
    public void GivenDuplicateUpdateBusinessKeys_WhenValidated_ShouldBeInvalid()
    {
        var request = new CreateGenerationRequest
        {
            Scenario = "test-scenario",
            BatchId = 1,
            UpdateBusinessKeys = [1m, 1m]
        };

        var result = _sut.Validate(request);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(error => error.PropertyName == "UpdateBusinessKeys");
    }

    [Fact]
    public void GivenDuplicateDeleteBusinessKeys_WhenValidated_ShouldBeInvalid()
    {
        var request = new CreateGenerationRequest
        {
            Scenario = "test-scenario",
            BatchId = 1,
            DeleteBusinessKeys = [2m, 2m]
        };

        var result = _sut.Validate(request);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(error => error.PropertyName == "DeleteBusinessKeys");
    }

    [Fact]
    public void GivenSameKeyInUpdateAndDelete_WhenValidated_ShouldBeInvalid()
    {
        var request = new CreateGenerationRequest
        {
            Scenario = "test-scenario",
            BatchId = 1,
            UpdateBusinessKeys = [1m, 2m],
            DeleteBusinessKeys = [2m, 3m]
        };

        var result = _sut.Validate(request);

        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public void GivenDistinctUpdateAndDeleteKeys_WhenValidated_ShouldBeValid()
    {
        var request = new CreateGenerationRequest
        {
            Scenario = "test-scenario",
            BatchId = 1,
            UpdateBusinessKeys = [1m, 2m],
            DeleteBusinessKeys = [3m, 4m]
        };

        var result = _sut.Validate(request);

        result.IsValid.Should().BeTrue();
    }
}