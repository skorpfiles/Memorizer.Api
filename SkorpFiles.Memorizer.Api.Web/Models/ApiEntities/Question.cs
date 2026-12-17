using SkorpFiles.Memorizer.Api.Models.Enums;

namespace SkorpFiles.Memorizer.Api.Web.Models.ApiEntities
{
    public class Question
    {
        public Guid? Id { get; set; }
        public int? CodeInQuestionnaire { get; set; }
        public string? Type { get; set; }
        public string? Text { get; set; }
        /// <summary>
        /// True when <see cref="Text"/> is Markdown. Images in it are written as <c>![alt](img:{imageId})</c>.
        /// </summary>
        public bool TextIsMarkdown { get; set; }
        public string? UntypedAnswer { get; set; }
        /// <summary>
        /// True when <see cref="UntypedAnswer"/> is Markdown. Images in it are written as <c>![alt](img:{imageId})</c>.
        /// </summary>
        public bool UntypedAnswerIsMarkdown { get; set; }
        public bool Enabled { get; set; }
        public string? Reference { get; set; }
        public bool IsFixed { get; set; }
        public UserQuestionStatus? MyStatus { get; set; }
        public int EstimatedTrainingTimeSeconds { get; set; }
        public IEnumerable<string>? Labels { get; set; }
    }
}
