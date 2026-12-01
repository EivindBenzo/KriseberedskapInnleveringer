namespace HeimevernetInnlevering1.Models;

/// <summary>Et behov meldt av en offentlig aktør, med posisjon på kartet.</summary>
public class Behov
{
    public int BehovID { get; init; }
    public int BehovstypeID { get; init; }
    public int RegistrertAvID { get; init; }
    public int? HendelseID { get; set; }
    public string Beskrivelse { get; set; } = string.Empty;
    public NeedPriority Prioritet { get; set; } = NeedPriority.Planned;
    public int Antall { get; set; } = 1;
    public DateTime? Frist { get; set; }
    public string Kontaktperson { get; set; } = string.Empty;
    public string Kontakttelefon { get; set; } = string.Empty;
    public decimal Breddegrad { get; init; }
    public decimal Lengdegrad { get; init; }
    /// <summary>Tillegg til ER-diagrammet: lesbart stedsnavn for punktet (f.eks. «Hamar»).</summary>
    public string Stedsnavn { get; set; } = string.Empty;
    public NeedStatus Status { get; set; } = NeedStatus.New;
    public DateTime Registrert { get; init; } = DateTime.UtcNow;

    public Behovstype? Behovstype { get; init; }
    public Bruker? RegistrertAv { get; init; }

    /// <summary>Punktet på kartet, bygget av de lagrede kolonnene.</summary>
    public Coordinate Location => Coordinate.FromStored(Breddegrad, Lengdegrad);

    /// <summary>Antall som allerede er dekket av ventende eller godtatte forespørsler (krever at Forespørsler er lastet).</summary>
    public decimal Dekket => Forespørsler
        .Where(f => f.Svar is RequestResponse.Pending or RequestResponse.Accepted)
        .Sum(f => f.Tildeling is { Fremdrift: AssignmentProgress.Completed, LevertAntall: not null } ? f.Tildeling.LevertAntall!.Value : f.Antall);
    /// <summary>Antall som faktisk er levert gjennom fullførte tildelinger.</summary>
    public decimal Levert => Forespørsler
        .Where(f => f.Tildeling is { Fremdrift: AssignmentProgress.Completed })
        .Sum(f => f.Tildeling!.LevertAntall ?? f.Antall);
    public decimal Mangler => Math.Max(0, Antall - Dekket);
    public Hendelse? Hendelse { get; set; }
    public ICollection<Forespørsel> Forespørsler { get; init; } = new List<Forespørsel>();
}
