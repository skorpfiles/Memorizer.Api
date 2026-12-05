using SkorpFiles.Memorizer.Api.Web.Models.ApiEntities;

namespace SkorpFiles.Memorizer.Api.Web.Models.Responses.Repository
{
    public class GetQuestionsCountsResponse
    {
        public QuestionsCounts? CountsOfQuestions { get; set; }
        public long TotalTrainingTimeSeconds { get; set; }
    }
}
