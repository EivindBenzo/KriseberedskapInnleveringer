using HeimevernetInnlevering1.Models;
using HeimevernetInnlevering1.Repositories;
using Microsoft.AspNetCore.Mvc;

namespace HeimevernetInnlevering1.Services.Overview;

/// <summary>Builds the overview for resource providers.</summary>
public class ProviderOverviewBuilder(IOverviewRepository repository)
{
    private const string UnknownResourceType = "Annet";

    public async Task<OverviewModel> BuildAsync(int userId, IUrlHelper url)
    {
        var resourcesLink = OverviewRows.Link(url, "Resources", "Home");
        var activeDeliveryCount = await repository.CountActiveAssignmentsForOwnerAsync(userId);
        var pendingVerificationCount = await repository.CountOwnedResourcesAsync(userId, ResourceStatus.PendingVerification);

        var stats = new List<OverviewStat>
        {
            new("Mine ressurser", await repository.CountOwnedResourcesAsync(userId), "truck", Url: resourcesLink),
            new("Tilgjengelige", await repository.CountOwnedResourcesAsync(userId, ResourceStatus.Available), "check", Url: resourcesLink),
            new("Forespørsler til meg", await repository.CountPendingRequestsForOwnerAsync(userId), "doc", Url: OverviewRows.DashboardLink(url, "mine-foresporsler")),
            new("Aktive leveranser", activeDeliveryCount, "layers", Url: resourcesLink),
            new("Venter på verifisering", pendingVerificationCount, "shield", Url: resourcesLink)
        };

        var awaitingVerification = await repository.GetOwnedResourcesAsync(userId, ResourceStatus.PendingVerification, OverviewLimits.MaxRowsPerList);
        var pendingRequests = await repository.GetPendingRequestsForOwnerAsync(userId, OverviewLimits.MaxRowsPerList);
        var actionItems = awaitingVerification.Select(r => new OverviewRow
        {
            Title = r.Navn,
            Subtitle = $"Venter på verifisering · Registrert {r.Registrert.ToLocalTime():dd.MM HH:mm}",
            ActionLabel = "Se ressurs",
            Url = resourcesLink + "#ressurs-" + r.RessursID,
            IconKey = r.Ressurstype?.Navn ?? ""
        }).Concat(pendingRequests.Select(f => new OverviewRow
        {
            Title = $"Forespørsel: {f.Ressurs?.Navn}",
            Subtitle = $"Venter på svar · {f.Behov?.Stedsnavn}",
            ActionLabel = "Svar",
            Url = OverviewRows.DashboardLink(url, "innkommende-" + f.ForespørselID),
            IconKey = "doc"
        })).ToList();

        var types = (await repository.GetOwnedResourcesAsync(userId))
            .GroupBy(r => r.Ressurstype?.Navn ?? UnknownResourceType)
            .Select(g => new ResourceTypeSummary(g.Key, g.Count(), g.Count(r => r.Status == ResourceStatus.Available)))
            .ToList();

        var deliveries = (await repository.GetActiveAssignmentsForOwnerAsync(userId, OverviewLimits.MaxProviderDeliveries))
            .Select(t => DeliveryRow(t, resourcesLink)).ToList();

        var activity = await repository.GetRecentAuditAsync(userId, OverviewLimits.MaxOverviewActivityRows);
        return new OverviewModel
        {
            Stats = stats,
            RecentActivity = activity.Select(OverviewRows.Audit).ToList(),
            Provider = new ProviderOverview
            {
                ActionItems = actionItems,
                ResourceTypes = types,
                ActiveDeliveryCount = activeDeliveryCount,
                Deliveries = deliveries
            }
        };
    }

    private static OverviewRow DeliveryRow(Tildeling assignment, string resourcesLink)
    {
        var request = assignment.Forespørsel!;
        var resource = request.Ressurs!;
        return new OverviewRow
        {
            Title = resource.Navn,
            Subtitle = request.Behov?.Stedsnavn ?? "",
            Detail = $"{request.Antall:0.##} {resource.Enhet}",
            Badge = assignment.Fremdrift.Label(),
            BadgeClass = assignment.Fremdrift == AssignmentProgress.EnRoute ? "c-blue" : "c-green",
            ActionLabel = assignment.Fremdrift switch
            {
                AssignmentProgress.Confirmed => "Planlegg rute",
                AssignmentProgress.EnRoute => "Oppdater status",
                _ => "Bekreft levering"
            },
            Url = resourcesLink + "#ressurs-" + resource.RessursID,
            IconKey = resource.Ressurstype?.Navn ?? ""
        };
    }
}
