using Microsoft.EntityFrameworkCore;
using SkorpFiles.Memorizer.Api.DataAccess.Models.Abstract;
using SkorpFiles.Memorizer.Api.Models.Utils;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SkorpFiles.Memorizer.Api.DataAccess.Models
{
    /// <summary>
    /// An image uploaded by a user. The file itself lives in the blob storage under <see cref="ImageBlobName"/>;
    /// links to it are signed on every request, so no link is stored here.
    /// </summary>
    [Table("rImage", Schema = Constants.MemorizerSchemaName)]
    [Index(nameof(QuestionId))]
    [Index(nameof(OwnerId))]
    [Index(nameof(ImageBlobName), IsUnique = true)]
    public class Image : ObjectWithLifetime
    {
        [Key]
        public Guid ImageId { get; set; }
        public string OwnerId { get; set; } = null!;
        /// <summary>
        /// The question the image belongs to. It is null while the image is uploaded but the question isn't saved yet.
        /// </summary>
        public Guid? QuestionId { get; set; }
        [MaxLength(Restrictions.ImageBlobNameMaxLength)]
        public string ImageBlobName { get; set; } = null!;
        [MaxLength(Restrictions.ImageContentTypeMaxLength)]
        public string ImageContentType { get; set; } = null!;
        /// <summary>
        /// The size of the stored file in bytes.
        /// </summary>
        public long ImageSizeBytes { get; set; }
        public int ImageWidth { get; set; }
        public int ImageHeight { get; set; }

        [ForeignKey(nameof(OwnerId))]
        public ApplicationUser? Owner { get; set; }

        [ForeignKey(nameof(QuestionId))]
        public Question? Question { get; set; }
    }
}
