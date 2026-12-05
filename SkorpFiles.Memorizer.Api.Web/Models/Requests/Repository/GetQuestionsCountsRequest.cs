namespace SkorpFiles.Memorizer.Api.Web.Models.Requests.Repository
{
    public class GetQuestionsCountsRequest
    {
        public List<string>? Labels { get; set; }
        public bool ShouldBeAllLabelsInQuestion { get; set; }
    }
}
