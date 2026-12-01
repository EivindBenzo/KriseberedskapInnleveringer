using HeimevernetInnlevering1.Models;

namespace HeimevernetInnlevering1.Services;

/// <summary>
/// Gir et punkt et lesbart stedsnavn («Kristiansand») i stedet for koordinater, også når oppslaget mot Nominatim feiler.
/// Stedene kommer fra <see cref="LocalityDataset"/> (wwwroot/data/norway-localities.json); det finnes ingen egen innebygd liste.
/// Klassen er statisk fordi Razor-visninger og modellklasser bruker den uten injeksjon. Datasettet settes én gang ved oppstart.
/// </summary>
public static class NorwegianPlaces
{
    private static LocalityDataset? _dataset;

    /// <summary>Kalles fra Program.cs med det delte datasettet.</summary>
    public static void UseDataset(LocalityDataset dataset) => _dataset = dataset;

    /// <summary>Stedsnavn for et punkt: stedet hvis det er tett på, ellers «Nær …». Null hvis ingenting er i nærheten.</summary>
    public static string? Describe(Coordinate point) => _dataset?.Describe(point);

    /// <summary>Koordinater skrevet som tekst, f.eks. «60.99665, 10.25703», er ikke et stedsnavn.</summary>
    public static bool IsCoordinateLabel(string? label) =>
        string.IsNullOrWhiteSpace(label) || Coordinate.TryParse(label, out _);

    /// <summary>Tekst som vises for et sted: lagret stedsnavn, eller et navn funnet ut fra koordinatene.</summary>
    public static string Display(string? stored, decimal latitude, decimal longitude) =>
        !IsCoordinateLabel(stored) ? stored!.Trim()
            : Describe(Coordinate.FromStored(latitude, longitude)) ?? stored?.Trim() ?? "";
}
