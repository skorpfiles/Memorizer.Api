namespace SkorpFiles.Memorizer.Api.Models
{
    /// <summary>
    /// Counts of the questions of the requested questionnaires and their total estimated training time,
    /// summed over all the questionnaires.
    /// </summary>
    public class GetQuestionsCountsResult
    {
        public QuestionsCounts CountsOfQuestions { get; set; } = new();
        public long TotalTrainingTimeSeconds { get; set; }
    }
}
