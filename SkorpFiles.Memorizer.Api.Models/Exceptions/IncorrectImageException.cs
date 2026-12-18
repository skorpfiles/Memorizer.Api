namespace SkorpFiles.Memorizer.Api.Models.Exceptions
{
    /// <summary>
    /// An uploaded image is empty, too large, of an unsupported format, or the request about images is malformed.
    /// The web layer answers it with Bad Request.
    /// </summary>
    [Serializable]
    public class IncorrectImageException : ArgumentException
    {
        public IncorrectImageException() { }
        public IncorrectImageException(string message) : base(message) { }
        public IncorrectImageException(string message, Exception inner) : base(message, inner) { }
    }
}
