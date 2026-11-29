using System.Text.Encodings.Web;

namespace HeimevernetInnlevering1.Models;

/// <summary>
/// Lager HTML-en til detaljpanelet som åpnes når man trykker på en markør i kartet.
/// Ligger for seg selv fordi den er ren tekstbygging og ikke trenger noe fra kontrolleren.
/// </summary>
public static class KartPanel
{
    /// <summary>
    /// Innholdet i detaljpanelet som åpnes når en markør velges: overskrift, kort sammendrag og tre faner
    /// (Oversikt, Handlinger, Status). All tekst kodes (encoded) her på serveren; kart.js bytter fane og legger til avstand.
    /// </summary>
    public static string Lag(HtmlEncoder html, string kicker, string tittel, string ikon, bool akutt,
        string sted, string? kontakt, string? telefon, IEnumerable<(string Tekst, string Type)> merker,
        IEnumerable<(string Etikett, string? Verdi)> oversikt, string? beskrivelse,
        IEnumerable<(string Etikett, string? Verdi)> status, double lat, double lng, string lenke, string lenkeTekst,
        string? foresporselLenke, string hint)
    {
        string E(string? s) => html.Encode(s ?? "");
        string Rader(IEnumerable<(string Etikett, string? Verdi)> rader) =>
            string.Concat(rader.Where(r => !string.IsNullOrWhiteSpace(r.Verdi?.Trim())).Select(r => $"<div><dt>{E(r.Etikett)}</dt><dd>{E(r.Verdi)}</dd></div>"));
        var chips = string.Concat(merker.Select(m => $"<span class=\"mp-chip is-{m.Type}\">{E(m.Tekst)}</span>"));
        var tel = new string((telefon ?? "").Where(c => char.IsDigit(c) || c == '+').ToArray());
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        var rute = $"https://www.google.com/maps/dir/?api=1&destination={lat.ToString(inv)},{lng.ToString(inv)}&travelmode=driving";
        string Handling(string href, string svg, string tekst, string attr = "") =>
            $"<a class=\"mp-action\" href=\"{E(href)}\" {attr}><svg viewBox=\"0 0 24 24\" width=\"22\" height=\"22\" aria-hidden=\"true\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"2\" stroke-linecap=\"round\" stroke-linejoin=\"round\">{svg}</svg><span>{E(tekst)}</span><i aria-hidden=\"true\">›</i></a>";
        var handlinger = Handling(rute, "<path d=\"M5 20v-6a4 4 0 0 1 4-4h10\"/><path d=\"m15 5 4 5-4 5\"/>", "Veibeskrivelse", "target=\"_blank\" rel=\"noopener noreferrer\" data-primary")
            + (tel.Length > 0 ? Handling("tel:" + tel, "<path d=\"M5 4h4l2 5-2.5 1.5a11 11 0 0 0 5 5L15 13l5 2v4a2 2 0 0 1-2 2A16 16 0 0 1 3 6a2 2 0 0 1 2-2z\"/>", akutt ? "Ring kontakt" : "Ring eier")
                                 + Handling("sms:" + tel, "<path d=\"M4 5h16v11H9l-5 4z\"/>", "Send melding") : "")
            + (string.IsNullOrEmpty(lenkeTekst) ? "" : Handling(lenke, "<circle cx=\"12\" cy=\"12\" r=\"9\"/><path d=\"M12 11v5M12 8h.01\"/>", lenkeTekst))
            + (foresporselLenke is null ? "" : Handling(foresporselLenke, "<rect x=\"4\" y=\"4\" width=\"16\" height=\"16\" rx=\"2\"/><path d=\"M12 8v8M8 12h8\"/>", "Opprett forespørsel"))
            + Handling(lenke, "<circle cx=\"6\" cy=\"12\" r=\"2.5\"/><circle cx=\"18\" cy=\"6\" r=\"2.5\"/><circle cx=\"18\" cy=\"18\" r=\"2.5\"/><path d=\"m8.3 10.9 7.4-3.8M8.3 13.1l7.4 3.8\"/>", "Del lenke", "data-share");
        return $"<div class=\"mp-head{(akutt ? " is-urgent" : "")}\"><span class=\"mp-icon\"><img src=\"{E(ikon)}\" alt=\"\" width=\"30\" height=\"30\" /></span>" +
               $"<div><span class=\"mp-kicker\">{E(kicker)}</span><strong class=\"mp-title\">{E(tittel)}</strong></div></div>" +
               "<div class=\"mp-body\">" +
               "<div class=\"mp-summary\">" +
               $"<p class=\"mp-line mp-place\"><svg viewBox=\"0 0 24 24\" width=\"20\" height=\"20\" aria-hidden=\"true\"><path fill=\"currentColor\" d=\"M12 2a7 7 0 0 0-7 7c0 5 7 13 7 13s7-8 7-13a7 7 0 0 0-7-7zm0 9.5A2.5 2.5 0 1 1 12 6.5a2.5 2.5 0 0 1 0 5z\"/></svg><span>{E(sted)}</span></p>" +
               (string.IsNullOrWhiteSpace(kontakt) && tel.Length == 0 ? "" :
                   $"<p class=\"mp-line mp-contact\"><svg viewBox=\"0 0 24 24\" width=\"20\" height=\"20\" aria-hidden=\"true\"><circle cx=\"12\" cy=\"8\" r=\"4\" fill=\"currentColor\"/><path d=\"M4 21c0-4.4 3.6-7 8-7s8 2.6 8 7z\" fill=\"currentColor\"/></svg><span>{E(string.Join(" · ", new[] { kontakt, telefon }.Where(x => !string.IsNullOrWhiteSpace(x))))}</span></p>") +
               $"<div class=\"mp-chips\">{chips}<!--chips--></div></div>" +
               "<div class=\"mp-tabs\" role=\"tablist\"><button type=\"button\" role=\"tab\" data-tab=\"oversikt\" aria-selected=\"true\">Oversikt</button>" +
               "<button type=\"button\" role=\"tab\" data-tab=\"handlinger\" aria-selected=\"false\">Handlinger</button>" +
               "<button type=\"button\" role=\"tab\" data-tab=\"status\" aria-selected=\"false\">Status</button></div>" +
               $"<div class=\"mp-pane\" data-pane=\"oversikt\" role=\"tabpanel\"><dl class=\"mp-facts\">{Rader(oversikt)}</dl>" +
               (string.IsNullOrWhiteSpace(beskrivelse) ? "" : $"<p class=\"mp-desc\">{E(beskrivelse)}</p>") +
               "<p class=\"mp-distance\" hidden></p></div>" +
               $"<div class=\"mp-pane\" data-pane=\"handlinger\" role=\"tabpanel\" hidden><p class=\"mp-hint\"><svg viewBox=\"0 0 24 24\" width=\"22\" height=\"22\" aria-hidden=\"true\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"2\" stroke-linecap=\"round\"><circle cx=\"12\" cy=\"12\" r=\"9\"/><path d=\"M12 11v5M12 8h.01\"/></svg>{E(hint)}</p><div class=\"mp-actions\">{handlinger}</div></div>" +
               $"<div class=\"mp-pane\" data-pane=\"status\" role=\"tabpanel\" hidden><dl class=\"mp-facts\">{Rader(status)}</dl></div>" +
               "</div>";
    }
}
