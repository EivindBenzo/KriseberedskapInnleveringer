using HeimevernetInnlevering1.Services;

namespace HeimevernetInnlevering1.Models;

/// <summary>
/// Alt kartet skal vise, laget på serveren. Siden gjør dette om til JSON, og det lille
/// skriptet wwwroot/js/kart.js tegner det med Leaflet. Skriptet bestemmer ingenting selv.
/// </summary>
public sealed record KartVisning(Coordinate Center, int Zoom)
{
    /// <summary>Zoomnivå for hele kartet før noe sted er valgt.</summary>
    public const int DefaultZoom = 12;

    /// <summary>Zoomnivå når et stedsøk har gitt treff.</summary>
    public const int PlaceZoom = 12;

    /// <summary>Zoomnivå når kartet viser punktet som er valgt i et skjema.</summary>
    public const int SelectedPointZoom = 13;

    /// <summary>Zoomnivå når en bestemt ressurs er valgt i listen.</summary>
    public const int FocusedResourceZoom = 15;

    /// <summary>Zoomnivå for hele Innlandet, brukt i behovsskjemaet.</summary>
    public const int RegionZoom = 8;

    /// <summary>Midt i Innlandet, der behovsskjemaets kart starter.</summary>
    public static Coordinate InnlandetCenter { get; } = new(60.7945, 11.0680);

    /// <summary>Kristiansand, der kartet starter når ingenting annet er valgt.</summary>
    public static KartVisning Standard { get; } = new(Coordinate.Kristiansand, DefaultZoom);

    /// <summary>Melding fra «Finn sted», f.eks. «Viser Arendal».</summary>
    public string? Melding { get; init; }

    /// <summary>Andre steder som passet søket, vist som lenker under søkefeltet.</summary>
    public IReadOnlyList<PlaceResult> Stedsforslag { get; init; } = [];
    public IReadOnlyList<KartMarkor> Markorer { get; init; } = [];

    /// <summary>Satt når brukeren skal klikke i kartet for å velge en plassering i et skjema.</summary>
    public KartPlassering? Plassering { get; init; }
}

/// <summary>
/// En markør på kartet. <c>Popup</c> er ferdig HTML fra delvisningen Views/Shared/_MapPanel.cshtml
/// (Razor koder all tekst), så kontrollerne bygger ingen HTML selv.
/// </summary>
public sealed record KartMarkor(Coordinate Location, string Ikon, string Tittel, string Popup, bool Apen = false,
    bool Akutt = false, string? LeveranseStatus = null, int? RessursId = null, bool KanForespørres = false, bool Hendelse = false);

/// <summary>Hvilke skjemafelt et klikk i kartet skal fylle ut, og eventuelt punktet som allerede er valgt.</summary>
public sealed record KartPlassering(string LatFelt, string LngFelt, string TekstFelt, Coordinate? Selected = null);
