using System.Text.Json;
using System.Text.Json.Serialization;

namespace HeimevernetInnlevering1.Models;

/// <summary>
/// Et punkt på kloden (breddegrad og lengdegrad i grader). Én felles type for kart, skjemaer,
/// stedssøk og avstandsberegning, slik at ingen steder trenger å gjette rekkefølgen på to løse tall.
/// </summary>
[JsonConverter(typeof(CoordinateJsonConverter))]
public readonly record struct Coordinate(double Latitude, double Longitude)
{
    public const double MaxLatitude = 90;
    public const double MaxLongitude = 180;
    private const double EarthRadiusKm = 6371.0088;

    /// <summary>Kristiansand, der kartet starter når ingenting annet er valgt.</summary>
    public static Coordinate Kristiansand { get; } = new(58.1467, 7.9956);

    /// <summary>Lager et punkt fra de lagrede DECIMAL(9,6)-kolonnene. Eneste stedet decimal og double blandes.</summary>
    public static Coordinate FromStored(decimal latitude, decimal longitude) => new((double)latitude, (double)longitude);

    /// <summary>Breddegraden slik databasekolonnen lagrer den.</summary>
    public decimal StoredLatitude => (decimal)Latitude;

    /// <summary>Lengdegraden slik databasekolonnen lagrer den.</summary>
    public decimal StoredLongitude => (decimal)Longitude;

    /// <summary>
    /// Leser tekst på formen «58.14670, 7.99560». Brukes for å kjenne igjen en lagret «stedsetikett»
    /// som egentlig bare er koordinater, uten å bruke et regulært uttrykk.
    /// </summary>
    public static bool TryParse(string? text, out Coordinate coordinate)
    {
        coordinate = default;
        var parts = text?.Split(',');
        if (parts is not [var latitudeText, var longitudeText] ||
            !double.TryParse(latitudeText, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var latitude) ||
            !double.TryParse(longitudeText, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var longitude))
            return false;
        coordinate = new Coordinate(latitude, longitude);
        return true;
    }

    public bool IsValid =>
        Latitude is >= -MaxLatitude and <= MaxLatitude && Longitude is >= -MaxLongitude and <= MaxLongitude;

    /// <summary>Tekst som «58.14670, 7.99560», brukt som reserve når et punkt ikke har noe stedsnavn.</summary>
    public override string ToString() => FormattableString.Invariant($"{Latitude:0.00000}, {Longitude:0.00000}");

    /// <summary>
    /// Avstand i kilometer langs jordoverflaten mellom to punkter (haversine-formelen).
    /// Formelen regner ut vinkelen mellom punktene sett fra jordas sentrum, og ganger den med jordradien.
    /// Den er nøyaktig nok for stedssøk og unngår feilen en rett linje på et flatt kart gir.
    /// «Delta» betyr forskjellen mellom de to punktene (grader, gjort om til radianer før sinus/cosinus).
    /// </summary>
    public double DistanceKmTo(Coordinate other)
    {
        var deltaLatitude = DegreesToRadians(other.Latitude - Latitude);
        var deltaLongitude = DegreesToRadians(other.Longitude - Longitude);
        var halfChordSquared =
            Math.Sin(deltaLatitude / 2) * Math.Sin(deltaLatitude / 2) +
            Math.Cos(DegreesToRadians(Latitude)) * Math.Cos(DegreesToRadians(other.Latitude)) *
            Math.Sin(deltaLongitude / 2) * Math.Sin(deltaLongitude / 2);
        return 2 * EarthRadiusKm * Math.Asin(Math.Sqrt(halfChordSquared));
    }

    private static double DegreesToRadians(double degrees) => degrees * Math.PI / 180;
}

