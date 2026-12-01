using System.ComponentModel.DataAnnotations;

namespace HeimevernetInnlevering1.ViewModels;

public sealed class OperationalSearchViewModel
{
    public string Query { get; init; } = string.Empty;
    public IReadOnlyList<OperationalSearchResult> Results { get; init; } = [];
    public bool HasSearched => !string.IsNullOrWhiteSpace(Query);
}

public sealed record OperationalSearchResult(
    string Category,
    string Title,
    string Details,
    string Status,
    string Url);

/// <summary>Søketeksten fra skjemaet. Lengdekravene sjekkes med ModelState.IsValid i kontrolleren.</summary>
public sealed class OperationalSearchRequest
{
    public const int MinLength = 2, MaxLength = 100;

    [StringLength(MaxLength, MinimumLength = MinLength, ErrorMessage = "Søket må være mellom {2} og {1} tegn.")]
    public string? Q { get; init; }
}
