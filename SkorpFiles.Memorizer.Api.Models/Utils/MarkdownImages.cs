using System.Text.RegularExpressions;

namespace SkorpFiles.Memorizer.Api.Models.Utils
{
    /// <summary>
    /// Finds uploaded images referenced in Markdown texts. An image is referenced by its ID with the <c>img:</c> scheme,
    /// usually as <c>![alt](img:{imageId})</c>, but any <c>img:{imageId}</c> counts (with a title, in a reference-style
    /// definition), since linking an extra image of the author's own is harmless.
    /// </summary>
    public static partial class MarkdownImages
    {
        public const string ImageScheme = "img:";

        /// <summary>
        /// The distinct IDs of the images referenced in the text, in the order of their first appearance.
        /// </summary>
        public static IReadOnlyList<Guid> FindImageIds(string? markdown)
        {
            if (string.IsNullOrEmpty(markdown))
                return [];

            var ids = new List<Guid>();
            foreach (Match match in ImageReferenceRegex().Matches(markdown))
            {
                var id = Guid.Parse(match.Groups["id"].Value);
                if (id != Guid.Empty && !ids.Contains(id))
                    ids.Add(id);
            }

            return ids;
        }

        /// <summary>
        /// The IDs of the images referenced in the text and the untyped answer of a question, taking only the fields
        /// that are Markdown: in plain text <c>img:</c> is not rendered as an image.
        /// </summary>
        public static IReadOnlyList<Guid> FindImageIds(string? text, bool textIsMarkdown, string? untypedAnswer, bool untypedAnswerIsMarkdown)
        {
            var textIds = textIsMarkdown ? FindImageIds(text) : [];
            var answerIds = untypedAnswerIsMarkdown ? FindImageIds(untypedAnswer) : [];
            return [.. textIds.Concat(answerIds).Distinct()];
        }

        // "img:" not glued to a preceding letter or digit, then a GUID in the standard 8-4-4-4-12 form
        // not followed by more GUID characters.
        [GeneratedRegex(@"(?<![A-Za-z0-9])img:(?<id>[0-9A-Fa-f]{8}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{12})(?![0-9A-Fa-f-])",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex ImageReferenceRegex();
    }
}
