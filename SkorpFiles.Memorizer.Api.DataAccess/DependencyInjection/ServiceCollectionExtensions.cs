using Microsoft.Extensions.DependencyInjection;
using SkorpFiles.Memorizer.Api.DataAccess.Interfaces;
using SkorpFiles.Memorizer.Api.DataAccess.Repositories;
using SkorpFiles.Memorizer.Api.DataAccess.Storage;
using SkorpFiles.Memorizer.Api.Models.Interfaces.DataAccess;

namespace SkorpFiles.Memorizer.Api.DataAccess.DependencyInjection
{
    public static class ServiceCollectionExtensions
    {
        public static IServiceCollection AddRepositories(this IServiceCollection serviceCollection)
        {
            serviceCollection.AddScoped<IAccountRepository, AccountRepository>();
            serviceCollection.AddScoped<IEditingRepository, EditingRepository>();
            serviceCollection.AddScoped<ITrainingRepository, TrainingRepository>();
            serviceCollection.AddScoped<IImagesRepository, ImagesRepository>();
            serviceCollection.AddScoped<ILabelsService, LabelsService>();
            return serviceCollection;
        }

        /// <summary>
        /// Registers the Azure Blob Storage for image files. An unconfigured storage doesn't stop the app from starting:
        /// only the image endpoints fail, with a message naming the missing settings.
        /// </summary>
        public static IServiceCollection AddImageFileStorage(this IServiceCollection serviceCollection, ImageStorageOptions options)
        {
            serviceCollection.AddSingleton<IImageFileStorage>(new AzureBlobImageFileStorage(options));
            return serviceCollection;
        }
    }
}
