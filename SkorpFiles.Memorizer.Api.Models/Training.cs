using SkorpFiles.Memorizer.Api.Models.Abstract;
using SkorpFiles.Memorizer.Api.Models.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SkorpFiles.Memorizer.Api.Models
{
    public class Training : Entity
    {
        public string? Name { get; set; }
        public DateTime LastTimeUtc { get; set; }
        public TrainingLengthType LengthType { get; set; }
        public int QuestionsCount { get; set; }
        public int TimeMinutes { get; set; }
        public decimal NewQuestionsFraction {  get; set; }
        public decimal PenaltyQuestionsFraction {  get; set; }
        public List<Questionnaire>? Questionnaires {  get; set; }

        /// <summary>
        /// Names of the labels the training selects questions by.
        /// </summary>
        public IEnumerable<string>? Labels { get; set; }

        /// <summary>
        /// If true, only questions containing ALL the training labels are selected (AND);
        /// if false, questions containing ANY of the training labels are selected (OR).
        /// </summary>
        public bool ShouldBeAllLabelsInQuestion { get; set; }

        /// <summary>
        /// If true, the training labels exclude questions instead of selecting them: questions containing
        /// ANY of the labels (or ALL of them, when <see cref="ShouldBeAllLabelsInQuestion"/> is true)
        /// are left out of the training.
        /// </summary>
        public bool LabelsShouldBeAbsent { get; set; }
    }
}
