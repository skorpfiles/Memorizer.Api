using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SkorpFiles.Memorizer.Api.DataAccess.Extensions;
using SkorpFiles.Memorizer.Api.DataAccess.Interfaces;
using SkorpFiles.Memorizer.Api.DataAccess.Repositories;
using SkorpFiles.Memorizer.Api.Models;
using SkorpFiles.Memorizer.Api.Models.Enums;
using SkorpFiles.Memorizer.Api.Models.Exceptions;
using SkorpFiles.Memorizer.Api.Models.RequestModels;

namespace SkorpFiles.Memorizer.Api.DataAccess.Tests
{
    /// <summary>
    /// Linking uploaded images to questions when the questions are saved, and the rule for who may get links to an image.
    /// </summary>
    [TestClass]
    [TestCategory(TestCategories.Integration)]
    public class ImagesIntegrationTests : IntegrationTestsBase
    {
        private EditingRepository CreateEditingRepository() =>
            new(DbContext, Mapper, ServiceProvider.GetRequiredService<ILabelsService>());

        private ImagesRepository CreateImagesRepository() => new(DbContext);

        // ---------------------------------------------------------------- Linking on save

        [TestMethod]
        public async Task UpdateQuestionsAsync_NewMarkdownQuestion_LinksImagesFromTextAndUntypedAnswer()
        {
            var inText = await AddImageAsync(ScriptData.Alice);
            var inAnswer = await AddImageAsync(ScriptData.Alice);

            var questionId = await CreateQuestionAsync(
                $"What is shown?\n\n![picture](img:{inText})", textIsMarkdown: true,
                $"This: ![answer](img:{inAnswer} \"title\")", untypedAnswerIsMarkdown: true);

            (await GetImageQuestionIdAsync(inText)).Should().Be(questionId);
            (await GetImageQuestionIdAsync(inAnswer)).Should().Be(questionId);
        }

        [TestMethod]
        public async Task UpdateQuestionsAsync_ReferenceInPlainText_ImageNotLinked()
        {
            var inText = await AddImageAsync(ScriptData.Alice);
            var inAnswer = await AddImageAsync(ScriptData.Alice);

            await CreateQuestionAsync(
                $"![picture](img:{inText})", textIsMarkdown: false,
                $"![answer](img:{inAnswer})", untypedAnswerIsMarkdown: false);

            (await GetImageQuestionIdAsync(inText)).Should().BeNull();
            (await GetImageQuestionIdAsync(inAnswer)).Should().BeNull();
        }

        [TestMethod]
        public async Task UpdateQuestionsAsync_ForeignRemovedOrAttachedImages_StayAsTheyAre()
        {
            var foreign = await AddImageAsync(ScriptData.Bob);
            var removed = await AddImageAsync(ScriptData.Alice, isRemoved: true);
            var otherQuestionId = ScriptData.QuestionId(2, 1);
            var attachedElsewhere = await AddImageAsync(ScriptData.Alice, otherQuestionId);
            var own = await AddImageAsync(ScriptData.Alice);

            var questionId = await CreateQuestionAsync(
                $"![a](img:{foreign}) ![b](img:{removed}) ![c](img:{attachedElsewhere}) ![d](img:{own})", textIsMarkdown: true);

            (await GetImageQuestionIdAsync(foreign)).Should().BeNull();
            (await GetImageQuestionIdAsync(removed)).Should().BeNull();
            (await GetImageQuestionIdAsync(attachedElsewhere)).Should().Be(otherQuestionId);
            (await GetImageQuestionIdAsync(own)).Should().Be(questionId);
        }

        [TestMethod]
        public async Task UpdateQuestionsAsync_ChangedText_LinksNewImagesAndReleasesDroppedOnes()
        {
            var dropped = await AddImageAsync(ScriptData.Alice);
            var kept = await AddImageAsync(ScriptData.Alice);
            var added = await AddImageAsync(ScriptData.Alice);
            var questionId = await CreateQuestionAsync($"![1](img:{dropped}) ![2](img:{kept})", textIsMarkdown: true);

            await UpdateQuestionAsync(questionId, $"![2](img:{kept}) ![3](img:{added})", textIsMarkdown: true);

            (await GetImageQuestionIdAsync(dropped)).Should().BeNull();
            (await GetImageQuestionIdAsync(kept)).Should().Be(questionId);
            (await GetImageQuestionIdAsync(added)).Should().Be(questionId);
        }

        [TestMethod]
        public async Task UpdateQuestionsAsync_SwitchedToPlainText_ReleasesImages()
        {
            var image = await AddImageAsync(ScriptData.Alice);
            var text = $"![1](img:{image})";
            var questionId = await CreateQuestionAsync(text, textIsMarkdown: true);

            await UpdateQuestionAsync(questionId, text, textIsMarkdown: false);

            (await GetImageQuestionIdAsync(image)).Should().BeNull();
        }

