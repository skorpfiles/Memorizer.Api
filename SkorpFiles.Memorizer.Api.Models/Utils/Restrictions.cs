namespace SkorpFiles.Memorizer.Api.Models.Utils
{
    public static class Restrictions
    {
        public const int QuestionnaireNameMaxLength = 10000;
        public const int QuestionTextMaxLength = 100000;
        public const int QuestionUntypedAnswerMaxLength = 100000;
        public const int QuestionReferenceMaxLength = 100000;
        public const int QuestionTrainingTimeSecondsMinValue = 1;
        public const int QuestionTrainingTimeSecondsMaxValue = 21600;
        public const int TypedAnswerTextMaxLength = 100000;
        public const int LabelNameMaxLength = 450;

        public const int MaxCountOfLabelsPerQuestion = 100;
        public const int MaxCountOfLabelsForQuestionsFilter = 100;
        public const int MaxCountOfLabelsPerTraining = 100;

        public const int ImageMaxSizeBytes = 5 * 1024 * 1024;
        public const int ImageMaxWidthOrHeight = 10000;
        public const int ImageBlobNameMaxLength = 200;
        public const int ImageContentTypeMaxLength = 100;
        public const int MaxCountOfImagesForLinks = 100;
        public const int MaxCountOfImagesPerQuestion = 100;
        /// <summary>
        /// Six days: links are signed with a user delegation key, which Azure issues for at most seven days.
        /// </summary>
        public const int ImageLinksMaxLifetimeHours = 6 * 24;

        public const int InitialQuestionRating = 50;
        public const int MinQuestionRating = 1;
        public const int MaxQuestionRating = 50;
    }
}
