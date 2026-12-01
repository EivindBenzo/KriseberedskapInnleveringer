using HeimevernetInnlevering1.Models;

namespace HeimevernetInnlevering1.ViewModels;

/// <summary>En merkelapp («chip») i kartpanelet. <c>Kind</c> blir CSS-klassen <c>is-{Kind}</c>.</summary>
public sealed record MapPanelChip(string Text, MapPanelChipKind Kind);

public enum MapPanelChipKind
{
    Ok,
    Warn,
    Info,
    Urgent
}

/// <summary>En rad «etikett – verdi» i panelet. Rader uten verdi vises ikke.</summary>
public sealed record MapPanelFact(string Label, string? Value);

/// <summary>
/// Alt delvisningen Views/Shared/_MapPanel.cshtml trenger for å tegne detaljpanelet som åpnes
/// når en markør på kartet velges. Kontrollerne fyller ut denne modellen; HTML-en skrives i delvisningen.
/// </summary>
public sealed class MapPanelViewModel
{
    public required string Kicker { get; init; }
    public required string Title { get; init; }
    public required string IconUrl { get; init; }
    public bool IsUrgent { get; init; }
    public required string Place { get; init; }
    public string? ContactPerson { get; init; }
    public string? Phone { get; init; }
    public IReadOnlyList<MapPanelChip> Chips { get; init; } = [];
    public IReadOnlyList<MapPanelFact> Overview { get; init; } = [];
    public string? Description { get; init; }
    public IReadOnlyList<MapPanelFact> Status { get; init; } = [];
    public required Coordinate Location { get; init; }
    public required string LinkUrl { get; init; }

    /// <summary>Teksten på lenken til detaljsiden. Tom tekst betyr at lenken ikke vises.</summary>
    public string LinkText { get; init; } = string.Empty;

    /// <summary>Lenke for å opprette forespørsel, eller null når brukeren ikke kan det.</summary>
    public string? RequestUrl { get; init; }

    public string Hint { get; init; } = string.Empty;

    /// <summary>Telefonnummeret uten mellomrom og tegnsetting, slik at det kan brukes i tel:- og sms:-lenker.</summary>
    public string DialNumber => new((Phone ?? string.Empty).Where(c => char.IsDigit(c) || c == '+').ToArray());

    /// <summary>Veibeskrivelse i Google Maps til punktet.</summary>
    public string RouteUrl => FormattableString.Invariant(
        $"https://www.google.com/maps/dir/?api=1&destination={Location.Latitude},{Location.Longitude}&travelmode=driving");
}
