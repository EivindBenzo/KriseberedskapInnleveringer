using System.ComponentModel.DataAnnotations;

namespace HeimevernetInnlevering1.Models;

public class LoginViewModel
{
    [Required(ErrorMessage = "Oppgi e-postadresse."), EmailAddress(ErrorMessage = "Oppgi en gyldig e-postadresse.")]
    [Display(Name = "E-post")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Oppgi passord."), DataType(DataType.Password)]
    [Display(Name = "Passord")]
    public string Password { get; set; } = string.Empty;

    public string? ReturnUrl { get; set; }
}

public class RegisterViewModel
{
    [Required(ErrorMessage = "Oppgi fornavn."), StringLength(100)]
    [Display(Name = "Fornavn")]
    public string Fornavn { get; set; } = string.Empty;

    [Required(ErrorMessage = "Oppgi etternavn."), StringLength(100)]
    [Display(Name = "Etternavn")]
    public string Etternavn { get; set; } = string.Empty;

    [Required(ErrorMessage = "Oppgi telefonnummer."), Phone(ErrorMessage = "Oppgi et gyldig telefonnummer."), StringLength(20)]
    [Display(Name = "Telefon")]
    public string Telefon { get; set; } = string.Empty;

    [StringLength(150)]
    [Display(Name = "Organisasjon (valgfritt)")]
    public string? Organisasjon { get; set; }

