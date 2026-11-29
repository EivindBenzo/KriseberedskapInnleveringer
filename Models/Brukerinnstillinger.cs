namespace HeimevernetInnlevering1.Models;

/// <summary>
/// Små innstillinger per bruker (festede hendelser, hovedhendelse, sist aktiv osv.) lagres i Identity-tabellen
/// BrukerToken med LoginProvider = «Profil». Navnene samles her så de ikke skrives på flere måter.
/// </summary>
public static class Brukerinnstillinger
{
    public const string Provider = "Profil";
    public const string FestetHendelser = "FestetHendelser";
    public const string Hovedhendelse = "Hovedhendelse";
    public const string SistAktiv = "SistAktiv";

    /// <summary>Festede hendelser lagres som en kommaliste med id-er, f.eks. «3,7».</summary>
    public static List<int> LesIdListe(string? tekst) =>
        (tekst ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToList();
}
