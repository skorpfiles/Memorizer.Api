using SkorpFiles.Memorizer.Api.BusinessLogic.Images;
using SkorpFiles.Memorizer.Api.Models;
using SkorpFiles.Memorizer.Api.Models.Exceptions;
using SkorpFiles.Memorizer.Api.Models.Interfaces.BusinessLogic;
using SkorpFiles.Memorizer.Api.Models.Interfaces.DataAccess;
using SkorpFiles.Memorizer.Api.Models.Utils;

namespace SkorpFiles.Memorizer.Api.BusinessLogic
{
    public class ImagesLogic(IImagesRepository imagesRepository, IImageFileStorage imageFileStorage, TimeProvider timeProvider,
        ImageLinksSettings linksSettings) : IImagesLogic
    {
        public async Task<ImageLink> UploadImageAsync(Guid userId, Stream content, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(content);

            var file = await ReadLimitedAsync(content, Restrictions.ImageMaxSizeBytes, cancellationToken);

            if (file.Length == 0)
                throw new IncorrectImageException("The image file is empty.");

            if (!ImageFileInfo.TryRead(file, out var info))
                throw new IncorrectImageException("The file is not a supported image: only JPEG, PNG, GIF and WebP are accepted.");

            if (info!.Width > Restrictions.ImageMaxWidthOrHeight || info.Height > Restrictions.ImageMaxWidthOrHeight)
                throw new IncorrectImageException($"The width and height of an image cannot exceed {Restrictions.ImageMaxWidthOrHeight} pixels.");

            var image = new Image
            {
                Id = Guid.NewGuid(),
                OwnerId = userId,
                ContentType = info.ContentType,
                SizeBytes = file.Length,
                Width = info.Width,
                Height = info.Height,
                CreationTimeUtc = timeProvider.GetUtcNow().UtcDateTime
            };
            image.BlobName = $"{image.Id.Value:N}.{info.FileExtension}";

            // The file goes first: if saving the record fails, an unreferenced file is left, which is harmless,
            // while a record without a file would give a broken link.
            using (var fileStream = new MemoryStream(file, writable: false))
                await imageFileStorage.UploadAsync(image.BlobName, fileStream, image.ContentType, cancellationToken);

            await imagesRepository.AddImageAsync(image);

            return (await CreateLinksAsync([image], cancellationToken)).Single();
        }

        public async Task<IEnumerable<ImageLink>> GetImageLinksAsync(Guid userId, IEnumerable<Guid> imageIds, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(imageIds);

            var distinctIds = imageIds.Where(id => id != Guid.Empty).Distinct().ToList();

            if (distinctIds.Count > Restrictions.MaxCountOfImagesForLinks)
                throw new IncorrectImageException($"Links can be requested for at most {Restrictions.MaxCountOfImagesForLinks} images at once.");

            if (distinctIds.Count == 0)
                return [];

            var images = (await imagesRepository.GetAccessibleImagesAsync(userId, distinctIds)).ToList();

            return await CreateLinksAsync(images, cancellationToken);
        }

        /// <summary>
        /// The expiration time of links signed now: the end of the current hour plus <paramref name="lifetimeHours"/>.
        /// Every link signed within the same hour expires at the same time, so a file keeps the same link
        /// (and stays in the browser cache) during that hour; a link works between <paramref name="lifetimeHours"/>
        /// and one hour more.
        /// </summary>
        public static DateTime GetLinksExpirationTimeUtc(DateTime nowUtc, int lifetimeHours)
        {
            var hourStart = new DateTime(nowUtc.Year, nowUtc.Month, nowUtc.Day, nowUtc.Hour, 0, 0, DateTimeKind.Utc);
            return hourStart.AddHours(1 + lifetimeHours);
        }

        private async Task<List<ImageLink>> CreateLinksAsync(List<Image> images, CancellationToken cancellationToken)
        {
            if (images.Count == 0)
                return [];

            var expirationTimeUtc = GetLinksExpirationTimeUtc(timeProvider.GetUtcNow().UtcDateTime, linksSettings.LifetimeHours);
            var links = await imageFileStorage.GetReadLinksAsync(images.Select(i => i.BlobName), expirationTimeUtc, cancellationToken);

            return images
                .Where(i => links.ContainsKey(i.BlobName))
                .Select(i => new ImageLink
                {
                    ImageId = i.Id!.Value,
                    Url = links[i.BlobName],
                    ExpirationTimeUtc = expirationTimeUtc,
                    ContentType = i.ContentType,
                    Width = i.Width,
                    Height = i.Height
                })
                .ToList();
        }

        /// <summary>
        /// Reads the whole stream, failing as soon as it turns out longer than <paramref name="maxLength"/>
        /// (the declared length of an upload isn't trusted).
        /// </summary>
        private static async Task<byte[]> ReadLimitedAsync(Stream content, int maxLength, CancellationToken cancellationToken)
        {
            using var buffer = new MemoryStream();
            var chunk = new byte[81920];
            int read;
            while ((read = await content.ReadAsync(chunk, cancellationToken)) > 0)
            {
                if (buffer.Length + read > maxLength)
                    throw new IncorrectImageException($"The image file cannot be larger than {maxLength / (1024 * 1024)} MB.");

                buffer.Write(chunk, 0, read);
            }

            return buffer.ToArray();
        }
    }
}
