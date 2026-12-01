using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using HeimevernetInnlevering1.Models;

namespace HeimevernetInnlevering1.Services;

public sealed class GeocodingOptions
{
    public bool Enabled { get; set; } = true;
    public string BaseUrl { get; set; } = "https://nominatim.openstreetmap.org/";
    public string UserAgent { get; set; } =
        "KriseberedskapInnleveringer/1.0 (+https://github.com/EivindBenzo/KriseberedskapInnleveringer)";
    public int TimeoutSeconds { get; set; } = 3;
}

public record PlaceResult(Coordinate Location, string Label);

public interface IPlaceGeocoder
{
    Task<string> ReverseAsync(Coordinate point, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PlaceResult>> SearchAsync(string query, CancellationToken cancellationToken = default);
}

// One singleton owns the cache and the zero-queue gate, including across users and endpoints.
public sealed class PlaceGeocoder : IPlaceGeocoder, IDisposable
{
    private const int CacheSizeLimit = 512;
    private const int MaxSearchResults = 5;
    /// <summary>Svar fra Nominatim som er større enn dette (byte) forkastes.</summary>
    private const int MaxResponseBytes = 65536;
    private const int ReadBufferBytes = 4096;
    private const int MaxJsonDepth = 32;
    private const int MaxLabelLength = 200;
    private const int MinQueryLength = 2;
    private const int MaxQueryLength = 120;
    private const int MinTimeoutSeconds = 1;
    private const int MaxTimeoutSeconds = 5;
    /// <summary>Et reverse-treff lenger unna enn dette (km) fra punktet brukes ikke som navn.</summary>
    private const double MaxReverseMatchKm = 1;
    private const int ReverseZoomLevel = 18;
    private static readonly TimeSpan MinRequestSpacing = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan HitCacheLifetime = TimeSpan.FromHours(24);
    private static readonly TimeSpan MissCacheLifetime = TimeSpan.FromSeconds(30);

    private readonly HttpClient _http;
    private readonly GeocodingOptions _options;
    private readonly Uri? _baseUri;
    private readonly MemoryCache _cache = new(new MemoryCacheOptions { SizeLimit = CacheSizeLimit });
    private readonly SemaphoreSlim _gate = new(1, 1);
    private long _lastRequest;
    private bool _hasRequested;

    public PlaceGeocoder(HttpClient http, IOptions<GeocodingOptions> options)
    {
        _http = http;
        _options = options.Value;
        if (Uri.TryCreate(_options.BaseUrl, UriKind.Absolute, out var uri)
            && uri.Scheme == Uri.UriSchemeHttps && string.IsNullOrEmpty(uri.UserInfo)
            && string.IsNullOrEmpty(uri.Query) && string.IsNullOrEmpty(uri.Fragment))
            _baseUri = new Uri(uri.AbsoluteUri.TrimEnd('/') + "/");
    }

    public static bool ValidPoint(Coordinate point) =>
        double.IsFinite(point.Latitude) && double.IsFinite(point.Longitude) && point.IsValid;

    /// <summary>For skjemafelt som kan mangle: begge verdiene må finnes og utgjøre et gyldig punkt.</summary>
    public static bool ValidPoint(double? latitude, double? longitude) =>
        latitude is double lat && longitude is double lng && ValidPoint(new Coordinate(lat, lng));

    public static string CoordinateLabel(Coordinate point) => point.ToString();

    public static bool ValidQuery(string? query) =>
        query is not null && query.Trim().Length is >= MinQueryLength and <= MaxQueryLength && !query.Any(char.IsControl);

    public async Task<string> ReverseAsync(Coordinate point, CancellationToken cancellationToken = default)
    {
        if (!ValidPoint(point)) throw new ArgumentOutOfRangeException(nameof(point));
        var fallback = CoordinateLabel(point);
        var query = $"lat={point.Latitude.ToString("R", CultureInfo.InvariantCulture)}&lon={point.Longitude.ToString("R", CultureInfo.InvariantCulture)}";
        var key = "reverse:" + query;
        if (_cache.TryGetValue<string>(key, out var cached)) return cached!;
        using var json = await RequestAsync($"reverse?format=jsonv2&addressdetails=1&zoom={ReverseZoomLevel}&{query}", cancellationToken);
        var label = json is null ? null : ReverseLabel(json.RootElement, point);
        var result = label ?? NorwegianPlaces.Describe(point) ?? fallback;
        _cache.Set(key, result, new MemoryCacheEntryOptions().SetSize(1)
            .SetAbsoluteExpiration(label is null ? MissCacheLifetime : HitCacheLifetime));
        return result;
    }

