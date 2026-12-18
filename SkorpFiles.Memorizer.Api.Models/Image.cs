using SkorpFiles.Memorizer.Api.Models.Abstract;

namespace SkorpFiles.Memorizer.Api.Models
{
    /// <summary>
    /// An image uploaded by a user and stored in the image file storage under <see cref="BlobName"/>.
    /// </summary>
    public class Image : Entity
    {
        public Guid OwnerId { get; set; }
        public Guid? QuestionId { get; set; }
        public string BlobName { get; set; } = null!;
        public string ContentType { get; set; } = null!;
        public long SizeBytes { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
    }
}
