using System.Linq.Expressions;

namespace HeimevernetInnlevering1.Models;

public class WorkflowOptions
{
    /// <summary>Hvor mange dager en godkjenning (Verifisering med resultat «godkjent») gjelder.</summary>
    public int VerificationValidityDays { get; set; } = WorkflowEligibility.StandardGyldighetDager;
}

/// <summary>Regler for når en ressurs kan forespørres. Brukes både i databasespørringer og i minnet.</summary>
public static class WorkflowEligibility
{
    public const int StandardGyldighetDager = 30;

    /// <summary>Siste godkjenning for ressursen (krever at Verifiseringer er lastet).</summary>
    public static DateTime? SisteGodkjenning(Ressurs ressurs) =>
        ressurs.Verifiseringer.Where(v => v.Resultat == VerificationResult.Approved)
            .Select(v => (DateTime?)v.Tidspunkt).Max();

    public static DateTime? GodkjentTil(Ressurs ressurs, int dager = StandardGyldighetDager) =>
        SisteGodkjenning(ressurs)?.AddDays(dager);

    public static bool HasCurrentApproval(Ressurs ressurs, DateTime nowUtc, int dager = StandardGyldighetDager) =>
        SisteGodkjenning(ressurs) is DateTime godkjent && godkjent <= nowUtc && godkjent.AddDays(dager) > nowUtc;

    /// <summary>Ligger dagen innenfor perioden ressursen er oppgitt som tilgjengelig (fra og til, begge dager medregnet)?</summary>
    public static bool IsWithinAvailabilityPeriod(Ressurs ressurs, DateTime nowUtc)
    {
        var today = DateOnly.FromDateTime(nowUtc);
        return ressurs.TilgjengeligFra <= today && (ressurs.TilgjengeligTil is null || ressurs.TilgjengeligTil >= today);
    }

    public static bool IsEligible(Ressurs ressurs, DateTime nowUtc, int dager = StandardGyldighetDager) =>
        ressurs.Status == ResourceStatus.Available && ressurs.TilgjengeligAntall > 0 &&
        IsWithinAvailabilityPeriod(ressurs, nowUtc) &&
        HasCurrentApproval(ressurs, nowUtc, dager);

    /// <summary>Samme regel som <see cref="IsEligible"/>, skrevet slik at EF Core kan oversette den til SQL.</summary>
    public static Expression<Func<Ressurs, bool>> EligibleExpression(DateTime nowUtc, int dager = StandardGyldighetDager)
    {
        var grense = nowUtc.AddDays(-dager);
        var today = DateOnly.FromDateTime(nowUtc);
        return r => r.Status == ResourceStatus.Available && r.Antall > r.ReservertAntall &&
                    r.TilgjengeligFra <= today && (r.TilgjengeligTil == null || r.TilgjengeligTil >= today) &&
                    r.Verifiseringer.Any(v => v.Resultat == VerificationResult.Approved &&
                                              v.Tidspunkt > grense && v.Tidspunkt <= nowUtc);
    }

    /// <summary>Ressurser dispatch skal verifisere: nye, returnerte, eller med utløpt godkjenning.</summary>
    public static Expression<Func<Ressurs, bool>> TrengerVerifisering(DateTime nowUtc, int dager = StandardGyldighetDager)
    {
        var grense = nowUtc.AddDays(-dager);
        return r => r.Status == ResourceStatus.PendingVerification || r.Status == ResourceStatus.Returned ||
                    ((r.Status == ResourceStatus.Available || r.Status == ResourceStatus.Unavailable) &&
                     !r.Verifiseringer.Any(v => v.Resultat == VerificationResult.Approved && v.Tidspunkt > grense));
    }
}

public static class WorkflowTransitions
{
    /// <summary>Lovlige overganger for Behov.Status som kriseledelsen kan gjøre manuelt.</summary>
    public static bool CanMoveNeed(NeedStatus from, NeedStatus to) => (from, to) switch
    {
        (NeedStatus.New, NeedStatus.UnderReview) => true,
        (NeedStatus.New or NeedStatus.UnderReview or NeedStatus.Assigned, NeedStatus.Resolved) => true,
        _ => false
    };

    public static bool IsActive(NeedStatus status) => StatusGroups.ActiveNeeds.Contains(status);

    /// <summary>Fremdriften i en tildeling går ett steg om gangen: bekreftet → på vei → fremme → fullført.</summary>
    public static bool CanMoveAssignment(AssignmentProgress from, AssignmentProgress to) => NextAssignmentStep(from) == to;

    public static AssignmentProgress? NextAssignmentStep(AssignmentProgress from) =>
        from < AssignmentProgress.Completed ? from + 1 : null;

    /// <summary>Sorteringsrekkefølge: akutte behov først.</summary>
    public static int PriorityRank(NeedPriority priority) => priority == NeedPriority.Urgent ? 0 : 1;
}

public class OperationsViewModel
{
    public IReadOnlyList<Ressurs> Resources { get; set; } = [];
    public IReadOnlyList<Behov> Needs { get; set; } = [];
    public IReadOnlyList<Forespørsel> Requests { get; set; } = [];
    public IReadOnlyList<Tildeling> Assignments { get; set; } = [];
    public IReadOnlyList<Hendelseslogg> Audit { get; set; } = [];
    public IReadOnlyDictionary<int, string> ActorNames { get; set; } = new Dictionary<int, string>();
}

public record TimelineEntry(string Label, string Actor, DateTime OccurredAtUtc);

public static class WorkflowLabels
{
    /// <summary>Korte etiketter til tidslinjer. Faller tilbake til enum-ens egen etikett for handlinger uten kortform.</summary>
    public static string Action(AuditAction action) => action switch
    {
        AuditAction.ResourceRegistered => "Registrert",
        AuditAction.ResourceApproved => "Verifisert",
        AuditAction.ResourceRejected => "Avvist ved verifisering",
        AuditAction.ResourceChanged => "Endret, venter på ny verifisering",
        AuditAction.ResourceDeleted => "Slettet",
        AuditAction.AvailabilityChanged => "Tilgjengelighet endret",
        AuditAction.RequestSent => "Forespørsel sendt",
        AuditAction.RequestAccepted => "Godtatt av eier",
        AuditAction.RequestDeclined => "Avslått av eier",
        AuditAction.RequestCancelled => "Forespørsel avbrutt",
        AuditAction.Assigned => "Tildelt",
        AuditAction.ProgressEnRoute => "På vei",
        AuditAction.ProgressArrived => "Fremme",
        AuditAction.ProgressCompleted => "Fullført",
        AuditAction.NeedRegistered => "Behov registrert",
        AuditAction.NeedStatusChanged => "Behovsstatus endret",
        AuditAction.NeedPriorityChanged => "Prioritet endret",
        AuditAction.IncidentCreated => "Hendelse opprettet",
        AuditAction.ResourceTypeCreated => "Ny ressurstype",
        AuditAction.NeedTypeCreated => "Ny behovstype",
        AuditAction.IncidentEnded => "Hendelse avsluttet",
        _ => action.Label()
    };

    /// <summary>Handlingen som logges når en tildeling flytter seg til et nytt steg.</summary>
    public static AuditAction ProgressAction(AssignmentProgress step) => step switch
    {
        AssignmentProgress.EnRoute => AuditAction.ProgressEnRoute,
        AssignmentProgress.Arrived => AuditAction.ProgressArrived,
        AssignmentProgress.Completed => AuditAction.ProgressCompleted,
        _ => throw new ArgumentOutOfRangeException(nameof(step), step, "Steget logges ikke som fremdrift.")
    };
}
