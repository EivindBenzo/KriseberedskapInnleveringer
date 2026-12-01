using HeimevernetInnlevering1.Models;
using HeimevernetInnlevering1.Repositories;
using Microsoft.AspNetCore.Mvc;

namespace HeimevernetInnlevering1.Services.Overview;

/// <summary>Finds the main incident and the pinned incidents among the active ones.</summary>
public static class IncidentSelection
{
    public static Hendelse? FindMain(IReadOnlyList<Hendelse> active, IncidentPins pins) =>
        active.Count == 1
            ? active[0]
            : active.FirstOrDefault(h => h.HendelseID.ToString() == pins.MainIncidentToken) ?? active.FirstOrDefault();

    /// <summary>Pinned incidents, main incident first, then oldest first.</summary>
    public static List<Hendelse> FindPinned(IReadOnlyList<Hendelse> active, IncidentPins pins, Hendelse? main) =>
        active.Where(h => pins.PinnedIncidentIds.Contains(h.HendelseID))
            .OrderBy(h => h.HendelseID == main?.HendelseID ? 0 : 1)
            .ThenBy(h => h.Starttidspunkt)
            .Take(OverviewLimits.MaxPinnedIncidents)
            .ToList();
}

/// <summary>Builds <see cref="OverviewRow"/>s and the links they use. Shared by all role builders.</summary>
public static class OverviewRows
{
    public static string DashboardLink(IUrlHelper url, string anchor) =>
        (url.Action("Dashboard", "Home") ?? "#") + "#" + anchor;

    public static string Link(IUrlHelper url, string action, string controller, object? values = null) =>
        url.Action(action, controller, values) ?? "#";

    public static string Shorten(string text, int maxLength) =>
        text.Length <= maxLength ? text : text[..maxLength].TrimEnd() + "…";

    public static (string Text, string CssClass) PriorityBadge(NeedPriority priority) => priority switch
    {
        NeedPriority.Urgent => ("Akutt", "c-red"),
        _ => ("Planlagt", "c-gray")
    };

    public static (string Text, string CssClass) StatusBadge(NeedStatus status) => status switch
    {
        NeedStatus.New => ("Ny", "c-blue"),
        NeedStatus.UnderReview => ("Vurderes", "c-amber"),
        NeedStatus.Assigned => ("Tildelt", "c-blue"),
        _ => ("Løst", "c-green")
    };

    public static (string Text, string CssClass) IncidentPriorityBadge(IncidentPriority priority) => priority switch
    {
        IncidentPriority.High => ("Høy prioritet", "c-red"),
        IncidentPriority.Medium => ("Middels prioritet", "c-amber"),
        _ => ("Lav prioritet", "c-gray")
    };

    public static OverviewRow Incident(Hendelse incident, string actionLabel, string url)
    {
        var (badge, badgeClass) = IncidentPriorityBadge(incident.Prioritet);
        return new OverviewRow
        {
            Title = incident.Navn,
            Subtitle = $"Pågående · Startet {incident.Starttidspunkt.ToLocalTime():dd.MM HH:mm}",
            Detail = incident.Beskrivelse,
            Badge = badge,
            BadgeClass = badgeClass,
            ActionLabel = actionLabel,
            Url = url,
            IconKey = incident.Navn
        };
    }

    public static OverviewRow Need(Behov need, string actionLabel, string url)
    {
        var (priority, priorityClass) = PriorityBadge(need.Prioritet);
        var (status, statusClass) = StatusBadge(need.Status);
        return new OverviewRow
        {
            Title = $"{need.Behovstype?.Navn}: {Shorten(need.Beskrivelse, OverviewLimits.NeedTitlePreviewLength)}",
            Subtitle = need.Stedsnavn,
            Badge = priority,
            BadgeClass = priorityClass,
            StatusBadge = status,
            StatusBadgeClass = statusClass,
            Time = need.Registrert,
            ActionLabel = actionLabel,
            Url = url,
            IconKey = need.Behovstype?.Navn ?? ""
        };
    }

    public static OverviewRow Audit(Hendelseslogg entry) => new()
    {
        Title = entry.Handling.Label(),
        Subtitle = entry.Begrunnelse,
        Time = entry.Tidspunkt
    };

    public static List<OverviewRow> PinnedIncidentRows(IReadOnlyList<Hendelse> active, IncidentPins pins, Hendelse? main, IUrlHelper url) =>
        IncidentSelection.FindPinned(active, pins, main)
            .Select(h => Incident(h, "Arbeidsrom", Link(url, "Arbeidsrom", "Hendelse", new { id = h.HendelseID })))
            .ToList();
}
