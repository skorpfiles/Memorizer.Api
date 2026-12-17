using Microsoft.EntityFrameworkCore;
using SkorpFiles.Memorizer.Api.DataAccess.Extensions;
using SkorpFiles.Memorizer.Api.Models.Enums;
using SkorpFiles.Memorizer.Api.Models.Interfaces.DataAccess;

namespace SkorpFiles.Memorizer.Api.DataAccess.Repositories
{
    public class ImagesRepository(ApplicationDbContext dbContext) : RepositoryBase(dbContext), IImagesRepository
    {
        public async Task AddImageAsync(Api.Models.Image image)
        {
            ArgumentNullException.ThrowIfNull(image);

            if (image.Id == null || image.Id == Guid.Empty)
                throw new ArgumentException("The image must have an ID.");

            if (image.OwnerId == Guid.Empty)
                throw new ArgumentException("The image must have an owner.");

            DbContext.Images.Add(new Models.Image
            {
                ImageId = image.Id.Value,
                OwnerId = image.OwnerId.ToAspNetUserIdString()!,
                QuestionId = image.QuestionId,
                ImageBlobName = image.BlobName,
                ImageContentType = image.ContentType,
                ImageSizeBytes = image.SizeBytes,
                ImageWidth = image.Width,
                ImageHeight = image.Height,
                ObjectCreationTimeUtc = image.CreationTimeUtc ?? DateTime.UtcNow,
                ObjectIsRemoved = false
            });

            await DbContext.SaveChangesAsync();
        }

        public async Task<IEnumerable<Api.Models.Image>> GetAccessibleImagesAsync(Guid userId, IEnumerable<Guid> imageIds)
        {
            ArgumentNullException.ThrowIfNull(imageIds);

            var ids = imageIds.Distinct().ToList();
            if (ids.Count == 0)
                return [];

            var userIdString = userId.ToAspNetUserIdString();

            // An image is visible to its uploader (also before it's attached to a question), and to everyone
            // who may read the question it belongs to: the questionnaire is public or belongs to the user.
            var images = await (
                from image in DbContext.Images
                where ids.Contains(image.ImageId) &&
                    !image.ObjectIsRemoved &&
                    (image.OwnerId == userIdString ||
                        (image.Question != null &&
                            !image.Question.ObjectIsRemoved &&
                            !image.Question.Questionnaire!.ObjectIsRemoved &&
                            (image.Question.Questionnaire.QuestionnaireAvailability == Availability.Public ||
                                image.Question.Questionnaire.OwnerId == userIdString)))
                select image).AsNoTracking().ToListAsync();

            return images.Select(image => new Api.Models.Image
            {
                Id = image.ImageId,
                OwnerId = Guid.Parse(image.OwnerId),
                QuestionId = image.QuestionId,
                BlobName = image.ImageBlobName,
                ContentType = image.ImageContentType,
                SizeBytes = image.ImageSizeBytes,
                Width = image.ImageWidth,
                Height = image.ImageHeight,
                CreationTimeUtc = image.ObjectCreationTimeUtc,
                IsRemoved = image.ObjectIsRemoved,
                RemovalTimeUtc = image.ObjectRemovalTimeUtc
            }).ToList();
        }
    }
}
