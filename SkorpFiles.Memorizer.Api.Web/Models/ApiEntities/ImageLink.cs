namespace SkorpFiles.Memorizer.Api.Web.Models.ApiEntities
{
    /// <summary>
    /// A temporary signed link to read an image straight from the storage. In Markdown, the client replaces
    /// <c>img:{Id}</c> with <see cref="Url"/> when rendering; the link itself is never saved into question texts.
    /// </summary>
    public class ImageLink
    {
        public Guid Id { get; set; }
        public string? Url { get; set; }
        /// <summary>
        /// UTC time after which the link stops working; ask for a new one with POST Images/Links then.
        /// </summary>
        public DateTime ExpirationTime { get; set; }
        public string? ContentType { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
    }
}
