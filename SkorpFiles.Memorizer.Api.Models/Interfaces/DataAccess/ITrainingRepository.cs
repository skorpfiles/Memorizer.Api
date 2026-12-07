namespace SkorpFiles.Memorizer.Api.Models.Interfaces.DataAccess
{
    public interface ITrainingRepository
    {
        /// <summary>
        /// Gets the non-removed questions of the questionnaires, filtered by labels.
        /// </summary>
        /// <param name="labels">Labels to filter the questions by; null or empty means no filtering by labels.</param>
        /// <param name="shouldBeAllLabelsInQuestion">
        /// If true, only questions carrying ALL the labels are returned;
        /// if false, questions carrying ANY of the labels are returned.
        /// </param>
        /// <param name="labelsShouldBeAbsent">
        /// If true, the labels exclude questions instead: the questions the rule of
        /// <paramref name="shouldBeAllLabelsInQuestion"/> would return are left out, and all the others are returned.
        /// </param>
        Task<IEnumerable<GetQuestionsForTrainingResult>> GetQuestionsForTrainingAsync(Guid userId, IEnumerable<Guid> questionnairesIds,
            IEnumerable<string>? labels, bool shouldBeAllLabelsInQuestion, bool labelsShouldBeAbsent);
        Task UpdateQuestionStatusAsync(UserQuestionStatus newQuestionStatus, TrainingResult trainingResult, Api.Models.QuestionStatus defaultQuestionStatus);
        Task<UserQuestionStatus?> GetUserQuestionStatusAsync(Guid userId, Guid questionId);
    }
}
