using System.ComponentModel.DataAnnotations;
using HeimevernetInnlevering1.Models;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace HeimevernetInnlevering1.Controllers;

/// <summary>Skjemaet for å registrere eller redigere en ressurs (tabellen Ressurs).</summary>
public class RessursSkjemaViewModel : IValidatableObject
{
    /// <summary>Kortest og lengst tillatte navn på en ny ressurstype (tegn).</summary>
    public const int MinNewTypeLength = 2;
    public const int MaxNewTypeLength = 100;

    [Required(ErrorMessage = "Ressursnavn er påkrevd")]
    [StringLength(150, MinimumLength = 2, ErrorMessage = "Ressursnavn må være mellom 2 og 150 tegn")]
    public string Navn { get; set; } = string.Empty;

    /// <summary>Verdien i nedtrekkslisten som betyr at brukeren skriver inn en ny type selv.</summary>
    public const string AnnenType = "__annen__";

    [Required(ErrorMessage = "Velg en ressurstype")]
    public string Ressurstype { get; set; } = string.Empty;

    /// <summary>Navn på en ny ressurstype når typen ikke finnes i listen (Ressurstype = AnnenType).</summary>
    [StringLength(MaxNewTypeLength, ErrorMessage = "Ressurstypen kan ha høyst 100 tegn")]
    public string? NyRessurstype { get; set; }

    [StringLength(1000, ErrorMessage = "Beskrivelsen kan ha høyst 1000 tegn.")]
    public string? Beskrivelse { get; set; }

    [Range(typeof(decimal), "0.01", "1000000", ErrorMessage = "Antall må være større enn 0.")]
    public decimal Antall { get; set; } = 1;

    [Required(ErrorMessage = "Oppgi enhet, for eksempel stk, L eller kg")]
    [StringLength(20, ErrorMessage = "Enheten kan ha høyst 20 tegn")]
    public string Enhet { get; set; } = "stk";

    public bool ErForbruksvare { get; set; }

    [Required(ErrorMessage = "Oppgi når ressursen er tilgjengelig fra")]
    [DataType(DataType.Date)]
    public DateOnly? TilgjengeligFra { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);

    [DataType(DataType.Date)]
    public DateOnly? TilgjengeligTil { get; set; }

    [Required(ErrorMessage = "Oppgi kontaktperson")]
    [StringLength(150, ErrorMessage = "Kontaktperson kan ha høyst 150 tegn")]
    public string Kontaktperson { get; set; } = string.Empty;

    [Required(ErrorMessage = "Oppgi kontakttelefon")]
    [Phone(ErrorMessage = "Ugyldig telefonnummer")]
    [StringLength(20, ErrorMessage = "Telefonnummeret kan ha høyst 20 tegn")]
    public string Kontakttelefon { get; set; } = string.Empty;

    /// <summary>Settes av serveren ut fra punktet i kartet (stoler ikke på det nettleseren sender).</summary>
    [ValidateNever]
    public string Stedsnavn { get; set; } = string.Empty;

    [Required(ErrorMessage = "Klikk i kartet for å velge plassering")]
    [Range(-90, 90, ErrorMessage = "Breddegrad må være mellom -90 og 90")]
    public double? Breddegrad { get; set; }

    [Required(ErrorMessage = "Klikk i kartet for å velge plassering")]
    [Range(-180, 180, ErrorMessage = "Lengdegrad må være mellom -180 og 180")]
    public double? Lengdegrad { get; set; }

    /// <summary>Punktet brukeren valgte i kartet, eller null når kartet ikke er brukt.</summary>
    public Coordinate? Location =>
        Breddegrad is { } lat && Lengdegrad is { } lng ? new Coordinate(lat, lng) : null;

    /// <summary>Regler som avhenger av flere felt, og som attributtene alene ikke kan uttrykke.</summary>
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Ressurstype == AnnenType)
        {
            // Brukeren har valgt «Annen type …» og må skrive inn navnet selv.
            var name = NyRessurstype?.Trim() ?? string.Empty;
            if (name.Length is < MinNewTypeLength or > MaxNewTypeLength || !name.Any(char.IsLetter))
                yield return new ValidationResult($"Skriv inn ressurstypen ({MinNewTypeLength}–{MaxNewTypeLength} tegn).",
                    [nameof(NyRessurstype)]);
        }
        if (TilgjengeligFra is { } from && TilgjengeligTil is { } to && to < from)
            yield return new ValidationResult("«Tilgjengelig til» kan ikke være før «tilgjengelig fra».",
                [nameof(TilgjengeligTil)]);
        if (Location is { } point && !point.IsValid)
            yield return new ValidationResult("Klikk i kartet for å velge plassering.", [nameof(Breddegrad)]);
    }
}

/// <summary>Skjemaet der en offentlig aktør melder et behov (tabellen Behov).</summary>
public class BehovSkjemaViewModel : IValidatableObject
{
    /// <summary>Verdien i nedtrekkslista for «Annen type …», der brukeren skriver inn behovstypen selv.</summary>
    public const int AnnenType = -1;

