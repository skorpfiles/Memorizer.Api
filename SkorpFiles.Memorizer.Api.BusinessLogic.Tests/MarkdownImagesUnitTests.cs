using FluentAssertions;
using SkorpFiles.Memorizer.Api.Models.Utils;

namespace SkorpFiles.Memorizer.Api.BusinessLogic.Tests
{
    [TestClass]
    public class MarkdownImagesUnitTests
    {
        private static readonly Guid First = Guid.Parse("0f8fad5b-d9cb-469f-a165-70867728950e");
        private static readonly Guid Second = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");

        [TestMethod]
        [DataRow(null)]
        [DataRow("")]
        [DataRow("No images here, just ![a picture](https://example.com/a.png).")]
        public void FindImageIds_NoReferences_Empty(string? markdown) =>
            MarkdownImages.FindImageIds(markdown).Should().BeEmpty();

        [TestMethod]
        public void FindImageIds_SeveralReferences_DistinctIdsInOrderOfAppearance()
        {
            var markdown = $"""
                # Heading
                ![second](img:{Second}) and ![first](img:{First} "With a title")
                Again: ![second again](IMG:{Second.ToString().ToUpperInvariant()})
                [reference]: img:{First}
                """;

            MarkdownImages.FindImageIds(markdown).Should().Equal(Second, First);
        }

        [TestMethod]
        [DataRow("![x](img:{0}0)", DisplayName = "Longer than a GUID")]
        [DataRow("![x](img:{0}-1)", DisplayName = "GUID followed by a dash")]
        [DataRow("![x](myimg:{0})", DisplayName = "Another scheme ending with img")]
        [DataRow("![x](img:{{{0}}})", DisplayName = "GUID in braces")]
        [DataRow("![x](img:00000000-0000-0000-0000-000000000000)", DisplayName = "Empty GUID")]
        public void FindImageIds_NotAReference_Empty(string format) =>
            MarkdownImages.FindImageIds(string.Format(format, First)).Should().BeEmpty();

        [TestMethod]
        [DataRow(true, true, new[] { 0, 1 })]
        [DataRow(true, false, new[] { 0 })]
        [DataRow(false, true, new[] { 1 })]
        [DataRow(false, false, new int[0])]
        public void FindImageIds_QuestionFields_OnlyMarkdownFieldsCount(bool textIsMarkdown, bool untypedAnswerIsMarkdown, int[] expected)
        {
            var ids = new[] { First, Second };

            var result = MarkdownImages.FindImageIds($"![t](img:{First})", textIsMarkdown, $"![a](img:{Second})", untypedAnswerIsMarkdown);

            result.Should().Equal(expected.Select(i => ids[i]));
        }

        [TestMethod]
        public void FindImageIds_SameImageInTextAndAnswer_Once() =>
            MarkdownImages.FindImageIds($"![t](img:{First})", true, $"![a](img:{First})", true).Should().Equal(First);
    }
}
