using SkorpFiles.Memorizer.Api.Models.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SkorpFiles.Memorizer.Api.Models.RequestModels
{
    public class TrainingOptions
    {
        public TrainingLengthType LengthType { get; set; }
        public int LengthValue { get; set; } //for time - seconds
        public double NewQuestionsFraction {  get; set; }
        public double PrioritizedPenaltyQuestionsFraction {  get; set; }
        public MakingTrainingListStrategies MakingTrainingListStrategy { get; set; }

        /// <summary>
        /// Labels to select questions by; null or empty means questions are selected regardless of labels.
        /// </summary>
        public IEnumerable<string>? Labels { get; set; }

        /// <summary>
        /// If true, only questions containing ALL the labels are selected (AND);
        /// if false, questions containing ANY of the labels are selected (OR).
        /// </summary>
        public bool ShouldBeAllLabelsInQuestion { get; set; }

        /// <summary>
        /// If true, the labels exclude questions instead of selecting them: questions containing ANY of the labels
        /// (or ALL of them, when <see cref="ShouldBeAllLabelsInQuestion"/> is true) are left out.
        /// </summary>
        public bool LabelsShouldBeAbsent { get; set; }
    }
}
