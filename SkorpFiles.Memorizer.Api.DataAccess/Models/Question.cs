using SkorpFiles.Memorizer.Api.DataAccess.Models.Abstract;
using SkorpFiles.Memorizer.Api.Models.Enums;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SkorpFiles.Memorizer.Api.DataAccess.Models
{
    [Table("rQuestion", Schema = Constants.MemorizerSchemaName)]
    public class Question:ObjectWithLifetime
    {
        [Key]
        public Guid QuestionId { get; set; }
        public QuestionType QuestionType { get; set; }
        public string QuestionText { get; set; } = null!;
        /// <summary>
        /// True when <see cref="QuestionText"/> is Markdown rather than plain text.
        /// </summary>
        public bool QuestionTextIsMarkdown { get; set; }
        public string? QuestionUntypedAnswer { get; set; }
        /// <summary>
        /// True when <see cref="QuestionUntypedAnswer"/> is Markdown rather than plain text.
        /// </summary>
        public bool QuestionUntypedAnswerIsMarkdown { get; set; }
        public bool QuestionIsEnabled { get; set; }
        public string? QuestionReference { get; set; }
        public bool QuestionIsFixed { get; set; }
        public int QuestionEstimatedTrainingTimeSeconds { get; set; }
        public Guid QuestionnaireId { get; set; }
        public int QuestionQuestionnaireCode { get; set; }

        public List<QuestionLabel> LabelsForQuestion { get; set; } = [];
        public Questionnaire? Questionnaire { get; set; }
        public List<QuestionUser> UsersForQuestion { get; set; } = [];
        public List<TypedAnswer> TypedAnswers { get; set; } = [];
        public List<TrainingResult> TrainingResults { get; set; } = [];
        public List<Image> Images { get; set; } = [];
    }
}