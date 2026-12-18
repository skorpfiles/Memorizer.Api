using AutoMapper;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using SkorpFiles.Memorizer.Api.BusinessLogic.Mapping;
using SkorpFiles.Memorizer.Api.DataAccess.Mapping;
using SkorpFiles.Memorizer.Api.Models;

namespace SkorpFiles.Memorizer.Api.BusinessLogic.Tests
{
    /// <summary>
    /// The Markdown flags travel from the database to the questions for editing and for trainings, and back on saving.
    /// </summary>
    [TestClass]
    public class QuestionMarkdownFlagsMappingUnitTests
    {
        private readonly IMapper _mapper;

        public QuestionMarkdownFlagsMappingUnitTests()
        {
            var mapperExpression = new MapperConfigurationExpression();
            mapperExpression.AddProfile(new DataAccessMappingProfile());
            mapperExpression.AddProfile(new BusinessLogicMappingProfile());
            _mapper = new MapperConfiguration(mapperExpression, NullLoggerFactory.Instance).CreateMapper();
        }

        [TestMethod]
        [DataRow(true, false)]
        [DataRow(false, true)]
        public void Map_QuestionFromDatabase_FlagsInExistingQuestion(bool textIsMarkdown, bool untypedAnswerIsMarkdown)
        {
            var source = new DataAccess.Models.Question
            {
                QuestionId = Guid.NewGuid(),
                QuestionText = "![chart](img:3f2a9c1e-0000-0000-0000-000000000000)",
                QuestionTextIsMarkdown = textIsMarkdown,
                QuestionUntypedAnswer = "**bold**",
                QuestionUntypedAnswerIsMarkdown = untypedAnswerIsMarkdown
            };

            var result = _mapper.Map<ExistingQuestion>(source);

            result.TextIsMarkdown.Should().Be(textIsMarkdown);
            result.UntypedAnswerIsMarkdown.Should().Be(untypedAnswerIsMarkdown);
        }

        [TestMethod]
        [DataRow(true, false)]
        [DataRow(false, true)]
        public void Map_QuestionToUpdate_FlagsInDatabaseQuestion(bool textIsMarkdown, bool untypedAnswerIsMarkdown)
        {
            var source = new QuestionToUpdate
            {
                Text = "Text",
                TextIsMarkdown = textIsMarkdown,
                UntypedAnswer = "Answer",
                UntypedAnswerIsMarkdown = untypedAnswerIsMarkdown
            };

            var result = _mapper.Map<DataAccess.Models.Question>(source);

            result.QuestionTextIsMarkdown.Should().Be(textIsMarkdown);
            result.QuestionUntypedAnswerIsMarkdown.Should().Be(untypedAnswerIsMarkdown);
        }

        [TestMethod]
        [DataRow(true, false)]
        [DataRow(false, true)]
        public void Map_QuestionForTraining_FlagsInExistingQuestion(bool textIsMarkdown, bool untypedAnswerIsMarkdown)
        {
            var source = new GetQuestionsForTrainingResult
            {
                Id = Guid.NewGuid(),
                QuestionText = "Text",
                QuestionTextIsMarkdown = textIsMarkdown,
                QuestionUntypedAnswer = "Answer",
                QuestionUntypedAnswerIsMarkdown = untypedAnswerIsMarkdown,
                QuestionnaireName = "Questionnaire"
            };

            var result = _mapper.Map<ExistingQuestion>(source);

            result.TextIsMarkdown.Should().Be(textIsMarkdown);
            result.UntypedAnswerIsMarkdown.Should().Be(untypedAnswerIsMarkdown);
        }
    }
}