    [Required(ErrorMessage = "Oppgi e-postadresse."), EmailAddress(ErrorMessage = "Oppgi en gyldig e-postadresse."), MaxLength(254)]
    [Display(Name = "E-post")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Oppgi passord."), StringLength(128, MinimumLength = 12, ErrorMessage = "Passordet må være mellom 12 og 128 tegn."), DataType(DataType.Password)]
    [Display(Name = "Passord")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Velg kontotype.")]
    [Display(Name = "Kontotype")]
    public string Role { get; set; } = string.Empty;

    [Required(ErrorMessage = "Bekreft passordet."), DataType(DataType.Password)]
    [Compare(nameof(Password), ErrorMessage = "Passordene må være like.")]
    [Display(Name = "Bekreft passord")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public record AdminUserViewModel(int Id, string Navn, string Email, string? Organisasjon, string? Role, bool Active = true, DateTime? LastActive = null,
    string Fornavn = "", string Etternavn = "", string? Telefon = null, bool Deaktivert = false, bool HarData = false);

/// <summary>A person in the contact list on the profile page.</summary>
public record ProfileContact(int Id, string Name, string Role, string? Organisation, string Email, string? Phone);

/// <summary>A number in the "key figures" list on the profile page.</summary>
public record ProfileStat(string Label, int Value);

/// <summary>A quick link on the profile page.</summary>
public record ProfileShortcut(string Label, string Description, string Controller, string Action);

/// <summary>One entry in the user's recent activity.</summary>
public record ProfileActivity(AuditAction Action, string? Detail, DateTime Time);

/// <summary>A key figure at the top of the role overview.</summary>
/// <param name="IconKey">Name of the icon the view should draw.</param>
/// <param name="Badge">Optional small highlight shown next to the value (e.g. "3 ulest").</param>
/// <param name="Url">Where the figure links to.</param>
public record OverviewStat(string Label, int Value, string IconKey, string? Badge = null, string? Url = null);

/// <summary>One line in a list on the overview: an incident, a need, a request, a resource or an audit entry.</summary>
public class OverviewRow
{
    public string Title { get; init; } = "";
    public string Subtitle { get; init; } = "";
    public string? Detail { get; init; }
    /// <summary>Primary badge text (e.g. priority).</summary>
    public string? Badge { get; init; }
    public string? BadgeClass { get; init; }
    /// <summary>Secondary badge text (e.g. status).</summary>
    public string? StatusBadge { get; init; }
    public string? StatusBadgeClass { get; init; }
    public DateTime? Time { get; init; }
    public string? ActionLabel { get; init; }
    public string Url { get; init; } = "#";
    /// <summary>Text the view maps to an icon (usually a resource or need type name).</summary>
    public string IconKey { get; init; } = "";
}

/// <summary>Number of resources of one type owned by a provider.</summary>
public record ResourceTypeSummary(string TypeName, int Total, int Available);

/// <summary>A checklist item for dispatch.</summary>
public record ChecklistItem(string Text, bool IsDone);

/// <summary>Overview for crisis leadership: main incident, uncovered needs and resource picture.</summary>
public class LeadershipOverview
{
    public OverviewRow? MainIncident { get; init; }
    public int MainIncidentNeedCount { get; init; }
    public IReadOnlyList<OverviewRow> UncoveredNeeds { get; init; } = [];
    public int AvailableResources { get; init; }
    public int ActiveAssignments { get; init; }
    public int PendingRequests { get; init; }
    /// <summary>Share of the total resource stock that is reserved, 0-100.</summary>
    public int UtilizationPercent { get; init; }
}

/// <summary>Overview for the dispatch team: what must be handled now.</summary>
public class DispatchOverview
{
    public IReadOnlyList<OverviewRow> UrgentNeeds { get; init; } = [];
    public IReadOnlyList<OverviewRow> AcceptedResponses { get; init; } = [];
    public IReadOnlyList<OverviewRow> PendingVerifications { get; init; } = [];
    public int UrgentNeedCount { get; init; }
    public int AcceptedResponseCount { get; init; }
    public int PendingVerificationCount { get; init; }
    public IReadOnlyList<ChecklistItem> Checklist { get; init; } = [];
}

/// <summary>Overview for resource providers: own resources, incoming requests and deliveries.</summary>
public class ProviderOverview
{
    public IReadOnlyList<OverviewRow> ActionItems { get; init; } = [];
    public IReadOnlyList<ResourceTypeSummary> ResourceTypes { get; init; } = [];
    public int ActiveDeliveryCount { get; init; }
    public IReadOnlyList<OverviewRow> Deliveries { get; init; } = [];
}

/// <summary>Overview for public actors: their own reported needs.</summary>
public class PublicActorOverview
{
    public IReadOnlyList<OverviewRow> MyNeeds { get; init; } = [];
}

/// <summary>The role overview shown on the profile page. Only the object for the user's primary role is set.</summary>
public class OverviewModel
{
    public IReadOnlyList<OverviewStat> Stats { get; init; } = [];
    /// <summary>Pinned or active incidents the user follows.</summary>
    public IReadOnlyList<OverviewRow> Incidents { get; init; } = [];
    public IReadOnlyList<OverviewRow> RecentActivity { get; init; } = [];
    public LeadershipOverview? Leadership { get; init; }
    public DispatchOverview? Dispatch { get; init; }
    public ProviderOverview? Provider { get; init; }
    public PublicActorOverview? PublicActor { get; init; }
}

public class ProfileViewModel
{
    public string Name { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string? Phone { get; init; }
    public string? Organisation { get; init; }
    public string FirstName { get; init; } = string.Empty;
    public string LastName { get; init; } = string.Empty;
    public bool HasAvatar { get; init; }
    public IReadOnlyList<string> Roles { get; init; } = [];
    public IReadOnlyList<ProfileShortcut> Shortcuts { get; init; } = [];
    public IReadOnlyList<ProfileStat> Stats { get; init; } = [];
    public IReadOnlyList<ProfileContact> Contacts { get; init; } = [];
    public OverviewModel Overview { get; init; } = new();
    public string Responsibility { get; init; } = string.Empty;
    public string ShiftStatus { get; init; } = "pa";
    public Dictionary<string, bool> NotificationChoices { get; init; } = [];
    public IReadOnlyList<ProfileActivity> Activity { get; init; } = [];

    public string Initials => string.Concat(Name.Split(' ', StringSplitOptions.RemoveEmptyEntries)
        .Where(part => char.IsLetter(part[0])).Select(part => char.ToUpperInvariant(part[0])).Take(2)) is { Length: > 0 } initials
        ? initials : "?";
}

public class ProfileEditModel
{
    [Required, StringLength(100)] public string Fornavn { get; set; } = string.Empty;
    [Required, StringLength(100)] public string Etternavn { get; set; } = string.Empty;
    [Required, Phone, StringLength(20)] public string Telefon { get; set; } = string.Empty;
    [StringLength(150)] public string? Organisasjon { get; set; }
}

public class ChangePasswordModel
{
    [Required, DataType(DataType.Password)] public string CurrentPassword { get; set; } = string.Empty;
    [Required, StringLength(128, MinimumLength = 12), DataType(DataType.Password)] public string NewPassword { get; set; } = string.Empty;
    [Required, DataType(DataType.Password), Compare(nameof(NewPassword))] public string ConfirmPassword { get; set; } = string.Empty;
}