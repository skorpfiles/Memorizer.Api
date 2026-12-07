using SkorpFiles.Memorizer.Api.Models.Enums;

namespace SkorpFiles.Memorizer.Api.Models.RequestModels
{
    public class UpdateTrainingRequest
    {
        public Guid? Id { get; set; }
        public string? Name { get; set; }
        public bool RefreshLastTime { get; set; }
        public TrainingLengthType? LengthType { get; set; }
        public int? QuestionsCount { get; set; }
        public int? TimeMinutes { get; set; }
        public decimal? NewQuestionsFraction { get; set; }
        public decimal? PenaltyQuestionsFraction { get; set; }
        public IEnumerable<Guid>? QuestionnairesIds { get; set; }

        /// <summary>
        /// Names of the labels to select questions by. Null leaves the labels unchanged on update;
        /// an empty collection removes all the labels.
        /// </summary>
        public IEnumerable<string>? Labels { get; set; }
        public bool? ShouldBeAllLabelsInQuestion { get; set; }
        public bool? LabelsShouldBeAbsent { get; set; }
    }
}
