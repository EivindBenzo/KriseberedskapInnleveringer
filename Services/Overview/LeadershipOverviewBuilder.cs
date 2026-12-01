using HeimevernetInnlevering1.Models;
using HeimevernetInnlevering1.Repositories;
using Microsoft.AspNetCore.Mvc;

namespace HeimevernetInnlevering1.Services.Overview;

/// <summary>Builds the overview for crisis leadership.</summary>
public class LeadershipOverviewBuilder(IOverviewRepository repository)
{
    public async Task<OverviewModel> BuildAsync(int userId, IUrlHelper url)
    {
        var activeIncidents = await repository.GetActiveIncidentsAsync();
        var uncovered = await repository.GetUncoveredNeedsAsync();
        var unread = await repository.CountUnreadMessagesAsync(userId);
        var pins = await repository.GetIncidentPinsAsync(userId);
        var main = IncidentSelection.FindMain(activeIncidents, pins);

        var urgentUncoveredCount = uncovered.Count(n => n.Priority == NeedPriority.Urgent);
        var stats = new List<OverviewStat>
        {
            new("Aktive hendelser", activeIncidents.Count, "alarm", Url: OverviewRows.Link(url, "Index", "Hendelse")),
            new("Akutte behov", urgentUncoveredCount, "layers", Url: OverviewRows.DashboardLink(url, "behov-prioritet")),
            new("Åpne behov", uncovered.Count, "hammer", Url: OverviewRows.DashboardLink(url, "situasjonsbilde")),
            new("Meldinger", unread, "chat", unread > 0 ? $"{unread} ulest" : null, OverviewRows.Link(url, "Inbox", "Messages"))
        };

        OverviewRow? mainRow = null;
        var mainNeedCount = 0;
        if (main is not null)
        {
            mainRow = OverviewRows.Incident(main, "Åpne arbeidsrom", OverviewRows.Link(url, "Arbeidsrom", "Hendelse", new { id = main.HendelseID }));
            mainNeedCount = await repository.CountNeedsForIncidentAsync(main.HendelseID);
        }

        var needs = await repository.GetOpenNeedsAsync(uncovered.Select(n => n.NeedId).ToList(), urgentFirst: true, OverviewLimits.MaxRowsPerList);
        var stock = await repository.GetResourceStockAsync();
        var utilization = stock.Total > 0 ? (int)Math.Round(stock.Reserved / stock.Total * OverviewLimits.PercentFactor) : 0;

        var leadership = new LeadershipOverview
        {
            MainIncident = mainRow,
            MainIncidentNeedCount = mainNeedCount,
            UncoveredNeeds = needs.Select(n => OverviewRows.Need(n, "Se sak", OverviewRows.DashboardLink(url, "behov-" + n.BehovID))).ToList(),
            AvailableResources = await repository.CountResourcesAsync(ResourceStatus.Available),
            ActiveAssignments = await repository.CountActiveAssignmentsAsync(),
            PendingRequests = await repository.CountPendingRequestsAsync(),
            UtilizationPercent = utilization
        };

        var activity = await repository.GetRecentAuditAsync(null, OverviewLimits.MaxOverviewActivityRows);
        return new OverviewModel
        {
            Stats = stats,
            Incidents = OverviewRows.PinnedIncidentRows(activeIncidents, pins, main, url),
            RecentActivity = activity.Select(OverviewRows.Audit).ToList(),
            Leadership = leadership
        };
    }
}
