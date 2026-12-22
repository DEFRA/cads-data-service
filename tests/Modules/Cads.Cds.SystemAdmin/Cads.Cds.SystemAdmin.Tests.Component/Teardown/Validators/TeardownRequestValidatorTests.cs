using Cads.Cds.SystemAdmin.Endpoints.Teardown.Requests;
using Cads.Cds.SystemAdmin.Endpoints.Teardown.Validators;
using FluentAssertions;

namespace Cads.Cds.SystemAdmin.Tests.Component.Teardown.Validators;

public class TeardownRequestValidatorTests
{
    private readonly TeardownRequestValidator _sut = new();

    [Fact]
    public void GivenGroupKey_WhenValidated_ShouldBeValid()
    {
        var result = _sut.Validate(new TeardownRequest("CTSM_CADS_ETE_BULK_10002_CT_LOCATIONS"));

        result.IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void GivenNoGroupKey_WhenValidated_ShouldBeInvalid(string? groupKey)
    {
        var result = _sut.Validate(new TeardownRequest(groupKey!));

        result.IsValid.Should().BeFalse();
        result.Errors.Should().ContainSingle(e => e.ErrorMessage == "Group key is required.");
    }
}