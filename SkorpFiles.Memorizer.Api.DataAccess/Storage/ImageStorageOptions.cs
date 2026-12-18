namespace SkorpFiles.Memorizer.Api.DataAccess.Storage
{
    /// <summary>
    /// Where the image files are kept. In Azure, set <see cref="BlobServiceUri"/>: the app signs in with its managed identity.
    /// For a local emulator (Azurite), set <see cref="ConnectionString"/> instead, e.g. <c>UseDevelopmentStorage=true</c>.
    /// </summary>
    public class ImageStorageOptions
    {
        public string? ConnectionString { get; set; }
        public Uri? BlobServiceUri { get; set; }
        public string ContainerName { get; set; } = DefaultContainerName;

        public const string DefaultContainerName = "images";
    }
}
