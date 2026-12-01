namespace HeimevernetInnlevering1.Services.Overview;

/// <summary>Size limits for the lists on the profile page. Each value is defined once here.</summary>
public static class OverviewLimits
{
    /// <summary>Rows shown in each list of the dispatch, leadership and provider overviews.</summary>
    public const int MaxRowsPerList = 3;

    /// <summary>Most incidents a user can pin to follow; also the denominator shown as "n/5 festet".</summary>
    public const int MaxPinnedIncidents = 5;

    /// <summary>Needs shown in a public actor's own list.</summary>
    public const int MaxPublicActorNeeds = 4;

    /// <summary>Active incidents shown to a public actor.</summary>
    public const int MaxPublicActorIncidents = 2;

    /// <summary>Active deliveries shown in the provider overview.</summary>
    public const int MaxProviderDeliveries = 4;

    /// <summary>Audit entries shown in the "recent activity" list of a role overview.</summary>
    public const int MaxOverviewActivityRows = 3;

    /// <summary>Audit entries shown in the "latest activity" card on the profile page.</summary>
    public const int MaxProfileActivityRows = 5;

    /// <summary>Characters of a need description kept in a row title before it is cut with an ellipsis.</summary>
    public const int NeedTitlePreviewLength = 46;

    /// <summary>Converts a ratio to percent.</summary>
    public const int PercentFactor = 100;
}