        [TestMethod]
        public async Task UpdateQuestionsAsync_UnchangedTexts_ImagesNotTouched()
        {
            var image = await AddImageAsync(ScriptData.Alice);
            var text = $"![1](img:{image})";
            var questionId = await CreateQuestionAsync(text, textIsMarkdown: true);
            // Detach the image behind the repository's back: an update that doesn't change the texts mustn't look at them.
            await using (var context = FreshContext())
            {
                var stored = await context.Images.SingleAsync(i => i.ImageId == image);
                stored.QuestionId = null;
                await context.SaveChangesAsync();
            }

            await UpdateQuestionAsync(questionId, text, textIsMarkdown: true, estimatedTrainingTimeSeconds: 90);

            (await GetImageQuestionIdAsync(image)).Should().BeNull();
            (await FreshContext().Questions.SingleAsync(q => q.QuestionId == questionId)).QuestionEstimatedTrainingTimeSeconds.Should().Be(90);
        }

        [TestMethod]
        public async Task UpdateQuestionsAsync_ImageMovedBetweenQuestionsInOneRequest_EndsWithTheNewQuestion()
        {
            var image = await AddImageAsync(ScriptData.Alice);
            var from = await CreateQuestionAsync($"From ![1](img:{image})", textIsMarkdown: true);
            var to = await CreateQuestionAsync("To", textIsMarkdown: true);

            // The receiving question comes first, so the image is still taken when the request is read in order.
            await CreateEditingRepository().UpdateQuestionsAsync(ScriptData.Alice, new UpdateQuestionsRequest
            {
                QuestionnaireId = ScriptData.AlicePublicQuestionnaire,
                UpdatedQuestions =
                [
                    CreateQuestion($"To ![1](img:{image})", true, null, false, to),
                    CreateQuestion("From", true, null, false, from)
                ]
            });

            (await GetImageQuestionIdAsync(image)).Should().Be(to);
        }

        [TestMethod]
        public async Task UpdateQuestionsAsync_TooManyImages_IncorrectImageException()
        {
            var text = string.Concat(Enumerable.Range(0, Api.Models.Utils.Restrictions.MaxCountOfImagesPerQuestion + 1)
                .Select(_ => $"![x](img:{Guid.NewGuid()}) "));

            Func<Task> act = () => CreateQuestionAsync(text, textIsMarkdown: true);

            await act.Should().ThrowAsync<IncorrectImageException>();
        }

        // ---------------------------------------------------------------- Access to links

        [TestMethod]
        public async Task GetAccessibleImagesAsync_UnattachedImage_OnlyForOwner()
        {
            var image = await AddImageAsync(ScriptData.Alice);
            var repository = CreateImagesRepository();

            (await repository.GetAccessibleImagesAsync(ScriptData.Alice, [image])).Select(i => i.Id).Should().Equal(image);
            (await repository.GetAccessibleImagesAsync(ScriptData.Bob, [image])).Should().BeEmpty();
        }

        [TestMethod]
        public async Task GetAccessibleImagesAsync_ImageOfQuestion_ForEveryoneWhoMayReadTheQuestionnaire()
        {
            var inPublic = await AddImageAsync(ScriptData.Alice, ScriptData.QuestionId(2, 1));
            var inPrivate = await AddImageAsync(ScriptData.Alice, ScriptData.QuestionId(1, 1));
            var inRemovedQuestionnaire = await AddImageAsync(ScriptData.Alice, ScriptData.QuestionId(3, 1));
            var repository = CreateImagesRepository();

            (await repository.GetAccessibleImagesAsync(ScriptData.Bob, [inPublic, inPrivate, inRemovedQuestionnaire]))
                .Select(i => i.Id).Should().BeEquivalentTo(new Guid?[] { inPublic });
            (await repository.GetAccessibleImagesAsync(ScriptData.Alice, [inPublic, inPrivate, inRemovedQuestionnaire]))
                .Select(i => i.Id).Should().BeEquivalentTo(new Guid?[] { inPublic, inPrivate, inRemovedQuestionnaire });
        }

        [TestMethod]
        public async Task GetAccessibleImagesAsync_ImageOfDeletedQuestion_OnlyForOwner()
        {
            var image = await AddImageAsync(ScriptData.Alice);
            var questionId = await CreateQuestionAsync($"![1](img:{image})", textIsMarkdown: true);
            await CreateEditingRepository().UpdateQuestionsAsync(ScriptData.Alice, new UpdateQuestionsRequest
            {
                QuestionnaireId = ScriptData.AlicePublicQuestionnaire,
                DeletedQuestions = [new QuestionIdentifier { Id = questionId }]
            });
            var repository = CreateImagesRepository();

            (await repository.GetAccessibleImagesAsync(ScriptData.Bob, [image])).Should().BeEmpty();
            (await repository.GetAccessibleImagesAsync(ScriptData.Alice, [image])).Should().HaveCount(1);
        }

