namespace AutoDealership.Application.Common;

public interface IDateTimeProvider
{
    DateTime UtcNow { get; }
}
