namespace SkorpFiles.Memorizer.Api.Models.RequestModels
{
    /// <summary>
    /// Restricts the questions of a questionnaire whose counts and total training time are calculated.
    /// </summary>
    public class GetQuestionsCountsRequest
    {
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
