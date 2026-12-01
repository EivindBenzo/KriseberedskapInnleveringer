using System.Globalization;
using System.Text;
using System.Text.Json;
using HeimevernetInnlevering1.Models;

namespace HeimevernetInnlevering1.Services;

/// <summary>
/// Norske byer og tettsteder lest fra wwwroot/data/norway-localities.json (GeoNames). Dette er den ene kilden til stedsnavn:
/// både «Finn sted»-søket og navnet på et punkt uten stedsnavn bruker den, så listen ikke finnes i to versjoner.
/// </summary>
public sealed class LocalityDataset
{
    /// <summary>Punkt som ligger nærmere enn dette (km) regnes som selve stedet.</summary>
    public const double SameTownKm = 6;

    /// <summary>Punkt som ligger lenger unna enn dette (km) fra alle steder får ikke noe stedsnavn.</summary>
    public const double MaxNearbyKm = 30;

    public sealed record Locality(string Label, Coordinate Location, string SearchKey)
    {
        /// <summary>Selve stedsnavnet: «Kristiansand» av «Kristiansand, Norge».</summary>
        public string Name => Label.Split(',')[0].Trim();
    }

    private readonly Lazy<IReadOnlyList<Locality>> _localities;

    public LocalityDataset(string webRootPath) =>
        _localities = new(() => Read(Path.Combine(webRootPath, "data", "norway-localities.json")));

    public IReadOnlyList<Locality> All => _localities.Value;

    /// <summary>Små bokstaver uten aksenter, slik at «tromso» også finner «Tromsø».</summary>
    public static string Normalize(string text)
    {
        var letters = text.Trim().ToLower(CultureInfo.GetCultureInfo("nb-NO"))
            .Replace('ø', 'o').Replace('æ', 'a')
            .Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark);
        return new string(letters.ToArray());
    }

    /// <summary>Stedsnavn for et punkt: stedet hvis det er tett på, ellers «Nær …». Null hvis ingenting er i nærheten.</summary>
    public string? Describe(Coordinate point)
    {
        Locality? nearest = null;
        var nearestKm = double.MaxValue;
        foreach (var locality in All)
        {
            var km = point.DistanceKmTo(locality.Location);
            if (km < nearestKm) (nearest, nearestKm) = (locality, km);
        }
        if (nearest is null) return null;
        if (nearestKm <= SameTownKm) return nearest.Name;
        return nearestKm <= MaxNearbyKm ? $"Nær {nearest.Name}" : null;
    }

    private static IReadOnlyList<Locality> Read(string path)
    {
        if (!File.Exists(path)) return [];
        using var json = JsonDocument.Parse(File.ReadAllText(path));
        return json.RootElement.EnumerateArray()
            .Select(e => (Label: e.GetProperty("label").GetString() ?? "",
                          Point: new Coordinate(e.GetProperty("lat").GetDouble(), e.GetProperty("lng").GetDouble())))
            .Where(x => x.Label.Length > 0)
            .Select(x => new Locality(x.Label, x.Point, Normalize(x.Label)))
            .ToList();
    }
}
