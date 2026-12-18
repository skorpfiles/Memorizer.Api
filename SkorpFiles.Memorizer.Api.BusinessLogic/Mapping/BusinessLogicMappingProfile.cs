using AutoMapper;
using SkorpFiles.Memorizer.Api.Models;
using System.Text.Json;

namespace SkorpFiles.Memorizer.Api.BusinessLogic.Mapping
{
    public class BusinessLogicMappingProfile: Profile
    {
        public BusinessLogicMappingProfile()
        {
            CreateMap<GetQuestionsForTrainingResult, ExistingQuestion>()
                .ForMember(dest => dest.Text, opts => opts.MapFrom(src => src.QuestionText))
                .ForMember(dest => dest.TextIsMarkdown, opts => opts.MapFrom(src => src.QuestionTextIsMarkdown))
                .ForMember(dest => dest.Type, opts => opts.MapFrom(src => src.QuestionType))
                .ForMember(dest => dest.UntypedAnswer, opts => opts.MapFrom(src => src.QuestionUntypedAnswer))
                .ForMember(dest => dest.UntypedAnswerIsMarkdown, opts => opts.MapFrom(src => src.QuestionUntypedAnswerIsMarkdown))
                .ForMember(dest => dest.IsEnabled, opts => opts.MapFrom(src => src.QuestionIsEnabled))
                .ForMember(dest => dest.Reference, opts => opts.MapFrom(src => src.QuestionReference))
                .ForMember(dest => dest.EstimatedTrainingTimeSeconds, opts => opts.MapFrom(src => src.QuestionEstimatedTrainingTimeSeconds))
                .ForMember(dest => dest.TypedAnswers, opts => opts.MapFrom((src, dest, destMember, context) =>
                {
                    if (src?.TypedAnswersJson == null)
                        return null;
                    return context.Mapper.Map<List<TypedAnswer>>(JsonSerializer.Deserialize<List<DataAccess.Models.TypedAnswer>>(src.TypedAnswersJson));
                }))
                .ForMember(dest => dest.Questionnaire, opts => opts.MapFrom(src => new Questionnaire
                {
                    Id = src.QuestionnaireId,
                    Name = src.QuestionnaireName
                }))
                .ForMember(dest => dest.MyStatus, opts => opts.MapFrom(src =>
                    src.QuestionUserIsNew == null || src.QuestionUserRating == null ||
                    src.QuestionUserPenaltyPoints == null ? null :
                    new UserQuestionStatus
                    {
                        IsNew = src.QuestionUserIsNew.Value,
                        Rating = src.QuestionUserRating.Value,
                        PenaltyPoints = src.QuestionUserPenaltyPoints.Value,
                        IsLearned = src.QuestionUserLearned ?? false,
                        AverageTrainingTimeSeconds = src.QuestionActualTrainingTimeSeconds
                    })
                );
        }
    }
}
