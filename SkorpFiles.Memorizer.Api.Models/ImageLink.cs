namespace SkorpFiles.Memorizer.Api.Models
{
    /// <summary>
    /// A temporary signed link to read an image straight from the image file storage.
    /// </summary>
    public class ImageLink
    {
        public Guid ImageId { get; set; }
        public Uri Url { get; set; } = null!;
        /// <summary>
        /// The link stops working after this time; the client asks for a new one then.
        /// </summary>
        public DateTime ExpirationTimeUtc { get; set; }
        public string ContentType { get; set; } = null!;
        public int Width { get; set; }
        public int Height { get; set; }
    }
}
