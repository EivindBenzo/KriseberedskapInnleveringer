using HeimevernetInnlevering1.Models;
using HeimevernetInnlevering1.Repositories;
using Microsoft.AspNetCore.Mvc;

namespace HeimevernetInnlevering1.Services.Overview;

public interface IProfileService
{
    /// <summary>Builds everything the profile page shows for a user, including the overview for the user's primary role.</summary>
    Task<ProfileViewModel> BuildAsync(Bruker user, IReadOnlyList<string> roles, IUrlHelper url, bool hasAvatar, string shiftStatus, Dictionary<string, bool> notificationChoices);
}

public class ProfileService(
    IOverviewRepository repository,
    LeadershipOverviewBuilder leadership,
    DispatchOverviewBuilder dispatch,
    ProviderOverviewBuilder provider,
    PublicActorOverviewBuilder publicActor) : IProfileService
{
    public async Task<ProfileViewModel> BuildAsync(Bruker user, IReadOnlyList<string> roles, IUrlHelper url, bool hasAvatar, string shiftStatus, Dictionary<string, bool> notificationChoices)
    {
        var activity = await repository.GetRecentAuditAsync(user.Id, OverviewLimits.MaxProfileActivityRows);
        return new ProfileViewModel
        {
            Name = user.FulltNavn,
            Email = user.Email ?? user.UserName ?? "Ikke oppgitt",
            Phone = user.PhoneNumber,
            Organisation = user.Organisasjon,
            FirstName = user.Fornavn,
            LastName = user.Etternavn,
            HasAvatar = hasAvatar,
            Roles = roles,
            Responsibility = ResponsibilityFor(roles),
            ShiftStatus = shiftStatus,
            NotificationChoices = notificationChoices,
            Shortcuts = ShortcutsFor(roles),
            Stats = await BuildStatsAsync(user.Id, roles),
            Contacts = await repository.GetContactsAsync(user.Id),
            Activity = activity.Select(l => new ProfileActivity(l.Handling, l.Begrunnelse, l.Tidspunkt)).ToList(),
            Overview = await BuildOverviewAsync(user.Id, roles, url)
        };
    }

    private Task<OverviewModel> BuildOverviewAsync(int userId, IReadOnlyList<string> roles, IUrlHelper url)
    {
        if (roles.Contains(AppRoles.Kriseledelse)) return leadership.BuildAsync(userId, url);
        if (roles.Contains(AppRoles.DispatchTeam)) return dispatch.BuildAsync(userId, url);
        if (roles.Contains(AppRoles.Ressursleverandor)) return provider.BuildAsync(userId, url);
        return publicActor.BuildAsync(userId, url);
    }

    private async Task<List<ProfileStat>> BuildStatsAsync(int userId, IReadOnlyList<string> roles)
    {
        var isProvider = roles.Contains(AppRoles.Ressursleverandor);
        var isPublicActor = roles.Contains(AppRoles.OffentligAktor);
        var isCoordinator = roles.Contains(AppRoles.DispatchTeam) || roles.Contains(AppRoles.Kriseledelse);
        var stats = new List<ProfileStat>();

        if (isProvider)
        {
            stats.Add(new("Mine ressurser", await repository.CountOwnedResourcesAsync(userId)));
            stats.Add(new("Venter på verifisering", await repository.CountOwnedResourcesAsync(userId, ResourceStatus.PendingVerification)));
        }
        if (isPublicActor)
        {
            stats.Add(new("Behov meldt inn", await repository.CountNeedsRegisteredByAsync(userId)));
            stats.Add(new("Akutte behov", await repository.CountUrgentOpenNeedsAsync(userId)));
        }
        if (isCoordinator)
        {
            stats.Add(new("Åpne behov", await repository.CountOpenNeedsAsync()));
            stats.Add(new("Akutte behov", await repository.CountUrgentOpenNeedsAsync()));
        }
        if (isProvider)
            stats.Add(new("Aktive leveranser", await repository.CountActiveAssignmentsForOwnerAsync(userId)));
        if (isPublicActor)
            stats.Add(new("Løste behov", await repository.CountResolvedNeedsRegisteredByAsync(userId)));
        if (isCoordinator)
        {
            stats.Add(new("Aktive tildelinger", await repository.CountActiveAssignmentsAsync()));
            stats.Add(new("Aktive hendelser", await repository.CountActiveIncidentsAsync()));
            stats.Add(new("Venter på verifisering", await repository.CountResourcesAsync(ResourceStatus.PendingVerification)));
        }
        return stats;
    }

    private static string ResponsibilityFor(IReadOnlyList<string> roles) =>
        roles.Contains(AppRoles.Kriseledelse) ? "Overordnet ledelse og brukeradministrasjon"
        : roles.Contains(AppRoles.DispatchTeam) ? "Koordinering av behov, forespørsler og leveranser"
        : roles.Contains(AppRoles.Ressursleverandor) ? "Ressurser og beholdning"
        : roles.Contains(AppRoles.OffentligAktor) ? "Meldte behov og oppfølging" : "Ikke angitt";

    private static List<ProfileShortcut> ShortcutsFor(IReadOnlyList<string> roles)
    {
        var shortcuts = new List<ProfileShortcut>
        {
            new("Oversikt", "Se status og det som krever handling nå.", "Home", "Dashboard"),
            new("Kart", "Ressurser og akutte behov på kartet.", "Home", "Map")
        };
        if (roles.Contains(AppRoles.OffentligAktor))
            shortcuts.Add(new("Meld behov", "Send inn et nytt behov med sted.", "Behov", "Registrer"));
        if (roles.Contains(AppRoles.Ressursleverandor))
            shortcuts.Add(new("Mine ressurser", "Se, rediger og følg opp ressursene dine.", "Home", "Mine"));
        if (roles.Contains(AppRoles.DispatchTeam) || roles.Contains(AppRoles.Kriseledelse))
            shortcuts.Add(new("Hendelser", "Koordiner hendelser og tildelinger.", "Hendelse", "Index"));
        if (roles.Contains(AppRoles.Kriseledelse))
            shortcuts.Add(new("Brukere", "Administrer kontoer og roller.", "Admin", "Index"));
        return shortcuts;
    }
}
