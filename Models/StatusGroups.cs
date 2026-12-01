namespace HeimevernetInnlevering1.Models;

/// <summary>Grupper av statuser som flere deler av appen trenger. Én definisjon, så reglene ikke kan komme i utakt.</summary>
public static class StatusGroups
{
    /// <summary>Behov som fortsatt er åpne (alt unntatt løst).</summary>
    public static readonly IReadOnlyList<NeedStatus> ActiveNeeds =
        [NeedStatus.New, NeedStatus.UnderReview, NeedStatus.Assigned];

    /// <summary>Ressurser som er bundet til et oppdrag og ikke kan endres manuelt.</summary>
    public static readonly IReadOnlyList<ResourceStatus> BusyResources =
        [ResourceStatus.Requested, ResourceStatus.Assigned, ResourceStatus.InUse];

    /// <summary>Tildelingens steg i rekkefølge: bekreftet, på vei, fremme, fullført.</summary>
    public static readonly IReadOnlyList<AssignmentProgress> AssignmentSteps = EnumMetadata<AssignmentProgress>.All;
}
