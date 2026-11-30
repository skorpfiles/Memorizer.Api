namespace SkorpFiles.Memorizer.Api.Models.Exceptions
{
    /// <summary>
    /// Requested labels are malformed, unknown, or not applicable to the questionnaires they are requested for.
    /// The web layer answers it with Bad Request.
    /// </summary>
    [Serializable]
    public class IncorrectLabelsException : ArgumentException
    {
        public IncorrectLabelsException() { }
        public IncorrectLabelsException(string message) : base(message) { }
        public IncorrectLabelsException(string message, Exception inner) : base(message, inner) { }
    }
}
