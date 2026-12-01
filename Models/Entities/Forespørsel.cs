namespace HeimevernetInnlevering1.Models;

/// <summary>
/// Dispatch spør en ressursleverandør om å bruke en ressurs på et behov.
/// Ressursen kan først tildeles når leverandøren har svart «godtatt».
/// </summary>
public class Forespørsel
{
    public int ForespørselID { get; init; }
    public int BehovID { get; init; }
    public int RessursID { get; init; }
    public int SendtAvID { get; init; }
    public decimal Antall { get; init; } = 1;
    public DateTime Sendt { get; init; } = DateTime.UtcNow;
    public RequestResponse Svar { get; set; } = RequestResponse.Pending;
    public DateTime? Svart { get; set; }

    public Behov? Behov { get; init; }
    public Ressurs? Ressurs { get; init; }
    public Bruker? SendtAv { get; init; }
    public Tildeling? Tildeling { get; set; }
}

/// <summary>En godtatt forespørsel som er gjort om til et oppdrag (1–0..1, ForespørselID er unik).</summary>
public class Tildeling
{
    public int TildelingID { get; init; }
    public int ForespørselID { get; init; }
    public DateTime Tildelt { get; init; } = DateTime.UtcNow;
    public AssignmentProgress Fremdrift { get; set; } = AssignmentProgress.Confirmed;
    public DateTime SistOppdatert { get; set; } = DateTime.UtcNow;
    public DateTime? Fullført { get; set; }
    public DateTime? ForventetFremme { get; set; }
    public string? Mottakskontakt { get; set; }
    public DateTime? OverleveringBekreftet { get; set; }
    public decimal? LevertAntall { get; set; }
    public string? Avvik { get; set; }

    public Forespørsel? Forespørsel { get; init; }
}

/// <summary>
/// Tillegg til ER-diagrammet: logg over viktige handlinger (hvem, hva, når og hvorfor),
/// brukt til historikken på ressurser, forespørsler og tildelinger.
/// </summary>
public class Hendelseslogg
{
    public long LoggID { get; init; }
    public int? HendelseID { get; init; }
    public int? RessursID { get; init; }
    public int? BehovID { get; init; }
    public int? ForespørselID { get; init; }
    public int UtførtAvID { get; init; }
    public DateTime Tidspunkt { get; init; } = DateTime.UtcNow;
    public AuditAction Handling { get; init; }
    public string Begrunnelse { get; init; } = string.Empty;

    public Hendelse? Hendelse { get; init; }
}

/// <summary>Direkte melding mellom to registrerte operative brukere.</summary>
public class Melding
{
    public long MeldingID { get; init; }
    public int SendtAvID { get; init; }
    public int MottakerID { get; init; }
    public string Emne { get; init; } = string.Empty;
    public string Innhold { get; init; } = string.Empty;
    public DateTime Sendt { get; init; } = DateTime.UtcNow;
    public DateTime? Lest { get; set; }

    public Bruker? SendtAv { get; init; }
    public Bruker? Mottaker { get; init; }
}
