using SkorpFiles.Memorizer.Api.Web.Models.ApiEntities;

namespace SkorpFiles.Memorizer.Api.Web.Models.Responses.Images
{
    public class GetImageLinksResponse
    {
        /// <summary>
        /// Links to the requested images the user may see; unknown and inaccessible IDs are left out.
        /// </summary>
        public List<ImageLink>? Images { get; set; }
    }
}
