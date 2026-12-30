namespace AutoDealership.Application.Common;

public interface IBlobStorageService
{
    Task<string> UploadAsync(
        Stream content,
        string blobName,
        string contentType,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(string blobName, CancellationToken cancellationToken = default);

    string GetPublicUrl(string blobName);

    Task EnsureContainerExistsAsync(CancellationToken cancellationToken = default);
}