    /// <summary>Verdien i nedtrekkslista som betyr at ingen behovstype er valgt.</summary>
    public const int NoTypeSelected = 0;

    /// <summary>Kortest og lengst tillatte navn på en ny behovstype (tegn).</summary>
    public const int MinNewTypeLength = 2;
    public const int MaxNewTypeLength = 100;

    /// <summary>Hvor mange minutter en frist kan ligge bak i tid før den regnes som utløpt (klokkeforskjell mellom nettleser og server).</summary>
    public const int DeadlineToleranceMinutes = 5;

    [Range(AnnenType, int.MaxValue, ErrorMessage = "Velg en behovstype")]
    public int BehovstypeID { get; set; }

    [StringLength(MaxNewTypeLength, ErrorMessage = "Behovstypen kan ha høyst 100 tegn")]
    public string? NyBehovstype { get; set; }

    public int? HendelseID { get; set; }

    [Required(ErrorMessage = "Beskriv behovet")]
    [StringLength(2000, MinimumLength = 10, ErrorMessage = "Beskrivelsen må være mellom 10 og 2000 tegn")]
    public string Beskrivelse { get; set; } = string.Empty;

    public NeedPriority Prioritet { get; set; } = NeedPriority.Planned;

    [Range(1, 10000, ErrorMessage = "Antall må være mellom 1 og 10000")]
    public int Antall { get; set; } = 1;

    [DataType(DataType.DateTime)]
    public DateTime? Frist { get; set; }

    [Required(ErrorMessage = "Oppgi kontaktperson")]
    [StringLength(150)]
    public string Kontaktperson { get; set; } = string.Empty;

    [Required(ErrorMessage = "Oppgi kontakttelefon")]
    [Phone(ErrorMessage = "Ugyldig telefonnummer")]
    [StringLength(20)]
    public string Kontakttelefon { get; set; } = string.Empty;

    [ValidateNever]
    public string Stedsnavn { get; set; } = string.Empty;

    [Required(ErrorMessage = "Klikk i kartet for å velge hvor behovet er")]
    [Range(-90, 90)]
    public double? Breddegrad { get; set; }

    [Required(ErrorMessage = "Klikk i kartet for å velge hvor behovet er")]
    [Range(-180, 180)]
    public double? Lengdegrad { get; set; }

    /// <summary>Punktet brukeren valgte i kartet, eller null når kartet ikke er brukt.</summary>
    public Coordinate? Location =>
        Breddegrad is { } lat && Lengdegrad is { } lng ? new Coordinate(lat, lng) : null;

    /// <summary>Regler som avhenger av flere felt, og som attributtene alene ikke kan uttrykke.</summary>
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (BehovstypeID == NoTypeSelected)
            yield return new ValidationResult("Velg en behovstype", [nameof(BehovstypeID)]);
        else if (BehovstypeID == AnnenType)
        {
            // Brukeren har valgt «Annen type …» og må skrive inn navnet selv.
            var name = NyBehovstype?.Trim() ?? string.Empty;
            if (name.Length is < MinNewTypeLength or > MaxNewTypeLength || !name.Any(char.IsLetter))
                yield return new ValidationResult($"Skriv inn behovstypen ({MinNewTypeLength}–{MaxNewTypeLength} tegn).",
                    [nameof(NyBehovstype)]);
        }
        if (Frist is DateTime deadline && Services.NorwegianTime.ToUtc(deadline) < DateTime.UtcNow.AddMinutes(-DeadlineToleranceMinutes))
            yield return new ValidationResult("Fristen kan ikke være tilbake i tid.", [nameof(Frist)]);
    }
}

/// <summary>Skjemaet der kriseledelsen oppretter en hendelse (tabellen Hendelse).</summary>
public class HendelseSkjemaViewModel
{
    [Required(ErrorMessage = "Gi hendelsen et navn")]
    [StringLength(150, MinimumLength = 3, ErrorMessage = "Navnet må være mellom 3 og 150 tegn")]
    public string Navn { get; set; } = string.Empty;

    [StringLength(2000)]
    public string? Beskrivelse { get; set; }

    [Required(ErrorMessage = "Oppgi område")]
    [StringLength(150)]
    public string Område { get; set; } = string.Empty;

    [Required(ErrorMessage = "Oppgi starttidspunkt")]
    [DataType(DataType.DateTime)]
    public DateTime? Starttidspunkt { get; set; } = DateTime.Now;

    public IncidentPriority Prioritet { get; set; } = IncidentPriority.Medium;

    public IncidentStatus Status { get; set; } = IncidentStatus.Active;

    [Range(-90, 90, ErrorMessage = "Breddegrad må være mellom -90 og 90")]
    public double? Breddegrad { get; set; }

    [Range(-180, 180, ErrorMessage = "Lengdegrad må være mellom -180 og 180")]
    public double? Lengdegrad { get; set; }

    /// <summary>Punktet hendelsen gjelder, eller null når kartet ikke er brukt.</summary>
    public Coordinate? Location =>
        Breddegrad is { } lat && Lengdegrad is { } lng ? new Coordinate(lat, lng) : null;
}
