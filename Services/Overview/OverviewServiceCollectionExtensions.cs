using HeimevernetInnlevering1.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace HeimevernetInnlevering1.Services.Overview;

public static class OverviewServiceCollectionExtensions
{
    /// <summary>Registers the overview repository, the role overview builders and the profile service.</summary>
    public static IServiceCollection AddOverview(this IServiceCollection services)
    {
        services.AddScoped<IOverviewRepository, OverviewRepository>();
        services.AddScoped<LeadershipOverviewBuilder>();
        services.AddScoped<DispatchOverviewBuilder>();
        services.AddScoped<ProviderOverviewBuilder>();
        services.AddScoped<PublicActorOverviewBuilder>();
        services.AddScoped<IProfileService, ProfileService>();
        return services;
    }
}
