namespace SkorpFiles.Memorizer.Api.Web.Models.ApiEntities
{
    public class QuestionnaireQuestionsCounts
    {
        public Guid QuestionnaireId { get; set; }
        public QuestionsCounts? CountsOfQuestions { get; set; }
        public long TotalTrainingTimeSeconds { get; set; }
    }
}
