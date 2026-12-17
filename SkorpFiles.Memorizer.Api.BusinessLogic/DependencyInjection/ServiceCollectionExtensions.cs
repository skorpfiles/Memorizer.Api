using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SkorpFiles.Memorizer.Api.Models.Interfaces.BusinessLogic;

namespace SkorpFiles.Memorizer.Api.BusinessLogic.DependencyInjection
{
    public static class ServiceCollectionExtensions
    {
        public static IServiceCollection AddBusinessLogic(this IServiceCollection serviceCollection, ImageLinksSettings? imageLinksSettings = null)
        {
            serviceCollection.AddScoped<IAccountLogic, AccountLogic>();
            serviceCollection.AddScoped<IEditingLogic, EditingLogic>();
            serviceCollection.AddScoped<ITrainingLogic, TrainingLogic>();
            serviceCollection.AddScoped<IImagesLogic, ImagesLogic>();
            serviceCollection.AddSingleton(imageLinksSettings ?? new ImageLinksSettings());
            serviceCollection.TryAddSingleton(TimeProvider.System);
            return serviceCollection;
        }
    }
}