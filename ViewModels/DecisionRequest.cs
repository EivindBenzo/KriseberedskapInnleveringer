using System.ComponentModel.DataAnnotations;

namespace HeimevernetInnlevering1.ViewModels;

/// <summary>Skjemaet for å skrive en operativ beslutning inn i hendelsesloggen.</summary>
public sealed class DecisionRequest
{
    /// <summary>Lengste beslutning som godtas (tegn).</summary>
    public const int MaxNoteLength = 1000;

    [Required(ErrorMessage = "Beslutningen må ha mellom 1 og 1000 tegn.")]
    [StringLength(MaxNoteLength, ErrorMessage = "Beslutningen må ha mellom 1 og 1000 tegn.")]
    public string? Note { get; init; }
}
