using AutoDealership.Application.Common;
using AutoDealership.Domain.Common;

namespace AutoDealership.UnitTests.Common;

public sealed class FoundationCommonTests
{
    [Fact]
    public void PagedResult_ComputesTotalPagesAndNavigationFlags()
    {
        var result = new PagedResult<string>(["A", "B"], Page: 2, PageSize: 2, TotalCount: 5);

        Assert.Equal(3, result.TotalPages);
        Assert.True(result.HasPreviousPage);
        Assert.True(result.HasNextPage);
    }

    [Fact]
    public void DomainException_StoresCodeAndMessage()
    {
        var exception = new DomainException("VEHICLE.NOT_AVAILABLE", "Vehicle is not available.");

        Assert.Equal("VEHICLE.NOT_AVAILABLE", exception.Code);
        Assert.Equal("Vehicle is not available.", exception.Message);
    }
}
