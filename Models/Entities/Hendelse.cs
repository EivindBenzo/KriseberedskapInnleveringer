namespace HeimevernetInnlevering1.Models;

/// <summary>En krisehendelse (f.eks. flom). Behov kan knyttes til en hendelse (0..1 – 0..*).</summary>
public class Hendelse
{
    public int HendelseID { get; init; }
    public int OpprettetAvID { get; init; }
    public string Navn { get; set; } = string.Empty;
    public string? Beskrivelse { get; set; }
    public string Område { get; set; } = string.Empty;
    public DateTime Starttidspunkt { get; set; } = DateTime.UtcNow;
    public IncidentStatus Status { get; set; } = IncidentStatus.Active;
    public IncidentPriority Prioritet { get; set; } = IncidentPriority.Medium;
    public decimal? Breddegrad { get; set; }
    public decimal? Lengdegrad { get; set; }

    public Bruker? OpprettetAv { get; init; }
    public ICollection<Behov> Behov { get; init; } = new List<Behov>();

    /// <summary>Punktet på kartet, eller null når hendelsen ikke har fått en plassering.</summary>
    public Coordinate? Location => Breddegrad is { } latitude && Lengdegrad is { } longitude
        ? Coordinate.FromStored(latitude, longitude)
        : null;
}
