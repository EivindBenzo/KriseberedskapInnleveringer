using Microsoft.AspNetCore.Html;

namespace HeimevernetInnlevering1.Services.Overview;

/// <summary>Small helpers shared by the profile page and its role overview partials: icons and relative times.</summary>
public static class OverviewHtml
{
    private const int MinutesPerHour = 60;
    private const int HoursPerDay = 24;
    private const int DefaultIconSize = 20;

    /// <summary>SVG path data for a named icon. Unknown names get a box icon.</summary>
    private static string IconPaths(string name) => name switch
    {
        "alarm" or "warning" => "<path d=\"M10.3 3.9 1.8 18a2 2 0 0 0 1.7 3h17a2 2 0 0 0 1.7-3L13.7 3.9a2 2 0 0 0-3.4 0z\"/><path d=\"M12 9v4M12 17h.01\"/>",
        "layers" => "<path d=\"m12 3 9 5-9 5-9-5z\"/><path d=\"m3 13 9 5 9-5\"/>",
        "hammer" => "<path d=\"M12 3v18M5 21h14M5 8h14M7 8l-3 6h6zM17 8l-3 6h6z\"/>",
        "chat" or "mail" => "<path d=\"M4 5h16v12H8l-4 4z\"/>",
        "clipboard" or "doc" => "<rect x=\"5\" y=\"4\" width=\"14\" height=\"17\" rx=\"2\"/><path d=\"M9 9h6M9 13h6M9 17h4\"/>",
        "shield" => "<path d=\"M12 3 4 6v6c0 5 3.500 8 8 9 4.500-1 8-4 8-9V6z\"/><path d=\"m9 12 2 2 4-4\"/>",
        "truck" => "<path d=\"M2 6h11v10H2zM13 9h4l4 4v3h-8\"/><circle cx=\"7\" cy=\"18\" r=\"2\"/><circle cx=\"17\" cy=\"18\" r=\"2\"/>",
        "check" => "<circle cx=\"12\" cy=\"12\" r=\"9\"/><path d=\"m8 12 3 3 5-6\"/>",
        "refresh" => "<path d=\"M20 12a8 8 0 1 1-3-6.200M20 4v5h-5\"/>",
        "signal" => "<path d=\"M12 3s7 6 7 12a7 7 0 0 1-14 0c0-6 7-12 7-12z\"/>",
        "pin" => "<path d=\"M12 21s7-6.200 7-12a7 7 0 0 0-14 0c0 5.800 7 12 7 12z\"/><circle cx=\"12\" cy=\"9\" r=\"2.500\"/>",
        "map" => "<path d=\"M9 4 3 6v14l6-2 6 2 6-2V4l-6 2z\"/><path d=\"M9 4v14M15 6v14\"/>",
        "users" => "<circle cx=\"9\" cy=\"8\" r=\"3.500\"/><path d=\"M2 20c0-3.500 3-6 7-6s7 2.500 7 6M16 4a3.500 3.500 0 0 1 0 7M18 14c2.500.6 4 2.700 4 6\"/>",
        "plus" => "<path d=\"M12 5v14M5 12h14\"/>",
        _ => "<path d=\"M21 8 12 3 3 8v8l9 5 9-5z\"/><path d=\"m3 8 9 5 9-5M12 13v8\"/>"
    };

    /// <summary>A ready-made SVG icon. The paths are fixed strings in this file; no user text is inserted.</summary>
    public static IHtmlContent Svg(string name, int size = DefaultIconSize) => new HtmlString(
        $"<svg viewBox=\"0 0 24 24\" width=\"{size}\" height=\"{size}\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"1.8\" stroke-linecap=\"round\" stroke-linejoin=\"round\" aria-hidden=\"true\">{IconPaths(name)}</svg>");

    /// <summary>Picks an icon name from the text of a row (usually a resource or need type).</summary>
    public static string IconFor(string? text)
    {
        var s = (text ?? string.Empty).ToLowerInvariant();
        if (s.Contains("strøm") || s.Contains("generator")) return "alarm";
        if (s.Contains("kjøretøy") || s.Contains("transport") || s.Contains("brann")) return "truck";
        if (s.Contains("personell") || s.Contains("mann")) return "users";
        if (s.Contains("vann") || s.Contains("mat")) return "signal";
        return "box";
    }

    /// <summary>Relative time such as "5 min siden"; falls back to a date after one day.</summary>
    public static string Ago(DateTime? time)
    {
        if (time is null) return "";
        var age = DateTime.UtcNow - time.Value;
        if (age.TotalMinutes < 1) return "nå";
        if (age.TotalMinutes < MinutesPerHour) return $"{(int)age.TotalMinutes} min siden";
        if (age.TotalHours < HoursPerDay) return $"{(int)age.TotalHours} t siden";
        return time.Value.ToLocalTime().ToString("dd.MM HH:mm");
    }
}
