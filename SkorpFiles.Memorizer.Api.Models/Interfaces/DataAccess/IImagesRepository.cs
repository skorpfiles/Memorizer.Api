namespace SkorpFiles.Memorizer.Api.Models.Interfaces.DataAccess
{
    public interface IImagesRepository
    {
        /// <summary>
        /// Saves the record about an uploaded image.
        /// </summary>
        Task AddImageAsync(Image image);

        /// <summary>
        /// Returns those of the images the user may see: not removed, and either uploaded by the user
        /// or belonging to a question of a public questionnaire or of a questionnaire the user owns.
        /// Unknown and inaccessible IDs are left out.
        /// </summary>
        Task<IEnumerable<Image>> GetAccessibleImagesAsync(Guid userId, IEnumerable<Guid> imageIds);
    }
}