        [TestMethod]
        public async Task GetAccessibleImagesAsync_RemovedImage_ForNobody()
        {
            var image = await AddImageAsync(ScriptData.Alice, ScriptData.QuestionId(2, 1), isRemoved: true);
            var repository = CreateImagesRepository();

            (await repository.GetAccessibleImagesAsync(ScriptData.Alice, [image])).Should().BeEmpty();
            (await repository.GetAccessibleImagesAsync(ScriptData.Bob, [image])).Should().BeEmpty();
        }

        [TestMethod]
        public async Task AddImageAsync_NewImage_ReadBackWithAllFields()
        {
            var image = new Image
            {
                Id = Guid.NewGuid(),
                OwnerId = ScriptData.Carol,
                BlobName = $"{Guid.NewGuid():N}.webp",
                ContentType = "image/webp",
                SizeBytes = 12345,
                Width = 640,
                Height = 480
            };

            await CreateImagesRepository().AddImageAsync(image);

            var stored = (await CreateImagesRepository().GetAccessibleImagesAsync(ScriptData.Carol, [image.Id.Value])).Single();
            stored.Should().BeEquivalentTo(image, o => o.Excluding(i => i.CreationTimeUtc));
            stored.QuestionId.Should().BeNull();
            stored.IsRemoved.Should().BeFalse();
        }

        // ---------------------------------------------------------------- Helpers

        private async Task<Guid> AddImageAsync(Guid ownerId, Guid? questionId = null, bool isRemoved = false)
        {
            var imageId = Guid.NewGuid();
            await using var context = FreshContext();
            context.Images.Add(new Models.Image
            {
                ImageId = imageId,
                OwnerId = ownerId.ToAspNetUserIdString()!,
                QuestionId = questionId,
                ImageBlobName = $"{imageId:N}.png",
                ImageContentType = "image/png",
                ImageSizeBytes = 100,
                ImageWidth = 10,
                ImageHeight = 10,
                ObjectCreationTimeUtc = DateTime.UtcNow,
                ObjectIsRemoved = isRemoved,
                ObjectRemovalTimeUtc = isRemoved ? DateTime.UtcNow : null
            });
            await context.SaveChangesAsync();
            return imageId;
        }

        private async Task<Guid?> GetImageQuestionIdAsync(Guid imageId) =>
            (await FreshContext().Images.SingleAsync(i => i.ImageId == imageId)).QuestionId;

        /// <summary>Creates a question in alice's public questionnaire and returns its ID.</summary>
        private async Task<Guid> CreateQuestionAsync(string text, bool textIsMarkdown, string? untypedAnswer = null, bool untypedAnswerIsMarkdown = false)
        {
            var existingIds = await QuestionIdsOfQuestionnaireAsync();

            await CreateEditingRepository().UpdateQuestionsAsync(ScriptData.Alice, new UpdateQuestionsRequest
            {
                QuestionnaireId = ScriptData.AlicePublicQuestionnaire,
                CreatedQuestions = [CreateQuestion(text, textIsMarkdown, untypedAnswer, untypedAnswerIsMarkdown)]
            });

            return (await QuestionIdsOfQuestionnaireAsync()).Except(existingIds).Single();
        }

        private Task<List<Guid>> QuestionIdsOfQuestionnaireAsync() =>
            FreshContext().Questions
                .Where(q => q.QuestionnaireId == ScriptData.AlicePublicQuestionnaire)
                .Select(q => q.QuestionId)
                .ToListAsync();

        private Task UpdateQuestionAsync(Guid questionId, string text, bool textIsMarkdown, int estimatedTrainingTimeSeconds = 30) =>
            CreateEditingRepository().UpdateQuestionsAsync(ScriptData.Alice, new UpdateQuestionsRequest
            {
                QuestionnaireId = ScriptData.AlicePublicQuestionnaire,
                UpdatedQuestions = [CreateQuestion(text, textIsMarkdown, null, false, questionId, estimatedTrainingTimeSeconds)]
            });

        private static QuestionToUpdate CreateQuestion(string text, bool textIsMarkdown, string? untypedAnswer, bool untypedAnswerIsMarkdown,
            Guid? id = null, int estimatedTrainingTimeSeconds = 30) => new()
            {
                Id = id,
                Type = untypedAnswer == null ? QuestionType.Task : QuestionType.UntypedAnswer,
                Text = text,
                TextIsMarkdown = textIsMarkdown,
                UntypedAnswer = untypedAnswer,
                UntypedAnswerIsMarkdown = untypedAnswerIsMarkdown,
                IsEnabled = true,
                EstimatedTrainingTimeSeconds = estimatedTrainingTimeSeconds
            };
    }
}
