namespace HeimevernetInnlevering1.Models;

/// <summary>
/// En ressurs en ressursleverandør stiller til disposisjon, med posisjon på kartet.
/// Status lagres (bevisst unntak fra 3NF, se rapporten) slik at kart og lister kan filtrere raskt.
/// </summary>
public class Ressurs
{
    public int RessursID { get; init; }
    public int RessurstypeID { get; set; }
    public int EierID { get; init; }
    public string Navn { get; set; } = string.Empty;
    public string? Beskrivelse { get; set; }
    /// <summary>Total beholdning som eieren stiller til rådighet, for eksempel 3 biler eller 2 liter vann.</summary>
    public decimal Antall { get; set; } = 1;
    /// <summary>Beholdning som er holdt av i aktive forespørsler eller tildelinger.</summary>
    public decimal ReservertAntall { get; set; }
    public string Enhet { get; set; } = "stk";
    /// <summary>Forbruksvarer trekkes fra beholdningen når oppdraget er fullført.</summary>
    public bool ErForbruksvare { get; set; }
    public DateOnly TilgjengeligFra { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public DateOnly? TilgjengeligTil { get; set; }
    public string Kontaktperson { get; set; } = string.Empty;
    public string Kontakttelefon { get; set; } = string.Empty;
    public decimal Breddegrad { get; set; }
    public decimal Lengdegrad { get; set; }
    /// <summary>Tillegg til ER-diagrammet: lesbart stedsnavn for punktet.</summary>
    public string Stedsnavn { get; set; } = string.Empty;
    public ResourceStatus Status { get; set; } = ResourceStatus.PendingVerification;
    public DateTime Registrert { get; init; } = DateTime.UtcNow;

    public Ressurstype? Ressurstype { get; set; }
    public Bruker? Eier { get; init; }
    public ICollection<Verifisering> Verifiseringer { get; init; } = new List<Verifisering>();
    public ICollection<Forespørsel> Forespørsler { get; init; } = new List<Forespørsel>();

    public decimal TilgjengeligAntall => Antall - ReservertAntall;

    /// <summary>Punktet på kartet, bygget av de lagrede kolonnene.</summary>
    public Coordinate Location => Coordinate.FromStored(Breddegrad, Lengdegrad);
}

/// <summary>En kontroll av en ressurs. Siste godkjenning avgjør om ressursen kan forespørres.</summary>
public class Verifisering
{
    public int VerifiseringID { get; init; }
    public int RessursID { get; init; }
    public int VerifisertAvID { get; init; }
    public DateTime Tidspunkt { get; init; } = DateTime.UtcNow;
    public VerificationResult Resultat { get; init; } = VerificationResult.Approved;
    public string? Begrunnelse { get; init; }

    public Ressurs? Ressurs { get; init; }
    public Bruker? VerifisertAv { get; init; }
}
