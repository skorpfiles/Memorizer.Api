namespace SkorpFiles.Memorizer.Api.Web.Models.Requests.Repository
{
    public class GetQuestionsCountsRequest
    {
        public List<Guid>? QuestionnairesIds { get; set; }
        public List<string>? Labels { get; set; }
        public bool ShouldBeAllLabelsInQuestion { get; set; }
        public bool LabelsShouldBeAbsent { get; set; }
    }
}
