namespace SkorpFiles.Memorizer.Api.Web.Models.Requests.Images
{
    public class GetImageLinksRequest
    {
        public IEnumerable<Guid>? ImageIds { get; set; }
    }
}
