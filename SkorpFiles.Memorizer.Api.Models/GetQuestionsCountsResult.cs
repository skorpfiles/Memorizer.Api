namespace SkorpFiles.Memorizer.Api.Models
{
    /// <summary>
    /// Counts of the questions of a questionnaire and their total estimated training time.
    /// </summary>
    public class GetQuestionsCountsResult
    {
        public QuestionsCounts CountsOfQuestions { get; set; } = new();
        public long TotalTrainingTimeSeconds { get; set; }
    }
}
