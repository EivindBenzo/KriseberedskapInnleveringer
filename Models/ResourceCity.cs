using System.Globalization;
using System.Text;

namespace HeimevernetInnlevering1.Models;

public sealed record ResourceCity(string Name, int Count)
{
    private const string NearPrefix = "Nær ";
    private const int PostalCodeLength = 4;
    private const int MaxCityNameLength = 120;

    private static readonly HashSet<string> AdministrativeSuffixes = new(StringComparer.OrdinalIgnoreCase)
    {
        "Agder", "Innlandet", "Akershus", "Buskerud", "Finnmark", "Møre og Romsdal", "Nordland",
        "Østfold", "Rogaland", "Telemark", "Troms", "Trøndelag", "Vestfold", "Vestland", "Oslo", "Norge"
    };

    /// <summary>Trimmer og slår sammen gjentatte mellomrom til ett, uten regulært uttrykk.</summary>
    public static string Normalize(string? value) =>
        string.Join(' ', (value ?? "").Normalize(NormalizationForm.FormC)
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>Fjerner «Nær » foran et stedsnavn (Normalize har allerede gjort mellomrommene enkle).</summary>
    private static string WithoutNearPrefix(string label) =>
        label.StartsWith(NearPrefix, StringComparison.Ordinal) ? label[NearPrefix.Length..].TrimStart() : label;

    /// <summary>Fjerner et firesifret postnummer foran navnet, f.eks. «4612 Kristiansand» blir «Kristiansand».</summary>
    private static string WithoutPostalCode(string text) =>
        text.Length > PostalCodeLength && text[PostalCodeLength] == ' ' && text.Take(PostalCodeLength).All(char.IsAsciiDigit)
            ? text[(PostalCodeLength + 1)..]
            : text;

    public static string? FromLocation(string? location)
    {
        var label = WithoutNearPrefix(Normalize(location));
        // Reverse geocoding stores "street house-number, locality", or just locality.
        // Its coordinate-only fallback is not a city.
        if (label.Length == 0 || label.Any(char.IsControl) || label.Contains('<') || label.Contains('>') ||
            Coordinate.TryParse(label, out _)) return null;
        var parts = label.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(Normalize).Where(part => part.Length > 0).ToArray();
        var city = parts.LastOrDefault() ?? string.Empty;
        if (parts.Length > 1 && AdministrativeSuffixes.Contains(city))
            city = parts[^2];
        city = WithoutPostalCode(city);
        return city.Length is > 0 and <= MaxCityNameLength && city.Any(char.IsLetter) ? city : null;
    }

    // Byen regnes fra koordinatene først (nærmeste kjente by). Da havner «Hellemyr» og «Kjevik» under Kristiansand,
    // uansett hvordan gateadressen eller stedsnavnet ble skrevet.
    public static string? FromResource(Ressurs resource) =>
        FromLocation(HeimevernetInnlevering1.Services.NorwegianPlaces.Describe(resource.Location))
        ?? FromLocation(HeimevernetInnlevering1.Services.NorwegianPlaces.Display(resource.Stedsnavn, resource.Breddegrad, resource.Lengdegrad));

    public static IReadOnlyList<ResourceCity> Aggregate(IEnumerable<Ressurs> resources) =>
        resources.Select(FromResource).OfType<string>()
            .GroupBy(c => c, StringComparer.OrdinalIgnoreCase)
            .Select(g => new ResourceCity(g.OrderBy(c => c == c.ToLowerInvariant() || c == c.ToUpperInvariant())
                .ThenBy(c => c, StringComparer.Ordinal).First(), g.Count()))
            .OrderByDescending(c => c.Count)
            .ThenBy(c => c.Name, StringComparer.Create(CultureInfo.GetCultureInfo("nb-NO"), true))
            .ToList();
}
