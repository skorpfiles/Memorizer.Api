namespace SkorpFiles.Memorizer.Api.Models
{
    /// <summary>
    /// Counts of the questions of one questionnaire and their total estimated training time.
    /// </summary>
    public class QuestionnaireQuestionsCounts
    {
        public Guid QuestionnaireId { get; set; }
        public QuestionsCounts CountsOfQuestions { get; set; } = new();
        public long TotalTrainingTimeSeconds { get; set; }
    }
}
