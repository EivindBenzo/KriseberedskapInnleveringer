using HeimevernetInnlevering1.Models;
using HeimevernetInnlevering1.Repositories;
using Microsoft.AspNetCore.Mvc;

namespace HeimevernetInnlevering1.Services.Overview;

/// <summary>Builds the overview for public actors (and any user without a more specific role).</summary>
public class PublicActorOverviewBuilder(IOverviewRepository repository)
{
    public async Task<OverviewModel> BuildAsync(int userId, IUrlHelper url)
    {
        var activeIncidents = await repository.GetActiveIncidentsAsync();
        var uncovered = await repository.GetUncoveredNeedsAsync();
        var unread = await repository.CountUnreadMessagesAsync(userId);

        var stats = new List<OverviewStat>
        {
            new("Mine behov", await repository.CountNeedsRegisteredByAsync(userId), "clipboard", Url: OverviewRows.DashboardLink(url, "mine-behov")),
            new("Behov under behandling", await repository.CountNeedsRegisteredByAsync(userId, NeedStatus.New, NeedStatus.UnderReview), "refresh", Url: OverviewRows.DashboardLink(url, "behov-under-behandling")),
            new("Akutte behov", uncovered.Count(n => n.Priority == NeedPriority.Urgent && n.RegisteredById == userId), "warning", Url: OverviewRows.DashboardLink(url, "mine-akutte-behov")),
            new("Aktive hendelser", activeIncidents.Count, "signal", Url: OverviewRows.Link(url, "Map", "Home")),
            new("Meldinger", unread, "mail", Url: OverviewRows.Link(url, "Inbox", "Messages"))
        };

        var needs = await repository.GetNeedsRegisteredByAsync(userId, OverviewLimits.MaxPublicActorNeeds);
        var needsLink = OverviewRows.DashboardLink(url, "mine-behov");
        var mapLink = OverviewRows.Link(url, "Map", "Home");
        var activity = await repository.GetRecentAuditForUserNeedsAsync(userId, OverviewLimits.MaxOverviewActivityRows);

        return new OverviewModel
        {
            Stats = stats,
            Incidents = activeIncidents.Take(OverviewLimits.MaxPublicActorIncidents)
                .Select(h => OverviewRows.Incident(h, "Åpne hendelse", mapLink)).ToList(),
            RecentActivity = activity.Select(OverviewRows.Audit).ToList(),
            PublicActor = new PublicActorOverview
            {
                MyNeeds = needs.Select(n => OverviewRows.Need(n, "Åpne", needsLink)).ToList()
            }
        };
    }
}
