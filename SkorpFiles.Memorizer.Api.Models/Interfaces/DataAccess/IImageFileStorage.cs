namespace SkorpFiles.Memorizer.Api.Models.Interfaces.DataAccess
{
    /// <summary>
    /// Keeps the image files themselves (Azure Blob Storage).
    /// </summary>
    public interface IImageFileStorage
    {
        Task UploadAsync(string blobName, Stream content, string contentType, CancellationToken cancellationToken = default);

        /// <summary>
        /// Signs read-only links to the files, valid until <paramref name="expirationTimeUtc"/>.
        /// The same file and expiration time give the same link, so browsers can cache the file.
        /// </summary>
        Task<IReadOnlyDictionary<string, Uri>> GetReadLinksAsync(IEnumerable<string> blobNames, DateTime expirationTimeUtc, CancellationToken cancellationToken = default);
    }
}
