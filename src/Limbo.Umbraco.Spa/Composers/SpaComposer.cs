using System;
using System.Threading;
using Limbo.Umbraco.Spa.Concurrency;
using Limbo.Umbraco.Spa.Configuration;
using Limbo.Umbraco.Spa.Factories;
using Limbo.Umbraco.Spa.Manifests;
using Limbo.Umbraco.Spa.Repositories;
using Limbo.Umbraco.Spa.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Skybrud.Essentials.Umbraco.Composing;
using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Extensions;

namespace Limbo.Umbraco.Spa.Composers;

public class SpaComposer : IComposer {

    public void Compose(IUmbracoBuilder builder) {

        // Add our custom package manifest reader
        builder.AddPackageManifestReader<SpaPackageManifestReader>();

        // Register options
        builder.Services.AddOptions<SpaConfiguration>()
            .Bind(builder.Config.GetSection("Limbo:Spa"), o => o.BindNonPublicProperties = true)
            .ValidateDataAnnotations();

        // Register services
        builder.Services.AddSingleton<SpaRequestHelperDependencies>();
        builder.Services.AddUnique<ISpaCacheService, SpaCacheService>();
        builder.Services.AddUnique<ISpaContentFactory, SpaContentFactory>();
        builder.Services.AddUnique<ISpaItemFactory, SpaItemFactory>();
        builder.Services.AddUnique<ISpaMetaDataFactory, SpaMetaDataFactory>();
        builder.Services.AddUnique<ISpaRequestAccessor, SpaRequestAccessor>();
        builder.Services.AddSingleton<SpaDomainRepository>();

        // Limit how many SPA API requests may execute at the same time (see SpaConcurrencyConfiguration)
        builder.Services.AddSingleton<SpaConcurrencyLimiter>();
        builder.Services.AddTransient<IStartupFilter, SpaConcurrencyStartupFilter>();

        // Raise the minimum number of thread pool threads, so a burst of requests can be absorbed right away
        ConfigureThreadPool(builder.Config.GetSection("Limbo:Spa:ThreadPool").Get<SpaThreadPoolConfiguration>() ?? new SpaThreadPoolConfiguration());

        // Add notification handlers
        builder.AddNotificationHandler<ContentSavedNotification, SpaCacheNotificationHandler>();
        builder.AddNotificationHandler<ContentMovingToRecycleBinNotification, SpaCacheNotificationHandler>();
        builder.AddNotificationHandler<ContentDeletedNotification, SpaCacheNotificationHandler>();

    }

    private static void ConfigureThreadPool(SpaThreadPoolConfiguration configuration) {

        // Only raise the minimum, never lower it
        ThreadPool.GetMinThreads(out int minWorkerThreads, out int minCompletionPortThreads);

        int workerThreads = Math.Max(minWorkerThreads, configuration.MinWorkerThreads);
        int completionPortThreads = Math.Max(minCompletionPortThreads, configuration.MinCompletionPortThreads);

        if (workerThreads == minWorkerThreads && completionPortThreads == minCompletionPortThreads) return;

        ThreadPool.SetMinThreads(workerThreads, completionPortThreads);

    }

}

public class SpaCacheNotificationHandler : INotificationHandler<ContentSavedNotification>, INotificationHandler<ContentMovingToRecycleBinNotification>, INotificationHandler<ContentDeletedNotification>  {

    private readonly ISpaCacheService _spaCacheService;

    public SpaCacheNotificationHandler(ISpaCacheService spaCacheService) {
        _spaCacheService = spaCacheService;
    }

    public void Handle(ContentSavedNotification notification) {
        _spaCacheService.ClearAll();
    }

    public void Handle(ContentMovingToRecycleBinNotification notification) {
        _spaCacheService.ClearAll();
    }

    public void Handle(ContentDeletedNotification notification) {
        _spaCacheService.ClearAll();
    }

}