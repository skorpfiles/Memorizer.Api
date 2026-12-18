using Azure;
using Azure.Identity;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Azure.Storage.Sas;
using SkorpFiles.Memorizer.Api.Models.Interfaces.DataAccess;

namespace SkorpFiles.Memorizer.Api.DataAccess.Storage
{
    /// <summary>
    /// Keeps image files in a private Azure Blob Storage container and signs read-only links (SAS) to them.
    /// With a connection string (local emulator) links are signed with the account key; otherwise the app signs in
    /// with its managed identity and signs links with a user delegation key, which is cached and reused.
    /// </summary>
    public sealed class AzureBlobImageFileStorage : IImageFileStorage
    {
        // Files never change once uploaded (a new upload gets a new name), so browsers may cache them for good.
        private const string FilesCacheControl = "private, max-age=31536000, immutable";

        private static readonly TimeSpan UserDelegationKeyExtraLifetime = TimeSpan.FromDays(1);
        // Azure issues a key for at most seven days from the current time; the margin covers clock differences.
        private static readonly TimeSpan UserDelegationKeyMaxLifetime = TimeSpan.FromDays(7) - TimeSpan.FromMinutes(10);
        private static readonly TimeSpan ClockSkewAllowance = TimeSpan.FromMinutes(5);

        private readonly ImageStorageOptions _options;
        private readonly Lazy<BlobServiceClient> _serviceClient;
        private readonly SemaphoreSlim _userDelegationKeyLock = new(1, 1);
        private UserDelegationKey? _userDelegationKey;
        private bool _containerChecked;

        public AzureBlobImageFileStorage(ImageStorageOptions options)
        {
            ArgumentNullException.ThrowIfNull(options);
            _options = options;
            _serviceClient = new Lazy<BlobServiceClient>(CreateServiceClient);
        }

        public async Task UploadAsync(string blobName, Stream content, string contentType, CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrEmpty(blobName);
            ArgumentNullException.ThrowIfNull(content);

            var container = await GetContainerAsync(cancellationToken);

            await container.GetBlobClient(blobName).UploadAsync(content, new BlobUploadOptions
            {
                HttpHeaders = new BlobHttpHeaders
                {
                    ContentType = contentType,
                    CacheControl = FilesCacheControl
                },
                // A blob name is never reused, so an existing blob is never overwritten.
                Conditions = new BlobRequestConditions { IfNoneMatch = ETag.All }
            }, cancellationToken);
        }

        public async Task<IReadOnlyDictionary<string, Uri>> GetReadLinksAsync(IEnumerable<string> blobNames, DateTime expirationTimeUtc, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(blobNames);

            var names = blobNames.Where(n => !string.IsNullOrEmpty(n)).Distinct().ToList();
            var links = new Dictionary<string, Uri>();
            if (names.Count == 0)
                return links;

            var container = await GetContainerAsync(cancellationToken);
            var expiresOn = new DateTimeOffset(DateTime.SpecifyKind(expirationTimeUtc, DateTimeKind.Utc));
            var userDelegationKey = container.CanGenerateSasUri ? null : await GetUserDelegationKeyAsync(expiresOn, cancellationToken);

            foreach (var name in names)
            {
                var blob = container.GetBlobClient(name);

                // No start time: the link works at once, whatever the clock skew, and stays the same for the same expiration time.
                var sasBuilder = new BlobSasBuilder(BlobSasPermissions.Read, expiresOn)
                {
                    BlobContainerName = container.Name,
                    BlobName = name,
                    Resource = "b",
                    Protocol = blob.Uri.Scheme == Uri.UriSchemeHttps ? SasProtocol.Https : SasProtocol.HttpsAndHttp
                };

                links[name] = userDelegationKey == null
                    ? blob.GenerateSasUri(sasBuilder)
                    : new BlobUriBuilder(blob.Uri) { Sas = sasBuilder.ToSasQueryParameters(userDelegationKey, container.AccountName) }.ToUri();
            }

            return links;
        }

        private BlobServiceClient CreateServiceClient()
        {
            if (!string.IsNullOrWhiteSpace(_options.ConnectionString))
                return new BlobServiceClient(_options.ConnectionString);

            if (_options.BlobServiceUri != null)
                return new BlobServiceClient(_options.BlobServiceUri, new DefaultAzureCredential());

            throw new InvalidOperationException(
                "The image storage is not configured: set ImageStorageBlobServiceUri, or ImageStorageConnectionString for a local emulator.");
        }

        private async Task<BlobContainerClient> GetContainerAsync(CancellationToken cancellationToken)
        {
            var container = _serviceClient.Value.GetBlobContainerClient(_options.ContainerName);

            // In Azure the container is created with the storage account; the local emulator starts empty.
            if (!_containerChecked && !string.IsNullOrWhiteSpace(_options.ConnectionString))
            {
                await container.CreateIfNotExistsAsync(PublicAccessType.None, cancellationToken: cancellationToken);
                _containerChecked = true;
            }

            return container;
        }

        private async Task<UserDelegationKey> GetUserDelegationKeyAsync(DateTimeOffset linksExpiresOn, CancellationToken cancellationToken)
        {
            var key = _userDelegationKey;
            if (key != null && key.SignedExpiresOn >= linksExpiresOn)
                return key;

            await _userDelegationKeyLock.WaitAsync(cancellationToken);
            try
            {
                key = _userDelegationKey;
                if (key != null && key.SignedExpiresOn >= linksExpiresOn)
                    return key;

                // The key lives a day longer than the links that need it, so links signed in the next hours reuse it
                // and keep the same signature.
                var now = DateTimeOffset.UtcNow;
                var keyExpiresOn = linksExpiresOn + UserDelegationKeyExtraLifetime;
                if (keyExpiresOn > now + UserDelegationKeyMaxLifetime)
                    keyExpiresOn = now + UserDelegationKeyMaxLifetime;
                if (keyExpiresOn < linksExpiresOn)
                    throw new InvalidOperationException("Image links cannot outlive a user delegation key, which Azure issues for at most seven days.");

                var response = await _serviceClient.Value.GetUserDelegationKeyAsync(now - ClockSkewAllowance, keyExpiresOn, cancellationToken);
                _userDelegationKey = response.Value;
                return response.Value;
            }
            finally
            {
                _userDelegationKeyLock.Release();
            }
        }
    }
}
