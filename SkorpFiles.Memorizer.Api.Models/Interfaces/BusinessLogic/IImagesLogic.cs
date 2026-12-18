namespace SkorpFiles.Memorizer.Api.Models.Interfaces.BusinessLogic
{
    public interface IImagesLogic
    {
        /// <summary>
        /// Checks and stores an uploaded image, and returns a link to it.
        /// </summary>
        /// <exception cref="Exceptions.IncorrectImageException">The file is empty, too large or not a supported image.</exception>
        Task<ImageLink> UploadImageAsync(Guid userId, Stream content, CancellationToken cancellationToken = default);

        /// <summary>
        /// Returns links to those of the images the user may see; unknown and inaccessible IDs are left out.
        /// </summary>
        /// <exception cref="Exceptions.IncorrectImageException">Too many IDs are requested.</exception>
        Task<IEnumerable<ImageLink>> GetImageLinksAsync(Guid userId, IEnumerable<Guid> imageIds, CancellationToken cancellationToken = default);
    }
}
