using HeimevernetInnlevering1.Models;
using HeimevernetInnlevering1.Repositories;
using Microsoft.AspNetCore.Mvc;

namespace HeimevernetInnlevering1.Services.Overview;

/// <summary>Builds the overview for the dispatch team.</summary>
public class DispatchOverviewBuilder(IOverviewRepository repository)
{
    public async Task<OverviewModel> BuildAsync(int userId, IUrlHelper url)
    {
        var nowUtc = DateTime.UtcNow;
        var activeIncidents = await repository.GetActiveIncidentsAsync();
        var uncovered = await repository.GetUncoveredNeedsAsync();
        var pins = await repository.GetIncidentPinsAsync(userId);
        var main = IncidentSelection.FindMain(activeIncidents, pins);

        var urgentIds = uncovered.Where(n => n.Priority == NeedPriority.Urgent).Select(n => n.NeedId).ToList();
        var ordinaryCount = uncovered.Count - urgentIds.Count;
        var acceptedCount = await repository.CountAcceptedUnassignedRequestsAsync();
        var verificationCount = await repository.CountResourcesNeedingVerificationAsync(nowUtc);
        var activeAssignments = await repository.CountActiveAssignmentsAsync();

        var stats = new List<OverviewStat>
        {
            new("Åpne behov", ordinaryCount, "clipboard", Url: OverviewRows.DashboardLink(url, "apne-behov")),
            new("Akutte behov", urgentIds.Count, "warning", Url: OverviewRows.DashboardLink(url, "akutte-behov")),
            new("Forespørsler", await repository.CountOpenRequestsAsync(), "mail", Url: OverviewRows.DashboardLink(url, "foresporsler")),
            new("Aktive tildelinger", activeAssignments, "layers", Url: OverviewRows.DashboardLink(url, "tildelinger")),
            new("Venter på verifisering", verificationCount, "shield", Url: OverviewRows.DashboardLink(url, "verifiseringskoe"))
        };

        var urgentNeeds = await repository.GetOpenNeedsAsync(urgentIds, urgentFirst: false, OverviewLimits.MaxRowsPerList);
        var accepted = await repository.GetAcceptedUnassignedRequestsAsync(OverviewLimits.MaxRowsPerList);
        var verifications = await repository.GetResourcesNeedingVerificationAsync(nowUtc, OverviewLimits.MaxRowsPerList);
        var sentByMe = await repository.CountRequestsSentByAsync(userId);

        var dispatch = new DispatchOverview
        {
            UrgentNeedCount = urgentIds.Count,
            AcceptedResponseCount = acceptedCount,
            PendingVerificationCount = verificationCount,
            UrgentNeeds = urgentNeeds.Select(n => OverviewRows.Need(n, "Håndter", OverviewRows.DashboardLink(url, "behov-" + n.BehovID))).ToList(),
            AcceptedResponses = accepted.Select(f => new OverviewRow
            {
                Title = f.Ressurs?.Eier?.Organisasjon ?? f.Ressurs?.Navn ?? "Leverandør",
                Subtitle = $"Svar på forespørsel #F-{f.ForespørselID}: {(f.Svar == RequestResponse.Accepted ? "godtatt" : "avslått")}",
                Time = f.Svart,
                ActionLabel = "Vurder",
                Url = OverviewRows.DashboardLink(url, "foresporsel-" + f.ForespørselID),
                IconKey = f.Ressurs?.Navn ?? ""
            }).ToList(),
            PendingVerifications = verifications.Select(r => new OverviewRow
            {
                Title = $"{r.Navn}{(r.Antall > 1 ? $" ({r.Antall:0.##})" : "")}",
                Subtitle = r.Eier?.Organisasjon ?? "",
                Time = r.Registrert,
                ActionLabel = "Verifiser",
                Url = OverviewRows.DashboardLink(url, "verifisering-" + r.RessursID),
                IconKey = r.Ressurstype?.Navn ?? ""
            }).ToList(),
            Checklist =
            [
                new("Verifisere nye ressurser", verificationCount == 0),
                new("Sende forespørsler og opprette tildelinger", sentByMe > 0),
                new("Følge leveranser til de er fullført", !await repository.AnyActiveAssignmentAsync()),
                new("Koordinere akutte behov med relevante aktører", urgentIds.Count == 0),
                new("Oppdatere hendelser og gi status i arbeidsrom", activeIncidents.Count == 0)
            ]
        };

        var activity = await repository.GetRecentAuditAsync(userId, OverviewLimits.MaxOverviewActivityRows);
        return new OverviewModel
        {
            Stats = stats,
            Incidents = OverviewRows.PinnedIncidentRows(activeIncidents, pins, main, url),
            RecentActivity = activity.Select(OverviewRows.Audit).ToList(),
            Dispatch = dispatch
        };
    }
}