    public async Task<IReadOnlyList<PlaceResult>> SearchAsync(string query, CancellationToken cancellationToken = default)
    {
        if (!ValidQuery(query)) return Array.Empty<PlaceResult>();
        query = query.Trim();
        var key = "search:" + query.ToUpperInvariant();
        if (_cache.TryGetValue<PlaceResult[]>(key, out var cached)) return cached!;
        using var json = await RequestAsync(
            $"search?format=jsonv2&addressdetails=1&limit={MaxSearchResults}&q={Uri.EscapeDataString(query)}", cancellationToken);
        var results = new List<PlaceResult>();
        if (json?.RootElement.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in json.RootElement.EnumerateArray().Take(MaxSearchResults))
            {
                if (TryPoint(item, out var point) && Plain(Text(item, "display_name")) is { } label)
                    results.Add(new PlaceResult(point, label));
            }
        }
        var array = results.ToArray();
        _cache.Set(key, array, new MemoryCacheEntryOptions().SetSize(1)
            .SetAbsoluteExpiration(array.Length == 0 ? MissCacheLifetime : HitCacheLifetime));
        return array;
    }

    private async Task<JsonDocument?> RequestAsync(string relativeUrl, CancellationToken cancellationToken)
    {
        if (!_options.Enabled || _baseUri is null || !await _gate.WaitAsync(0, cancellationToken))
            return null;
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(_options.TimeoutSeconds, MinTimeoutSeconds, MaxTimeoutSeconds)));
            // Space request starts by at least one second; no callers queue behind this work.
            if (_hasRequested)
            {
                var delay = MinRequestSpacing - Stopwatch.GetElapsedTime(_lastRequest);
                while (delay > TimeSpan.Zero)
                {
                    await Task.Delay(TimeSpan.FromMilliseconds(Math.Ceiling(delay.TotalMilliseconds)), timeout.Token);
                    delay = MinRequestSpacing - Stopwatch.GetElapsedTime(_lastRequest);
                }
            }
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(_baseUri, relativeUrl));
            if (string.IsNullOrWhiteSpace(_options.UserAgent)
                || !request.Headers.UserAgent.TryParseAdd(_options.UserAgent)) return null;
            _lastRequest = Stopwatch.GetTimestamp();
            _hasRequested = true;
            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if (!response.IsSuccessStatusCode || response.Content.Headers.ContentLength > MaxResponseBytes) return null;
            await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
            using var body = new MemoryStream();
            var buffer = new byte[ReadBufferBytes];
            int count;
            while ((count = await stream.ReadAsync(buffer, timeout.Token)) > 0)
            {
                if (body.Length + count > MaxResponseBytes) return null;
                body.Write(buffer, 0, count);
            }
            return JsonDocument.Parse(body.ToArray(), new JsonDocumentOptions { MaxDepth = MaxJsonDepth });
        }
        catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException or JsonException or IOException)
        {
            return null;
        }
        finally
        {
            _gate.Release();
        }
    }

    private static string? ReverseLabel(JsonElement root, Coordinate requested)
    {
        // Nominatim can return a distant city's nearest object for offshore points.
        if (!TryPoint(root, out var found) || requested.DistanceKmTo(found) > MaxReverseMatchKm
            || !root.TryGetProperty("address", out var address) || address.ValueKind != JsonValueKind.Object)
            return null;
        var road = Text(address, "road") ?? Text(address, "pedestrian") ?? Text(address, "footway");
        var locality = Text(address, "village") ?? Text(address, "town") ?? Text(address, "city")
            ?? Text(address, "hamlet") ?? Text(address, "municipality");
        var street = road is null ? null : string.Join(" ", new[] { road, Text(address, "house_number") }.Where(x => x is not null));
        return Plain(string.Join(", ", new[] { street, locality }.Where(x => !string.IsNullOrWhiteSpace(x))));
    }

    private static string? Text(JsonElement root, string property) =>
        root.ValueKind == JsonValueKind.Object && root.TryGetProperty(property, out var value)
        && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static bool TryPoint(JsonElement root, out Coordinate point)
    {
        point = default;
        if (!double.TryParse(Text(root, "lat"), NumberStyles.Float, CultureInfo.InvariantCulture, out var lat)
            || !double.TryParse(Text(root, "lon"), NumberStyles.Float, CultureInfo.InvariantCulture, out var lng))
            return false;
        point = new Coordinate(lat, lng);
        return ValidPoint(point);
    }

    private static string? Plain(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var insideTag = false;
        var characters = new List<char>(MaxLabelLength);
        foreach (var character in value)
        {
            if (character == '<') insideTag = true;
            else if (character == '>') insideTag = false;
            else if (!insideTag && !char.IsControl(character)) characters.Add(character);
            if (characters.Count == MaxLabelLength) break;
        }
        var plain = new string(characters.ToArray()).Trim();
        return plain.Length == 0 ? null : plain[..Math.Min(plain.Length, MaxLabelLength)];
    }

    public void Dispose()
    {
        _http.Dispose();
        _cache.Dispose();
        _gate.Dispose();
    }
}
