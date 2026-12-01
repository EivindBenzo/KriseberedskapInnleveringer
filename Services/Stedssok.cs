using HeimevernetInnlevering1.Models;

namespace HeimevernetInnlevering1.Services;

/// <summary>
/// Søker etter norske byer og tettsteder for «Finn sted» på kartet.
/// Søket skjer på serveren i den lokale stedslisten (<see cref="LocalityDataset"/>),
/// så det som skrives sendes ikke til andre nettsteder. Finnes ikke stedet i listen,
/// spørres OpenStreetMap (Nominatim) via <see cref="IPlaceGeocoder"/>.
/// </summary>
public sealed class Stedssok(LocalityDataset localities, IPlaceGeocoder geocoder)
{
    private const int MaksTreff = 5;

    public async Task<IReadOnlyList<PlaceResult>> SøkAsync(string? tekst, CancellationToken avbryt = default)
    {
        if (!PlaceGeocoder.ValidQuery(tekst)) return [];
        var nøkkel = LocalityDataset.Normalize(tekst!);

        // Beste treff først: nøyaktig navn, så navn som starter med teksten, så navn som inneholder den.
        var treff = localities.All
            .Where(s => s.SearchKey.Contains(nøkkel))
            .Select(s => (Locality: s, Name: s.SearchKey.Split(',')[0]))
            .OrderBy(x => x.Name == nøkkel ? 0 : x.Name.StartsWith(nøkkel) ? 1 : 2)
            .Take(MaksTreff)
            .Select(x => new PlaceResult(x.Locality.Location, x.Locality.Label))
            .ToList();

        return treff.Count > 0 ? treff : await geocoder.SearchAsync(tekst!, avbryt);
    }
}
