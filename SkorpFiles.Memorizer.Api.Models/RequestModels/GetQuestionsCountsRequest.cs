namespace SkorpFiles.Memorizer.Api.Models.RequestModels
{
    /// <summary>
    /// The questionnaires whose question counts and total training time are calculated, and the labels
    /// restricting which of their questions are counted.
    /// </summary>
    public class GetQuestionsCountsRequest
    {
        /// <summary>
        /// The questionnaires to calculate the counts for, each separately. Duplicates are counted once.
        /// Null or empty: there is nothing to calculate.
        /// </summary>
        public IEnumerable<Guid>? QuestionnairesIds { get; set; }

        /// <summary>
        /// Only questions carrying these labels are counted. Null or empty: every question is counted.
        /// </summary>
        public IEnumerable<string>? Labels { get; set; }

        /// <summary>
        /// True: a question is counted when it carries all of <see cref="Labels"/>.
        /// False: a question is counted when it carries at least one of them.
        /// </summary>
        public bool ShouldBeAllLabelsInQuestion { get; set; }
    }
}
