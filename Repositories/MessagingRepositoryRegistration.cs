using HeimevernetInnlevering1.Services;

namespace HeimevernetInnlevering1.Repositories;

public static class MessagingRepositoryRegistration
{
    public static IServiceCollection AddMessagingRepositories(this IServiceCollection services)
    {
        services.AddScoped<IMessageRepository, MessageRepository>();
        services.AddScoped<IAdminRepository, AdminRepository>();
        services.AddScoped<ConversationBuilder>();
        return services;
    }
}
