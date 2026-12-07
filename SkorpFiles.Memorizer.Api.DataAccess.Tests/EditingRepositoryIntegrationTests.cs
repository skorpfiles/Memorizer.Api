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
    [TestClass]
    [TestCategory(TestCategories.Integration)]
    public class EditingRepositoryIntegrationTests : IntegrationTestsBase
    {
        private EditingRepository CreateRepository() => new EditingRepository(DbContext, Mapper, ServiceProvider.GetRequiredService<ILabelsService>());

        // ---------------------------------------------------------------- Questionnaires

        [TestMethod]
        public async Task GetQuestionnairesAsync_ReturnsPublicAndOwnQuestionnaires_HidesForeignPrivate()
        {
            var userId = ScriptData.Alice;
            var userIdString = userId.ToAspNetUserIdString();

            var expectedCount = await DbContext.Questionnaires.CountAsync(q =>
                !q.ObjectIsRemoved &&
                (q.QuestionnaireAvailability == Availability.Public || q.OwnerId == userIdString));

            var repository = CreateRepository();

            var result = await repository.GetQuestionnairesAsync(userId, new GetQuestionnairesRequest());

            result.TotalCount.Should().Be(expectedCount);
            result.Items.Should().HaveCount(expectedCount);
            // Never a foreign private questionnaire, never a removed one.
            result.Items.Should().OnlyContain(q =>
                q.Availability == Availability.Public || q.OwnerId == userId);
            result.Items.Select(q => q.Id).Should().Contain(ScriptData.AlicePublicQuestionnaire);
            result.Items.Select(q => q.Id).Should().NotContain(ScriptData.BobPrivateQuestionnaire);
            result.Items.Select(q => q.Id).Should().NotContain(ScriptData.AliceRemovedQuestionnaire);
        }

        [TestMethod]
        public async Task GetQuestionnairesAsync_FilterOwnPrivate_ReturnsOnlyOwnPrivate()
        {
            var userId = ScriptData.Alice;
            var userIdString = userId.ToAspNetUserIdString();

            var expectedIds = await DbContext.Questionnaires
                .Where(q => !q.ObjectIsRemoved && q.OwnerId == userIdString &&
                            q.QuestionnaireAvailability == Availability.Private)
                .Select(q => q.QuestionnaireId)
                .ToListAsync();

            var repository = CreateRepository();

            var result = await repository.GetQuestionnairesAsync(userId, new GetQuestionnairesRequest
            {
                Origin = Origin.Own,
                Availability = Availability.Private
            });

            result.Items.Select(q => q.Id!.Value).Should().BeEquivalentTo(expectedIds);
        }

        [TestMethod]
        public async Task GetQuestionnaireAsync_ById_ReturnsQuestionnaireWithCounts()
        {
            var userId = ScriptData.Alice;
            var questionnaireId = ScriptData.AlicePublicQuestionnaire;

            var expected = await DbContext.Questionnaires.SingleAsync(q => q.QuestionnaireId == questionnaireId);
            var expectedTotalQuestions = await DbContext.Questions.CountAsync(q => q.QuestionnaireId == questionnaireId && !q.ObjectIsRemoved);

            var repository = CreateRepository();

            var result = await repository.GetQuestionnaireAsync(userId, questionnaireId, calculateTime: true, includeLabelsList: false);

            result.Should().NotBeNull();
            result!.Id.Should().Be(questionnaireId);
            result.Name.Should().Be(expected.QuestionnaireName);
            result.Availability.Should().Be(expected.QuestionnaireAvailability);
            result.OwnerId.Should().Be(userId);
            result.CountsOfQuestions!.Total.Should().Be(expectedTotalQuestions);
        }

        [TestMethod]
        public async Task GetQuestionnaireAsync_CountsAndTime_ExcludeRemovedQuestions()
        {
            // carol has statuses on several questions of alice's public questionnaire 2, one of them
            // (code 25) on a removed question; codes 25 and 50 are removed.
            var userId = ScriptData.Carol;
            var expected = await ExpectedQuestionsCountsAsync(userId, 2, NonRemovedCodes);

            var repository = CreateRepository();

            var result = await repository.GetQuestionnaireAsync(userId, ScriptData.AlicePublicQuestionnaire, calculateTime: true, includeLabelsList: false);
            var countsWithoutLabels = await CountQuestionsOfQuestionnaireAsync(userId, ScriptData.AlicePublicQuestionnaire);

            result.Should().NotBeNull();
            result!.CountsOfQuestions.Should().BeEquivalentTo(expected.CountsOfQuestions);
            result.TotalTrainingTimeSeconds.Should().Be(expected.TotalTrainingTimeSeconds);
            // Without labels, GetQuestionsCounts reports exactly what GetQuestionnaire does.
            countsWithoutLabels.CountsOfQuestions.Should().BeEquivalentTo(result.CountsOfQuestions);
            countsWithoutLabels.TotalTrainingTimeSeconds.Should().Be(result.TotalTrainingTimeSeconds);
        }

        [TestMethod]
        public async Task GetQuestionnaireAsync_ByCode_ReturnsSameQuestionnaire()
        {
            var userId = ScriptData.Alice;
            var expected = await DbContext.Questionnaires.SingleAsync(q => q.QuestionnaireId == ScriptData.AlicePublicQuestionnaire);

            var repository = CreateRepository();

            var result = await repository.GetQuestionnaireAsync(userId, expected.QuestionnaireCode, calculateTime: true, includeLabelsList: false);

            result.Should().NotBeNull();
            result!.Id.Should().Be(expected.QuestionnaireId);
        }

        [TestMethod]
        public async Task GetQuestionnaireAsync_ForeignPrivate_ThrowsAccessDenied()
        {
            var repository = CreateRepository();

            var act = async () => await repository.GetQuestionnaireAsync(ScriptData.Alice, ScriptData.BobPrivateQuestionnaire, calculateTime: true, includeLabelsList: false);

            await act.Should().ThrowAsync<AccessDeniedForUserException>();
        }

        [TestMethod]
        public async Task GetQuestionnaireAsync_ById_WithIncludeLabelsList_ReturnsDistinctLabelsAcrossQuestions()
        {
            var userId = ScriptData.Alice;
            // Questionnaire 2 "Spanish: everyday verbs" has "Conjugation" and "Grammar" labels, each
            // on several questions (see TestData.sql section 10) - Distinct() should collapse the
            // repeats. Its removed question 50 is labelled "Removed Question Only", used nowhere
            // else, so BeEquivalentTo (an exact-set match) also confirms that label is excluded.
            var questionnaireId = ScriptData.AlicePublicQuestionnaire;

            var repository = CreateRepository();

            var result = await repository.GetQuestionnaireAsync(userId, questionnaireId, calculateTime: true, includeLabelsList: true);

            result.Should().NotBeNull();
            result!.LabelsForQuestionnaire.Should().BeEquivalentTo(new[] { "Conjugation", "Grammar" });
            result.LabelsForQuestionnaire.Should().NotContain("Removed Question Only");
        }

        [TestMethod]
        public async Task GetQuestionnaireAsync_ByCode_WithIncludeLabelsList_ReturnsDistinctLabelsAcrossQuestions()
        {
            var userId = ScriptData.Alice;
            var expected = await DbContext.Questionnaires.SingleAsync(q => q.QuestionnaireId == ScriptData.AlicePublicQuestionnaire);

            var repository = CreateRepository();

            var result = await repository.GetQuestionnaireAsync(userId, expected.QuestionnaireCode, calculateTime: true, includeLabelsList: true);

            result.Should().NotBeNull();
            // Same expectations as the by-id overload, including exclusion of the removed
            // question's "Removed Question Only" label.
            result!.LabelsForQuestionnaire.Should().BeEquivalentTo(new[] { "Conjugation", "Grammar" });
            result.LabelsForQuestionnaire.Should().NotContain("Removed Question Only");
        }

        [TestMethod]
        public async Task GetQuestionnaireAsync_WithIncludeLabelsListFalse_DoesNotPopulateLabels()
        {
            var userId = ScriptData.Alice;
            var questionnaireId = ScriptData.AlicePublicQuestionnaire;

            var repository = CreateRepository();

            var result = await repository.GetQuestionnaireAsync(userId, questionnaireId, calculateTime: true, includeLabelsList: false);

            result.Should().NotBeNull();
            result!.LabelsForQuestionnaire.Should().BeNull();
        }

        [TestMethod]
        public async Task GetQuestionnaireAsync_WithIncludeLabelsList_ForQuestionnaireWithoutLabels_ReturnsEmptyList()
        {
            var userId = ScriptData.Alice;
            // Questionnaire 5 "English irregular verbs" carries no seeded labels (see TestData.sql section 10).
            var questionnaireId = ScriptData.QuestionnaireId(5);

            var repository = CreateRepository();

            var result = await repository.GetQuestionnaireAsync(userId, questionnaireId, calculateTime: true, includeLabelsList: true);

            result.Should().NotBeNull();
            result!.LabelsForQuestionnaire.Should().NotBeNull().And.BeEmpty();
        }

        // ---------------------------------------------------------------- Questions counts

        // Labels of questionnaire 2 "Spanish: everyday verbs" (section 10 of the script): "Conjugation" on
        // codes 21-24 and 26, "Grammar" on codes 26-32, 34 and 35, so only code 26 carries both. "Grammar"
        // is also on questionnaire 4 (as "GRAMMAR"), which must never be counted for questionnaire 2.
        private static readonly int[] ConjugationCodes = [.. Enumerable.Range(21, 4), 26];
        private static readonly int[] GrammarCodes = [.. Enumerable.Range(26, 7), 34, 35];

        // "GRAMMAR" on questionnaire 4 "German: nouns and their articles" (alice's, public): codes 1, 26-32 and 34.
        private static readonly int[] GermanGrammarCodes = [1, .. Enumerable.Range(26, 7), 34];

        // Codes 25 and 50 of every questionnaire are removed.
        private static readonly int[] NonRemovedCodes = [.. Enumerable.Range(1, 50).Except([25, 50])];

        [TestMethod]
        public async Task GetQuestionsCountsAsync_NoLabels_CountsAllNonRemovedQuestions()
        {
            // carol has statuses on several questions of alice's public questionnaire 2: some new, some
            // with penalty points, and one (code 25) on a removed question that must not be counted.
            var userId = ScriptData.Carol;
            var expected = await ExpectedQuestionsCountsAsync(userId, 2, NonRemovedCodes);
            expected.CountsOfQuestions.Rechecked.Should().BePositive("the fixture should exercise the rechecked count");
            expected.CountsOfQuestions.New.Should().BeLessThan(expected.CountsOfQuestions.Total, "the fixture should exercise the new count");

            var withNull = await CountQuestionsOfQuestionnaireAsync(userId, ScriptData.AlicePublicQuestionnaire, labels: null, shouldBeAllLabelsInQuestion: true);
            var withEmpty = await CountQuestionsOfQuestionnaireAsync(userId, ScriptData.AlicePublicQuestionnaire, labels: [], shouldBeAllLabelsInQuestion: false);

            withNull.Should().BeEquivalentTo(expected);
            withEmpty.Should().BeEquivalentTo(expected);
        }

        [TestMethod]
        public async Task GetQuestionsCountsAsync_AllLabelsRequired_CountsQuestionsWithEveryLabel()
        {
            var userId = ScriptData.Carol;
            var expected = await ExpectedQuestionsCountsAsync(userId, 2, 26);

            var result = await CountQuestionsOfQuestionnaireAsync(userId, ScriptData.AlicePublicQuestionnaire,
                ["Conjugation", "Grammar"], shouldBeAllLabelsInQuestion: true);

            result.Should().BeEquivalentTo(expected);
            result.CountsOfQuestions.Total.Should().Be(1);
        }

        [TestMethod]
        public async Task GetQuestionsCountsAsync_AnyLabelEnough_CountsQuestionsWithAtLeastOneLabel()
        {
            var userId = ScriptData.Carol;
            var expected = await ExpectedQuestionsCountsAsync(userId, 2, [.. ConjugationCodes.Union(GrammarCodes)]);

            var result = await CountQuestionsOfQuestionnaireAsync(userId, ScriptData.AlicePublicQuestionnaire,
                ["Conjugation", "Grammar"], shouldBeAllLabelsInQuestion: false);

            result.Should().BeEquivalentTo(expected);
            result.CountsOfQuestions.Total.Should().Be(13);
            // carol's status on code 30 has penalty points.
            result.CountsOfQuestions.Rechecked.Should().BePositive();
        }

        [TestMethod]
        public async Task GetQuestionsCountsAsync_LabelsSpelledDifferently_MatchedByNormalizedName()
        {
            var userId = ScriptData.Alice;
            List<string> labels = ["  conjugation ", "GRAMMAR"];

            var all = await CountQuestionsOfQuestionnaireAsync(userId, ScriptData.AlicePublicQuestionnaire, labels, shouldBeAllLabelsInQuestion: true);
            var any = await CountQuestionsOfQuestionnaireAsync(userId, ScriptData.AlicePublicQuestionnaire, labels, shouldBeAllLabelsInQuestion: false);

            all.Should().BeEquivalentTo(await ExpectedQuestionsCountsAsync(userId, 2, 26));
            any.Should().BeEquivalentTo(await ExpectedQuestionsCountsAsync(userId, 2, [.. ConjugationCodes.Union(GrammarCodes)]));
        }

        [TestMethod]
        public async Task GetQuestionsCountsAsync_DuplicateLabels_CountedOnce()
        {
            // The same label twice must not raise the number of labels a question has to carry.
            var userId = ScriptData.Alice;

            var result = await CountQuestionsOfQuestionnaireAsync(userId, ScriptData.AlicePublicQuestionnaire,
                ["Grammar", "grammar "], shouldBeAllLabelsInQuestion: true);

            result.Should().BeEquivalentTo(await ExpectedQuestionsCountsAsync(userId, 2, GrammarCodes));
        }

        [TestMethod]
        public async Task GetQuestionsCountsAsync_UnknownLabel_NoQuestionHasAllButOthersStillMatchAny()
        {
            var userId = ScriptData.Alice;
            List<string> labels = ["Grammar", "No such label"];

            var all = await CountQuestionsOfQuestionnaireAsync(userId, ScriptData.AlicePublicQuestionnaire, labels, shouldBeAllLabelsInQuestion: true);
            var any = await CountQuestionsOfQuestionnaireAsync(userId, ScriptData.AlicePublicQuestionnaire, labels, shouldBeAllLabelsInQuestion: false);

            all.Should().BeEquivalentTo(new GetQuestionsCountsResult());
            any.Should().BeEquivalentTo(await ExpectedQuestionsCountsAsync(userId, 2, GrammarCodes));
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public async Task GetQuestionsCountsAsync_LabelOnlyOnRemovedQuestion_CountsNothing(bool shouldBeAllLabelsInQuestion)
        {
            // "Removed Question Only" is carried only by the removed question 50 of questionnaire 2.
            var result = await CountQuestionsOfQuestionnaireAsync(ScriptData.Alice, ScriptData.AlicePublicQuestionnaire,
                ["Removed Question Only"], shouldBeAllLabelsInQuestion);

            result.Should().BeEquivalentTo(new GetQuestionsCountsResult());
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public async Task GetQuestionsCountsAsync_LabelsAbsentWithoutLabels_CountsAllNonRemovedQuestions(bool shouldBeAllLabelsInQuestion)
        {
            var userId = ScriptData.Carol;

            var withNull = await CountQuestionsOfQuestionnaireAsync(userId, ScriptData.AlicePublicQuestionnaire,
                labels: null, shouldBeAllLabelsInQuestion, labelsShouldBeAbsent: true);
            var withEmpty = await CountQuestionsOfQuestionnaireAsync(userId, ScriptData.AlicePublicQuestionnaire,
                labels: [], shouldBeAllLabelsInQuestion, labelsShouldBeAbsent: true);

            var expected = await ExpectedQuestionsCountsAsync(userId, 2, NonRemovedCodes);
            withNull.Should().BeEquivalentTo(expected);
            withEmpty.Should().BeEquivalentTo(expected);
        }

        [TestMethod]
        public async Task GetQuestionsCountsAsync_LabelsAbsentAllLabels_LeavesOutOnlyQuestionsWithEveryLabel()
        {
            // Only code 26 carries both labels; the questions with just one of them are still counted.
            var userId = ScriptData.Carol;
            var expected = await ExpectedQuestionsCountsAsync(userId, 2, [.. NonRemovedCodes.Except([26])]);

            var result = await CountQuestionsOfQuestionnaireAsync(userId, ScriptData.AlicePublicQuestionnaire,
                ["Conjugation", "Grammar"], shouldBeAllLabelsInQuestion: true, labelsShouldBeAbsent: true);

            result.Should().BeEquivalentTo(expected);
            result.CountsOfQuestions.Total.Should().Be(47);
        }

        [TestMethod]
        public async Task GetQuestionsCountsAsync_LabelsAbsentAnyLabel_LeavesOutQuestionsWithAtLeastOneLabel()
        {
            var userId = ScriptData.Carol;
            var expected = await ExpectedQuestionsCountsAsync(userId, 2,
                [.. NonRemovedCodes.Except(ConjugationCodes.Union(GrammarCodes))]);

            var result = await CountQuestionsOfQuestionnaireAsync(userId, ScriptData.AlicePublicQuestionnaire,
                ["Conjugation", "Grammar"], shouldBeAllLabelsInQuestion: false, labelsShouldBeAbsent: true);

            result.Should().BeEquivalentTo(expected);
            result.CountsOfQuestions.Total.Should().Be(35);
        }

        [TestMethod]
        public async Task GetQuestionsCountsAsync_LabelsAbsentWithUnknownLabel_NoQuestionHasAllButOthersStillLeftOut()
        {
            var userId = ScriptData.Alice;
            List<string> labels = ["  grammar ", "No such label"];

            var all = await CountQuestionsOfQuestionnaireAsync(userId, ScriptData.AlicePublicQuestionnaire, labels,
                shouldBeAllLabelsInQuestion: true, labelsShouldBeAbsent: true);
            var any = await CountQuestionsOfQuestionnaireAsync(userId, ScriptData.AlicePublicQuestionnaire, labels,
                shouldBeAllLabelsInQuestion: false, labelsShouldBeAbsent: true);

            all.Should().BeEquivalentTo(await ExpectedQuestionsCountsAsync(userId, 2, NonRemovedCodes));
            any.Should().BeEquivalentTo(await ExpectedQuestionsCountsAsync(userId, 2, [.. NonRemovedCodes.Except(GrammarCodes)]));
        }

        [TestMethod]
        public async Task GetQuestionsCountsAsync_LabelsAbsentSeveralQuestionnaires_SumsQuestionsWithoutLabelsOfAll()
        {
            // "Grammar" is on questionnaires 2 and 4 but not on alice's private questionnaire 1, all of whose
            // non-removed questions are counted.
            var userId = ScriptData.Alice;
            var expected = await ExpectedQuestionsCountsOfQuestionsAsync(userId,
            [
                .. QuestionsIds(1, NonRemovedCodes),
                .. QuestionsIds(2, NonRemovedCodes.Except(GrammarCodes)),
                .. QuestionsIds(4, NonRemovedCodes.Except(GermanGrammarCodes))
            ]);
            var repository = CreateRepository();

            var result = await repository.GetQuestionsCountsAsync(userId, new GetQuestionsCountsRequest
            {
                QuestionnairesIds = [ScriptData.QuestionnaireId(4), ScriptData.AlicePublicQuestionnaire, ScriptData.AlicePrivateQuestionnaire],
                Labels = ["Grammar"],
                ShouldBeAllLabelsInQuestion = false,
                LabelsShouldBeAbsent = true
            });

            result.Should().BeEquivalentTo(expected);
            result.CountsOfQuestions.Total.Should().Be(3 * NonRemovedCodes.Length - 18);
        }

        [TestMethod]
        public async Task GetQuestionsCountsAsync_SeveralQuestionnairesNoLabels_SumsWhatGetQuestionnaireReports()
        {
            // carol has statuses on questionnaire 2, so the new and rechecked counts differ between the two.
            var userId = ScriptData.Carol;
            var expected = await ExpectedQuestionsCountsOfQuestionsAsync(userId,
                [.. QuestionsIds(2, NonRemovedCodes), .. QuestionsIds(4, NonRemovedCodes)]);
            var repository = CreateRepository();

            var result = await repository.GetQuestionsCountsAsync(userId, new GetQuestionsCountsRequest
            {
                QuestionnairesIds = [ScriptData.AlicePublicQuestionnaire, ScriptData.QuestionnaireId(4)]
            });
            var second = await repository.GetQuestionnaireAsync(userId, ScriptData.AlicePublicQuestionnaire, calculateTime: true, includeLabelsList: false);
            var fourth = await repository.GetQuestionnaireAsync(userId, ScriptData.QuestionnaireId(4), calculateTime: true, includeLabelsList: false);

            result.Should().BeEquivalentTo(expected);
            result.CountsOfQuestions.Total.Should().Be(second!.CountsOfQuestions!.Total + fourth!.CountsOfQuestions!.Total);
            result.CountsOfQuestions.New.Should().Be(second.CountsOfQuestions.New + fourth.CountsOfQuestions.New);
            result.CountsOfQuestions.Rechecked.Should().Be(second.CountsOfQuestions.Rechecked + fourth.CountsOfQuestions.Rechecked);
            result.TotalTrainingTimeSeconds.Should().Be(second.TotalTrainingTimeSeconds + fourth.TotalTrainingTimeSeconds);
        }

        [TestMethod]
        public async Task GetQuestionsCountsAsync_SeveralQuestionnairesWithLabels_SumsMatchingQuestionsOfAll()
        {
            // "Grammar" is on questionnaires 2 and 4 but not on alice's private questionnaire 1, which adds nothing.
            var userId = ScriptData.Alice;
            var expected = await ExpectedQuestionsCountsOfQuestionsAsync(userId,
                [.. QuestionsIds(4, GermanGrammarCodes), .. QuestionsIds(2, GrammarCodes)]);
            var repository = CreateRepository();

            var result = await repository.GetQuestionsCountsAsync(userId, new GetQuestionsCountsRequest
            {
                QuestionnairesIds = [ScriptData.QuestionnaireId(4), ScriptData.AlicePublicQuestionnaire, ScriptData.AlicePrivateQuestionnaire],
                Labels = ["Grammar"],
                ShouldBeAllLabelsInQuestion = false
            });

            result.Should().BeEquivalentTo(expected);
            result.CountsOfQuestions.Total.Should().Be(18);
        }

        [TestMethod]
        public async Task GetQuestionsCountsAsync_DuplicateQuestionnaires_CountedOnce()
        {
            var userId = ScriptData.Carol;
            var repository = CreateRepository();

            var result = await repository.GetQuestionsCountsAsync(userId, new GetQuestionsCountsRequest
            {
                QuestionnairesIds = [ScriptData.AlicePublicQuestionnaire, ScriptData.AlicePublicQuestionnaire],
                Labels = ["Conjugation"]
            });

            result.Should().BeEquivalentTo(await ExpectedQuestionsCountsAsync(userId, 2, ConjugationCodes));
        }

        [TestMethod]
        public async Task GetQuestionsCountsAsync_NoQuestionnaires_CountsNothing()
        {
            var repository = CreateRepository();

            var withNull = await repository.GetQuestionsCountsAsync(ScriptData.Alice,
                new GetQuestionsCountsRequest { QuestionnairesIds = null, Labels = ["Grammar"] });
            var withEmpty = await repository.GetQuestionsCountsAsync(ScriptData.Alice,
                new GetQuestionsCountsRequest { QuestionnairesIds = [], Labels = ["Grammar"] });

            withNull.Should().BeEquivalentTo(new GetQuestionsCountsResult());
            withEmpty.Should().BeEquivalentTo(new GetQuestionsCountsResult());
        }

        [TestMethod]
        public async Task GetQuestionsCountsAsync_OneForeignPrivate_ThrowsAccessDenied()
        {
            var repository = CreateRepository();

            var act = async () => await repository.GetQuestionsCountsAsync(ScriptData.Alice, new GetQuestionsCountsRequest
            {
                QuestionnairesIds = [ScriptData.AlicePublicQuestionnaire, ScriptData.BobPrivateQuestionnaire]
            });

            await act.Should().ThrowAsync<AccessDeniedForUserException>();
        }

        [TestMethod]
        public async Task GetQuestionsCountsAsync_OneRemovedOrMissing_ThrowsNotFound()
        {
            var repository = CreateRepository();

            var withRemoved = async () => await repository.GetQuestionsCountsAsync(ScriptData.Alice, new GetQuestionsCountsRequest
            {
                QuestionnairesIds = [ScriptData.AlicePublicQuestionnaire, ScriptData.AliceRemovedQuestionnaire]
            });
            var withMissing = async () => await repository.GetQuestionsCountsAsync(ScriptData.Alice, new GetQuestionsCountsRequest
            {
                QuestionnairesIds = [ScriptData.AlicePublicQuestionnaire, Guid.NewGuid()]
            });

            await withRemoved.Should().ThrowAsync<ObjectNotFoundException>();
            await withMissing.Should().ThrowAsync<ObjectNotFoundException>();
        }

        [TestMethod]
        [DataRow("")]
        [DataRow("   ")]
        public async Task GetQuestionsCountsAsync_EmptyLabel_ThrowsIncorrectLabels(string label)
        {
            var act = async () => await CountQuestionsOfQuestionnaireAsync(ScriptData.Alice, ScriptData.AlicePublicQuestionnaire, ["Grammar", label]);

            await act.Should().ThrowAsync<IncorrectLabelsException>();
        }

        [TestMethod]
        public async Task GetQuestionsCountsAsync_TooLongLabel_ThrowsIncorrectLabels()
        {
            var act = async () => await CountQuestionsOfQuestionnaireAsync(ScriptData.Alice, ScriptData.AlicePublicQuestionnaire,
                [new string('a', Api.Models.Utils.Restrictions.LabelNameMaxLength + 1)]);

            await act.Should().ThrowAsync<IncorrectLabelsException>();
        }

        [TestMethod]
        public async Task GetQuestionsCountsAsync_TooManyLabels_ThrowsIncorrectLabels()
        {
            var labels = Enumerable.Range(1, Api.Models.Utils.Restrictions.MaxCountOfLabelsForQuestionsFilter + 1)
                .Select(i => $"Label {i}")
                .ToList();

            var act = async () => await CountQuestionsOfQuestionnaireAsync(ScriptData.Alice, ScriptData.AlicePublicQuestionnaire, labels);

            await act.Should().ThrowAsync<IncorrectLabelsException>();
        }

        /// <summary>
        /// Calls GetQuestionsCountsAsync for a single questionnaire.
        /// </summary>
        private async Task<GetQuestionsCountsResult> CountQuestionsOfQuestionnaireAsync(Guid userId, Guid questionnaireId,
            List<string>? labels = null, bool shouldBeAllLabelsInQuestion = false, bool labelsShouldBeAbsent = false)
        {
            return await CreateRepository().GetQuestionsCountsAsync(userId, new GetQuestionsCountsRequest
            {
                QuestionnairesIds = [questionnaireId],
                Labels = labels,
                ShouldBeAllLabelsInQuestion = shouldBeAllLabelsInQuestion,
                LabelsShouldBeAbsent = labelsShouldBeAbsent
            });
        }

        private static IEnumerable<Guid> QuestionsIds(int questionnaireNumber, IEnumerable<int> codes) =>
            codes.Select(code => ScriptData.QuestionId(questionnaireNumber, code));

        /// <summary>
        /// The counts and total training time the repository should report for the given questions of a
        /// questionnaire, worked out here from the seeded rows rather than by the repository's query.
        /// </summary>
        private Task<GetQuestionsCountsResult> ExpectedQuestionsCountsAsync(Guid userId, int questionnaireNumber, params int[] codes) =>
            ExpectedQuestionsCountsOfQuestionsAsync(userId, [.. QuestionsIds(questionnaireNumber, codes)]);

        /// <summary>
        /// The counts and total training time the repository should report for the given questions, which may
        /// belong to several questionnaires, worked out here from the seeded rows rather than by the repository's query.
        /// </summary>
        private async Task<GetQuestionsCountsResult> ExpectedQuestionsCountsOfQuestionsAsync(Guid userId, List<Guid> questionsIds)
        {
            var userIdString = userId.ToAspNetUserIdString();

            var questions = await DbContext.Questions
                .Where(q => questionsIds.Contains(q.QuestionId))
                .ToListAsync();
            questions.Should().HaveCount(questionsIds.Count).And.OnlyContain(q => !q.ObjectIsRemoved);

            var statuses = await DbContext.QuestionsUsers
                .Where(qu => qu.UserId == userIdString && questionsIds.Contains(qu.QuestionId))
                .ToDictionaryAsync(qu => qu.QuestionId);

            return new GetQuestionsCountsResult
            {
                CountsOfQuestions = new QuestionsCounts
                {
                    Total = questions.Count,
                    New = questions.Count(q => !statuses.TryGetValue(q.QuestionId, out var status) || status.QuestionUserIsNew),
                    Rechecked = questions.Count(q => statuses.TryGetValue(q.QuestionId, out var status) && status.QuestionUserPenaltyPoints > 0)
                },
                TotalTrainingTimeSeconds = questions.Sum(q => (long)q.QuestionEstimatedTrainingTimeSeconds)
            };
        }

        [TestMethod]
        public async Task CreateQuestionnaireAsync_CreatesOwnedQuestionnaire()
        {
            var userId = ScriptData.Alice;
            var request = new UpdateQuestionnaireRequest
            {
                Name = "Brand new questionnaire",
                Availability = Availability.Public
            };

            var repository = CreateRepository();

            var result = await repository.CreateQuestionnaireAsync(userId, request);

            result.Name.Should().Be("Brand new questionnaire");
            result.Id.Should().NotBeNull();

            var saved = await FreshContext().Questionnaires.SingleAsync(q => q.QuestionnaireId == result.Id!.Value);
            saved.QuestionnaireName.Should().Be("Brand new questionnaire");
            saved.QuestionnaireAvailability.Should().Be(Availability.Public);
            saved.OwnerId.Should().Be(userId.ToAspNetUserIdString());
            saved.ObjectIsRemoved.Should().BeFalse();
        }

        [TestMethod]
        public async Task UpdateQuestionnaireAsync_ChangesNameAndAvailability()
        {
            var userId = ScriptData.Alice;
            var questionnaireId = ScriptData.AlicePublicQuestionnaire;

            var request = new UpdateQuestionnaireRequest
            {
                Id = questionnaireId,
                Name = "Renamed questionnaire",
                Availability = Availability.Private
            };

            var repository = CreateRepository();

            var result = await repository.UpdateQuestionnaireAsync(userId, request);

            result.Name.Should().Be("Renamed questionnaire");

            var saved = await FreshContext().Questionnaires.SingleAsync(q => q.QuestionnaireId == questionnaireId);
            saved.QuestionnaireName.Should().Be("Renamed questionnaire");
            saved.QuestionnaireAvailability.Should().Be(Availability.Private);
        }

        [TestMethod]
        public async Task DeleteQuestionnaireAsync_ById_SoftDeletesQuestionnaire()
        {
            var userId = ScriptData.Alice;
            var questionnaireId = ScriptData.AlicePublicQuestionnaire;

            var repository = CreateRepository();

            await repository.DeleteQuestionnaireAsync(userId, questionnaireId);

            var saved = await FreshContext().Questionnaires.SingleAsync(q => q.QuestionnaireId == questionnaireId);
            saved.ObjectIsRemoved.Should().BeTrue();
            saved.ObjectRemovalTimeUtc.Should().NotBeNull();
        }

        [TestMethod]
        public async Task DeleteQuestionnaireAsync_ByCode_SoftDeletesQuestionnaire()
        {
            var userId = ScriptData.Alice;
            var questionnaire = await DbContext.Questionnaires.SingleAsync(q => q.QuestionnaireId == ScriptData.AlicePrivateQuestionnaire);

            var repository = CreateRepository();

            await repository.DeleteQuestionnaireAsync(userId, questionnaire.QuestionnaireCode);

            var saved = await FreshContext().Questionnaires.SingleAsync(q => q.QuestionnaireId == questionnaire.QuestionnaireId);
            saved.ObjectIsRemoved.Should().BeTrue();
        }

        // ---------------------------------------------------------------- Questions

        [TestMethod]
        public async Task GetQuestionsAsync_ReturnsNonRemovedQuestionsWithStatuses()
        {
            var userId = ScriptData.Alice;
            var questionnaireId = ScriptData.AlicePublicQuestionnaire;

            var expectedLiveQuestionIds = await DbContext.Questions
                .Where(q => q.QuestionnaireId == questionnaireId && !q.ObjectIsRemoved)
                .Select(q => q.QuestionId)
                .ToListAsync();

            var repository = CreateRepository();

            var result = await repository.GetQuestionsAsync(userId, new GetQuestionsRequest
            {
                QuestionnaireId = questionnaireId,
                PageSize = 1000
            });

            // Exactly the non-removed questions, each once (the status join is filtered to the
            // requesting user, so a question is not repeated per foreign status).
            result.TotalCount.Should().Be(expectedLiveQuestionIds.Count);
            result.Items.Should().OnlyContain(q => q.QuestionnaireId == questionnaireId && !q.IsRemoved);
            result.Items.Select(q => q.Id!.Value).Should().BeEquivalentTo(expectedLiveQuestionIds);
            // Alice has statuses on some questions of this questionnaire.
            result.Items.Should().Contain(q => q.MyStatus != null);
        }

        [TestMethod]
        public async Task UpdateQuestionsAsync_CreatesQuestion()
        {
            var userId = ScriptData.Alice;
            var questionnaireId = ScriptData.AlicePublicQuestionnaire;

            var request = new UpdateQuestionsRequest
            {
                QuestionnaireId = questionnaireId,
                CreatedQuestions = new List<QuestionToUpdate>
                {
                    new()
                    {
                        Text = "A freshly created question?",
                        Type = QuestionType.Task,
                        IsEnabled = true,
                        EstimatedTrainingTimeSeconds = 45
                    }
                }
            };

            var repository = CreateRepository();

            await repository.UpdateQuestionsAsync(userId, request);

            var created = await FreshContext().Questions
                .SingleOrDefaultAsync(q => q.QuestionnaireId == questionnaireId && q.QuestionText == "A freshly created question?");
            created.Should().NotBeNull();
            created!.QuestionType.Should().Be(QuestionType.Task);
            created.QuestionEstimatedTrainingTimeSeconds.Should().Be(45);
            created.ObjectIsRemoved.Should().BeFalse();
        }

        [TestMethod]
        public async Task UpdateQuestionsAsync_DeletesQuestion()
        {
            var userId = ScriptData.Alice;
            var questionnaireId = ScriptData.AlicePublicQuestionnaire;
            // First non-removed question of the questionnaire (code 1).
            var questionId = ScriptData.QuestionId(2, 1);

            var request = new UpdateQuestionsRequest
            {
                QuestionnaireId = questionnaireId,
                DeletedQuestions = new List<QuestionIdentifier>
                {
                    new() { Id = questionId }
                }
            };

            var repository = CreateRepository();

            await repository.UpdateQuestionsAsync(userId, request);

            var deleted = await FreshContext().Questions.SingleAsync(q => q.QuestionId == questionId);
            deleted.ObjectIsRemoved.Should().BeTrue();
            deleted.ObjectRemovalTimeUtc.Should().NotBeNull();
        }

        [TestMethod]
        public async Task GetQuestionsAsync_ReturnsCorrectLabelsForQuestions()
        {
            var userId = ScriptData.Alice;
            // Questionnaire 2 "Spanish: everyday verbs" - see TestData.sql section 10 for its seeded labels.
            var questionnaireId = ScriptData.AlicePublicQuestionnaire;

            var repository = CreateRepository();

            var result = await repository.GetQuestionsAsync(userId, new GetQuestionsRequest
            {
                QuestionnaireId = questionnaireId,
                PageSize = 1000
            });

            // Question 26 carries both "Conjugation" and "Grammar".
            var multiLabelQuestion = result.Items.Single(q => q.Id == ScriptData.QuestionId(2, 26));
            multiLabelQuestion.Labels.Should().BeEquivalentTo(new[] { "Conjugation", "Grammar" });

            // Question 21 carries only "Conjugation".
            var singleLabelQuestion = result.Items.Single(q => q.Id == ScriptData.QuestionId(2, 21));
            singleLabelQuestion.Labels.Should().BeEquivalentTo(new[] { "Conjugation" });

            // Question 45 (a task, outside both seeded label groups) carries no labels.
            var unlabelledQuestion = result.Items.Single(q => q.Id == ScriptData.QuestionId(2, 45));
            unlabelledQuestion.Labels.Should().BeEmpty();
        }

        [TestMethod]
        public async Task UpdateQuestionsAsync_ManagesQuestionLabels_AcrossCreateUpdateAndDelete()
        {
            var userId = ScriptData.Alice;
            // Questionnaire 2 "Spanish: everyday verbs" already has a shared "Grammar" and a shared
            // "Vocabulary" normalized label elsewhere in the seed data (see TestData.sql section 10).
            var questionnaireId = ScriptData.AlicePublicQuestionnaire;

            var repository = CreateRepository();

            // Arrange: two questions to later be updated and deleted, each with a label used nowhere
            // else in the seed data.
            var setupRequest = new UpdateQuestionsRequest
            {
                QuestionnaireId = questionnaireId,
                CreatedQuestions = new List<QuestionToUpdate>
                {
                    new()
                    {
                        Text = "Setup question - will later be updated",
                        Type = QuestionType.Task,
                        IsEnabled = true,
                        EstimatedTrainingTimeSeconds = 30,
                        Labels = new[] { "Legacy Label" }
                    },
                    new()
                    {
                        Text = "Setup question - will later be deleted",
                        Type = QuestionType.Task,
                        IsEnabled = true,
                        EstimatedTrainingTimeSeconds = 30,
                        Labels = new[] { "Doomed Label" }
                    }
                }
            };

            await repository.UpdateQuestionsAsync(userId, setupRequest);

            var questionToUpdateId = await FreshContext().Questions
                .Where(q => q.QuestionnaireId == questionnaireId && q.QuestionText == "Setup question - will later be updated")
                .Select(q => q.QuestionId)
                .SingleAsync();

            var questionToDeleteId = await FreshContext().Questions
                .Where(q => q.QuestionnaireId == questionnaireId && q.QuestionText == "Setup question - will later be deleted")
                .Select(q => q.QuestionId)
                .SingleAsync();

            // Act: in a single request, create a question with a brand-new label and a label that
            // already exists ("Grammar"), update the first setup question by dropping its only label
            // and adding an already-existing shared one ("Vocabulary"), and delete the second setup
            // question outright.
            var mainRequest = new UpdateQuestionsRequest
            {
                QuestionnaireId = questionnaireId,
                CreatedQuestions = new List<QuestionToUpdate>
                {
                    new()
                    {
                        Text = "Brand new question with mixed labels",
                        Type = QuestionType.Task,
                        IsEnabled = true,
                        EstimatedTrainingTimeSeconds = 30,
                        Labels = new[] { "Brand New Label", "Grammar" }
                    }
                },
                UpdatedQuestions = new List<QuestionToUpdate>
                {
                    new()
                    {
                        Id = questionToUpdateId,
                        Text = "Setup question - will later be updated",
                        Type = QuestionType.Task,
                        IsEnabled = true,
                        EstimatedTrainingTimeSeconds = 30,
                        Labels = new[] { "Vocabulary" }
                    }
                },
                DeletedQuestions = new List<QuestionIdentifier>
                {
                    new() { Id = questionToDeleteId }
                }
            };

            await repository.UpdateQuestionsAsync(userId, mainRequest);

            var db = FreshContext();

            var grammarNormalizedLabelId = await db.NormalizedLabels
                .Where(nl => nl.NormalizedLabelName == "GRAMMAR")
                .Select(nl => nl.NormalizedLabelId)
                .SingleAsync();

            // Created question: a new NormalizedLabel row for the brand-new label, and the existing
            // "GRAMMAR" NormalizedLabel reused (not duplicated) for the pre-existing one.
            var createdQuestion = await db.Questions.Include(q => q.LabelsForQuestion)
                .SingleAsync(q => q.QuestionnaireId == questionnaireId && q.QuestionText == "Brand new question with mixed labels");
            createdQuestion.LabelsForQuestion.Select(l => l.QuestionLabelName).Should().BeEquivalentTo(new[] { "Brand New Label", "Grammar" });
            createdQuestion.LabelsForQuestion.Single(l => l.QuestionLabelName == "Grammar").NormalizedLabelId.Should().Be(grammarNormalizedLabelId);

            var brandNewNormalizedLabel = await db.NormalizedLabels.SingleOrDefaultAsync(nl => nl.NormalizedLabelName == "BRAND NEW LABEL");
            brandNewNormalizedLabel.Should().NotBeNull();
            createdQuestion.LabelsForQuestion.Single(l => l.QuestionLabelName == "Brand New Label").NormalizedLabelId.Should().Be(brandNewNormalizedLabel!.NormalizedLabelId);

            // Updated question: only the newly requested label is present - no leftover "Legacy Label"
            // row, and no duplicate row for the added "Vocabulary" label.
            var updatedQuestion = await db.Questions.Include(q => q.LabelsForQuestion)
                .SingleAsync(q => q.QuestionId == questionToUpdateId);
            updatedQuestion.LabelsForQuestion.Should().ContainSingle();
            updatedQuestion.LabelsForQuestion.Single().QuestionLabelName.Should().Be("Vocabulary");

            // Deleted question: soft-deleted, and its nnQuestionLabel row is gone.
            var deletedQuestion = await db.Questions.SingleAsync(q => q.QuestionId == questionToDeleteId);
            deletedQuestion.ObjectIsRemoved.Should().BeTrue();
            deletedQuestion.ObjectRemovalTimeUtc.Should().NotBeNull();
            (await db.QuestionsLabels.AnyAsync(l => l.QuestionId == questionToDeleteId)).Should().BeFalse();

            // rNormalizedLabel is never cleaned up, even once a label's last nnQuestionLabel row is
            // gone - "Legacy Label" and "Doomed Label" both still exist, unreferenced.
            (await db.NormalizedLabels.AnyAsync(nl => nl.NormalizedLabelName == "LEGACY LABEL")).Should().BeTrue();
            (await db.NormalizedLabels.AnyAsync(nl => nl.NormalizedLabelName == "DOOMED LABEL")).Should().BeTrue();

            // Normalized labels still referenced elsewhere are reused, not duplicated.
            (await db.NormalizedLabels.CountAsync(nl => nl.NormalizedLabelName == "GRAMMAR")).Should().Be(1);
            (await db.NormalizedLabels.CountAsync(nl => nl.NormalizedLabelName == "VOCABULARY")).Should().Be(1);
        }

        [TestMethod]
        public async Task UpdateUserQuestionStatusAsync_InsertsStatusForQuestionWithoutOne()
        {
            var userId = ScriptData.Alice;
            var userIdString = userId.ToAspNetUserIdString();
            var questionId = ScriptData.QuestionId(2, 1); // no status for alice yet

            var request = new UpdateUserQuestionStatusesRequest
            {
                Items = new List<UserQuestionStatus>
                {
                    new() { QuestionId = questionId, IsNew = false, Rating = 33, PenaltyPoints = 1 }
                }
            };

            var repository = CreateRepository();

            await repository.UpdateUserQuestionStatusAsync(userId, request);

            var saved = await FreshContext().QuestionsUsers
                .SingleAsync(qu => qu.UserId == userIdString && qu.QuestionId == questionId);
            saved.QuestionUserRating.Should().Be(33);
            saved.QuestionUserIsNew.Should().BeFalse();
            saved.QuestionUserPenaltyPoints.Should().Be(1);
        }

        // ---------------------------------------------------------------- Trainings

        [TestMethod]
        public async Task GetTrainingsForUserAsync_ReturnsOwnNonRemovedTrainings()
        {
            var userId = ScriptData.Alice;
            var userIdString = userId.ToAspNetUserIdString();

            var expected = await DbContext.Trainings
                .Where(t => !t.ObjectIsRemoved && t.OwnerId == userIdString)
                .OrderByDescending(t => t.TrainingLastTimeUtc)
                .Select(t => t.TrainingId)
                .ToListAsync();

            var repository = CreateRepository();

            var result = await repository.GetTrainingsForUserAsync(userId, new GetCollectionRequest());

            result.TotalCount.Should().Be(expected.Count);
            result.Items.Select(t => t.Id!.Value).Should().ContainInOrder(expected);
        }

        [TestMethod]
        public async Task GetTrainingAsync_ReturnsTrainingWithQuestionnaires()
        {
            var userId = ScriptData.Alice;
            var trainingId = ScriptData.AliceTraining;

            var expected = await DbContext.Trainings.SingleAsync(t => t.TrainingId == trainingId);
            var expectedQuestionnaireCount = await DbContext.TrainingsQuestionnaires
                .CountAsync(tq => tq.TrainingId == trainingId);

            var repository = CreateRepository();

            var result = await repository.GetTrainingAsync(userId, trainingId, calculateTime: true);

            result.Id.Should().Be(trainingId);
            result.Name.Should().Be(expected.TrainingName);
            result.LengthType.Should().Be(expected.TrainingLengthType);
            result.Questionnaires.Should().HaveCount(expectedQuestionnaireCount);
            result.Labels.Should().BeEquivalentTo("Composer", "Musical Form");
            result.ShouldBeAllLabelsInQuestion.Should().BeTrue();
            result.LabelsShouldBeAbsent.Should().BeFalse();
        }

        [TestMethod]
        public async Task GetTrainingAsync_LabelsShouldBeAbsent_ReturnsFlag()
        {
            var repository = CreateRepository();

            var result = await repository.GetTrainingAsync(ScriptData.Alice, ScriptData.AliceSecondTraining, calculateTime: true);

            result.Labels.Should().BeEquivalentTo("Formula", "Command");
            result.ShouldBeAllLabelsInQuestion.Should().BeFalse();
            result.LabelsShouldBeAbsent.Should().BeTrue();
        }

        [TestMethod]
        public async Task GetTrainingAsync_ForeignTraining_ThrowsAccessDenied()
        {
            // Training 2 belongs to bob.
            var repository = CreateRepository();

            var act = async () => await repository.GetTrainingAsync(ScriptData.Alice, ScriptData.TrainingId(2), calculateTime: true);

            await act.Should().ThrowAsync<AccessDeniedForUserException>();
        }

        [TestMethod]
        public async Task CreateTrainingAsync_CreatesTrainingWithQuestionnaire()
        {
            var userId = ScriptData.Alice;
            var request = new UpdateTrainingRequest
            {
                Name = "New training",
                LengthType = TrainingLengthType.QuestionsCount,
                QuestionsCount = 10,
                TimeMinutes = 0,
                NewQuestionsFraction = 0.2m,
                PenaltyQuestionsFraction = 0.1m,
                QuestionnairesIds = new List<Guid> { ScriptData.AlicePublicQuestionnaire }
            };

            var repository = CreateRepository();

            var result = await repository.CreateTrainingAsync(userId, request);

            result.Name.Should().Be("New training");
            result.Id.Should().NotBeNull();
            result.Labels.Should().BeEmpty();
            result.ShouldBeAllLabelsInQuestion.Should().BeFalse();
            result.LabelsShouldBeAbsent.Should().BeFalse();

            var saved = await FreshContext().Trainings.SingleAsync(t => t.TrainingId == result.Id!.Value);
            saved.OwnerId.Should().Be(userId.ToAspNetUserIdString());
            saved.TrainingQuestionsCount.Should().Be(10);
            saved.TrainingShouldBeAllLabelsInQuestion.Should().BeFalse();
            saved.TrainingLabelsShouldBeAbsent.Should().BeFalse();

            var link = await FreshContext().TrainingsQuestionnaires
                .SingleOrDefaultAsync(tq => tq.TrainingId == result.Id!.Value && tq.QuestionnaireId == ScriptData.AlicePublicQuestionnaire);
            link.Should().NotBeNull();
        }

        [TestMethod]
        public async Task UpdateTrainingAsync_ChangesNameAndLength()
        {
            var userId = ScriptData.Alice;
            var trainingId = ScriptData.AliceTraining;

            var request = new UpdateTrainingRequest
            {
                Id = trainingId,
                Name = "Renamed training",
                TimeMinutes = 123
            };

            var repository = CreateRepository();

            var result = await repository.UpdateTrainingAsync(userId, request);

            result.Name.Should().Be("Renamed training");

            // Labels and the flags are not in the request, so they stay as they were.
            result.Labels.Should().BeEquivalentTo("Composer", "Musical Form");
            result.ShouldBeAllLabelsInQuestion.Should().BeTrue();
            result.LabelsShouldBeAbsent.Should().BeFalse();

            var saved = await FreshContext().Trainings.SingleAsync(t => t.TrainingId == trainingId);
            saved.TrainingName.Should().Be("Renamed training");
            saved.TrainingTimeMinutes.Should().Be(123);
            saved.TrainingShouldBeAllLabelsInQuestion.Should().BeTrue();
            saved.TrainingLabelsShouldBeAbsent.Should().BeFalse();
            (await FreshContext().TrainingsLabels.CountAsync(tl => tl.TrainingId == trainingId)).Should().Be(2);
        }

        [TestMethod]
        public async Task DeleteTrainingAsync_SoftDeletesTraining()
        {
            var userId = ScriptData.Alice;
            var trainingId = ScriptData.AliceTraining;

            var repository = CreateRepository();

            await repository.DeleteTrainingAsync(userId, trainingId);

            var saved = await FreshContext().Trainings.SingleAsync(t => t.TrainingId == trainingId);
            saved.ObjectIsRemoved.Should().BeTrue();
            saved.ObjectRemovalTimeUtc.Should().NotBeNull();
        }

        // ---------------------------------------------------------------- Training labels

        [TestMethod]
        public async Task GetTrainingsForUserAsync_ReturnsLabelsAndFlagOfEveryTraining()
        {
            var repository = CreateRepository();

            var aliceResult = await repository.GetTrainingsForUserAsync(ScriptData.Alice, new GetCollectionRequest());

            var aliceTraining = aliceResult.Items.Single(t => t.Id == ScriptData.AliceTraining);
            aliceTraining.Labels.Should().BeEquivalentTo("Composer", "Musical Form");
            aliceTraining.ShouldBeAllLabelsInQuestion.Should().BeTrue();
            aliceTraining.LabelsShouldBeAbsent.Should().BeFalse();

            var aliceSecondTraining = aliceResult.Items.Single(t => t.Id == ScriptData.AliceSecondTraining);
            aliceSecondTraining.Labels.Should().BeEquivalentTo("Formula", "Command");
            aliceSecondTraining.ShouldBeAllLabelsInQuestion.Should().BeFalse();
            aliceSecondTraining.LabelsShouldBeAbsent.Should().BeTrue();

            // Erin's training 11 has both flags set; her training 5 has no labels.
            var erinResult = await repository.GetTrainingsForUserAsync(ScriptData.Erin, new GetCollectionRequest());

            var erinTraining = erinResult.Items.Single(t => t.Id == ScriptData.TrainingId(11));
            erinTraining.Labels.Should().BeEquivalentTo("Reference", "Command");
            erinTraining.ShouldBeAllLabelsInQuestion.Should().BeTrue();
            erinTraining.LabelsShouldBeAbsent.Should().BeTrue();

            // Frank's trainings 6 and 12 have no labels.
            var frankResult = await repository.GetTrainingsForUserAsync(ScriptData.Frank, new GetCollectionRequest());

            frankResult.Items.Should().HaveCount(2);
            frankResult.Items.Should().AllSatisfy(t =>
            {
                t.Labels.Should().BeEmpty();
                t.ShouldBeAllLabelsInQuestion.Should().BeFalse();
                t.LabelsShouldBeAbsent.Should().BeFalse();
            });
        }

        [TestMethod]
        public async Task CreateTrainingAsync_WithLabelsOfQuestionnaires_SavesDistinctLabelsAndFlag()
        {
            var userId = ScriptData.Alice;
            var request = CreateTrainingRequest(
                [ScriptData.AlicePrivateQuestionnaire, ScriptData.AlicePublicQuestionnaire],
                // "Vocabulary" is used in questionnaire 1, "Grammar" in questionnaire 2; the third one duplicates the second.
                ["vocabulary", "Grammar", " GRAMMAR "]);
            request.ShouldBeAllLabelsInQuestion = true;

            var repository = CreateRepository();

            var result = await repository.CreateTrainingAsync(userId, request);

            result.Labels.Should().BeEquivalentTo("vocabulary", "Grammar");
            result.ShouldBeAllLabelsInQuestion.Should().BeTrue();

            var saved = await FreshContext().Trainings
                .Include(t => t.LabelsForTraining)
                .SingleAsync(t => t.TrainingId == result.Id!.Value);
            saved.TrainingShouldBeAllLabelsInQuestion.Should().BeTrue();
            saved.LabelsForTraining.Select(tl => (tl.NormalizedLabelId, tl.TrainingLabelName)).Should().BeEquivalentTo(
            [
                (ScriptData.NormalizedLabelId(1), "vocabulary"),
                (ScriptData.NormalizedLabelId(2), "Grammar")
            ]);
        }

        [TestMethod]
        [DataRow("Composer", DisplayName = "Existing label of another questionnaire")]
        [DataRow("No such label", DisplayName = "Label missing from the labels table")]
        // Normalized label 18 is REMOVED ONLY (spelled "Removed Question Only" on the question), used only by
        // questionnaire 2's removed question 50.
        [DataRow("Removed Only", DisplayName = "Label of a removed question only")]
        public async Task CreateTrainingAsync_LabelNotUsedByQuestionnaires_ThrowsIncorrectLabelsAndSavesNothing(string incorrectLabel)
        {
            var userId = ScriptData.Alice;
            var userIdString = userId.ToAspNetUserIdString();
            var trainingsCountBefore = await DbContext.Trainings.CountAsync(t => t.OwnerId == userIdString);

            var request = CreateTrainingRequest(
                [ScriptData.AlicePrivateQuestionnaire, ScriptData.AlicePublicQuestionnaire],
                ["Vocabulary", incorrectLabel]);

            var repository = CreateRepository();

            var act = async () => await repository.CreateTrainingAsync(userId, request);

            (await act.Should().ThrowAsync<IncorrectLabelsException>())
                .Which.Message.Should().Contain($"'{incorrectLabel}'").And.NotContain("'Vocabulary'");

            (await FreshContext().Trainings.CountAsync(t => t.OwnerId == userIdString)).Should().Be(trainingsCountBefore);
        }

        [TestMethod]
        public async Task CreateTrainingAsync_LabelsShouldBeAbsent_SavesFlag()
        {
            var request = CreateTrainingRequest([ScriptData.AlicePublicQuestionnaire], ["Grammar"]);
            request.LabelsShouldBeAbsent = true;

            var repository = CreateRepository();

            var result = await repository.CreateTrainingAsync(ScriptData.Alice, request);

            result.Labels.Should().BeEquivalentTo("Grammar");
            result.ShouldBeAllLabelsInQuestion.Should().BeFalse();
            result.LabelsShouldBeAbsent.Should().BeTrue();

            var saved = await FreshContext().Trainings.SingleAsync(t => t.TrainingId == result.Id!.Value);
            saved.TrainingShouldBeAllLabelsInQuestion.Should().BeFalse();
            saved.TrainingLabelsShouldBeAbsent.Should().BeTrue();
        }

        [TestMethod]
        public async Task CreateTrainingAsync_LabelsWithoutQuestionnaires_ThrowsIncorrectLabels()
        {
            var request = CreateTrainingRequest(null, ["Vocabulary"]);

            var repository = CreateRepository();

            var act = async () => await repository.CreateTrainingAsync(ScriptData.Alice, request);

            await act.Should().ThrowAsync<IncorrectLabelsException>();
        }

        [TestMethod]
        [DataRow("")]
        [DataRow("   ")]
        public async Task CreateTrainingAsync_BlankLabel_ThrowsIncorrectLabels(string blankLabel)
        {
            var request = CreateTrainingRequest([ScriptData.AlicePrivateQuestionnaire], ["Vocabulary", blankLabel]);

            var repository = CreateRepository();

            var act = async () => await repository.CreateTrainingAsync(ScriptData.Alice, request);

            await act.Should().ThrowAsync<IncorrectLabelsException>();
        }

        [TestMethod]
        public async Task CreateTrainingAsync_TooLongLabel_ThrowsIncorrectLabels()
        {
            var request = CreateTrainingRequest(
                [ScriptData.AlicePrivateQuestionnaire],
                [new string('a', Api.Models.Utils.Restrictions.LabelNameMaxLength + 1)]);

            var repository = CreateRepository();

            var act = async () => await repository.CreateTrainingAsync(ScriptData.Alice, request);

            await act.Should().ThrowAsync<IncorrectLabelsException>();
        }

        [TestMethod]
        public async Task UpdateTrainingAsync_WithLabels_ReplacesLabelsCheckedAgainstCurrentQuestionnaires()
        {
            // Training 7: questionnaires 37, 23 ("Formula", "Calculus") and 9 ("Reference", "Command", "Workflow");
            // labels "Formula" + "Command"; OR flag.
            var trainingId = ScriptData.AliceSecondTraining;
            var formulaRowId = await DbContext.TrainingsLabels
                .Where(tl => tl.TrainingId == trainingId && tl.NormalizedLabelId == ScriptData.NormalizedLabelId(12))
                .Select(tl => tl.TrainingLabelId)
                .SingleAsync();

            var request = new UpdateTrainingRequest
            {
                Id = trainingId,
                Labels = ["formula", "Workflow", "Calculus"],
                ShouldBeAllLabelsInQuestion = true
            };

            var repository = CreateRepository();

            var result = await repository.UpdateTrainingAsync(ScriptData.Alice, request);

            result.Labels.Should().BeEquivalentTo("formula", "Workflow", "Calculus");
            result.ShouldBeAllLabelsInQuestion.Should().BeTrue();

            var saved = await FreshContext().Trainings
                .Include(t => t.LabelsForTraining)
                .SingleAsync(t => t.TrainingId == trainingId);
            saved.TrainingShouldBeAllLabelsInQuestion.Should().BeTrue();
            saved.LabelsForTraining.Select(tl => (tl.NormalizedLabelId, tl.TrainingLabelName)).Should().BeEquivalentTo(
            [
                (ScriptData.NormalizedLabelId(12), "formula"),
                (ScriptData.NormalizedLabelId(8), "Workflow"),
                (ScriptData.NormalizedLabelId(13), "Calculus")
            ]);

            // The label that stays keeps its row and only takes the new spelling.
            saved.LabelsForTraining.Single(tl => tl.NormalizedLabelId == ScriptData.NormalizedLabelId(12))
                .TrainingLabelId.Should().Be(formulaRowId);
        }

        [TestMethod]
        public async Task UpdateTrainingAsync_WithQuestionnairesAndLabels_ChecksLabelsAgainstRequestedQuestionnaires()
        {
            // Training 1 has questionnaires 34, 27, 13; "Workflow" is used only in questionnaire 9.
            var trainingId = ScriptData.AliceTraining;

            var request = new UpdateTrainingRequest
            {
                Id = trainingId,
                QuestionnairesIds = [ScriptData.BobPublicQuestionnaire],
                Labels = ["Workflow"]
            };

            var repository = CreateRepository();

            var result = await repository.UpdateTrainingAsync(ScriptData.Alice, request);

            result.Labels.Should().BeEquivalentTo("Workflow");

            var savedLabels = await FreshContext().TrainingsLabels.Where(tl => tl.TrainingId == trainingId).ToListAsync();
            savedLabels.Should().ContainSingle().Which.NormalizedLabelId.Should().Be(ScriptData.NormalizedLabelId(8));

            var savedQuestionnaires = await FreshContext().TrainingsQuestionnaires
                .Where(tq => tq.TrainingId == trainingId)
                .Select(tq => tq.QuestionnaireId)
                .ToListAsync();
            savedQuestionnaires.Should().BeEquivalentTo([ScriptData.BobPublicQuestionnaire]);
        }

        [TestMethod]
        public async Task UpdateTrainingAsync_LabelNotUsedByRequestedQuestionnaires_ThrowsIncorrectLabelsAndKeepsTraining()
        {
            // Training 7 keeps only questionnaire 23, which has "Formula" but not "Command" (questionnaire 9).
            var trainingId = ScriptData.AliceSecondTraining;

            var request = new UpdateTrainingRequest
            {
                Id = trainingId,
                Name = "Should not be saved",
                QuestionnairesIds = [ScriptData.QuestionnaireId(23)],
                Labels = ["Formula", "Command"],
                ShouldBeAllLabelsInQuestion = true
            };

            var repository = CreateRepository();

            var act = async () => await repository.UpdateTrainingAsync(ScriptData.Alice, request);

            (await act.Should().ThrowAsync<IncorrectLabelsException>())
                .Which.Message.Should().Contain("'Command'").And.NotContain("'Formula'");

            var saved = await FreshContext().Trainings
                .Include(t => t.LabelsForTraining)
                .Include(t => t.QuestionnairesForTraining)
                .SingleAsync(t => t.TrainingId == trainingId);
            saved.TrainingName.Should().NotBe("Should not be saved");
            saved.TrainingShouldBeAllLabelsInQuestion.Should().BeFalse();
            saved.QuestionnairesForTraining.Should().HaveCount(3);
            saved.LabelsForTraining.Select(tl => tl.NormalizedLabelId).Should().BeEquivalentTo(
                [ScriptData.NormalizedLabelId(12), ScriptData.NormalizedLabelId(7)]);
        }

        [TestMethod]
        public async Task UpdateTrainingAsync_EmptyLabels_RemovesAllLabels()
        {
            var trainingId = ScriptData.AliceTraining;

            var request = new UpdateTrainingRequest
            {
                Id = trainingId,
                Labels = []
            };

            var repository = CreateRepository();

            var result = await repository.UpdateTrainingAsync(ScriptData.Alice, request);

            result.Labels.Should().BeEmpty();
            result.ShouldBeAllLabelsInQuestion.Should().BeTrue();

            (await FreshContext().TrainingsLabels.AnyAsync(tl => tl.TrainingId == trainingId)).Should().BeFalse();
        }

        [TestMethod]
        [DataRow(1, true, DisplayName = "Training 1: labels should be present -> absent")]
        [DataRow(7, false, DisplayName = "Training 7: labels should be absent -> present")]
        public async Task UpdateTrainingAsync_LabelsShouldBeAbsent_ChangesOnlyTheFlag(int trainingNumber, bool labelsShouldBeAbsent)
        {
            var trainingId = ScriptData.TrainingId(trainingNumber);
            var before = await DbContext.Trainings
                .Include(t => t.LabelsForTraining)
                .AsNoTracking()
                .SingleAsync(t => t.TrainingId == trainingId);
            before.TrainingLabelsShouldBeAbsent.Should().Be(!labelsShouldBeAbsent, "the fixture should start from the other value");

            var request = new UpdateTrainingRequest
            {
                Id = trainingId,
                LabelsShouldBeAbsent = labelsShouldBeAbsent
            };

            var repository = CreateRepository();

            var result = await repository.UpdateTrainingAsync(ScriptData.Alice, request);

            result.LabelsShouldBeAbsent.Should().Be(labelsShouldBeAbsent);
            result.ShouldBeAllLabelsInQuestion.Should().Be(before.TrainingShouldBeAllLabelsInQuestion);
            result.Labels.Should().BeEquivalentTo(before.LabelsForTraining.Select(tl => tl.TrainingLabelName));

            var saved = await FreshContext().Trainings
                .Include(t => t.LabelsForTraining)
                .SingleAsync(t => t.TrainingId == trainingId);
            saved.TrainingLabelsShouldBeAbsent.Should().Be(labelsShouldBeAbsent);
            saved.TrainingShouldBeAllLabelsInQuestion.Should().Be(before.TrainingShouldBeAllLabelsInQuestion);
            saved.TrainingName.Should().Be(before.TrainingName);
            saved.LabelsForTraining.Select(tl => tl.TrainingLabelId).Should().BeEquivalentTo(
                before.LabelsForTraining.Select(tl => tl.TrainingLabelId));
        }

        [TestMethod]
        public async Task UpdateTrainingAsync_WithoutLabelsShouldBeAbsent_KeepsIt()
        {
            // Training 7 has the flag set.
            var trainingId = ScriptData.AliceSecondTraining;

            var request = new UpdateTrainingRequest
            {
                Id = trainingId,
                Name = "Renamed training",
                ShouldBeAllLabelsInQuestion = true
            };

            var repository = CreateRepository();

            var result = await repository.UpdateTrainingAsync(ScriptData.Alice, request);

            result.LabelsShouldBeAbsent.Should().BeTrue();
            result.ShouldBeAllLabelsInQuestion.Should().BeTrue();

            var saved = await FreshContext().Trainings.SingleAsync(t => t.TrainingId == trainingId);
            saved.TrainingLabelsShouldBeAbsent.Should().BeTrue();
            saved.TrainingShouldBeAllLabelsInQuestion.Should().BeTrue();
        }

        private static UpdateTrainingRequest CreateTrainingRequest(List<Guid>? questionnairesIds, List<string>? labels) => new()
        {
            Name = "Training with labels",
            LengthType = TrainingLengthType.QuestionsCount,
            QuestionsCount = 10,
            TimeMinutes = 0,
            NewQuestionsFraction = 0.2m,
            PenaltyQuestionsFraction = 0.1m,
            QuestionnairesIds = questionnairesIds,
            Labels = labels
        };
    }
}
