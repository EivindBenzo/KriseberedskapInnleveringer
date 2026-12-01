using HeimevernetInnlevering1.Models;

namespace HeimevernetInnlevering1.Repositories;

/// <summary>An open need that still lacks coverage from requests.</summary>
public record UncoveredNeed(int NeedId, NeedPriority Priority, int RegisteredById);

/// <summary>The incident choices a user has saved: the main incident (as stored text) and the pinned incident ids.</summary>
public record IncidentPins(string? MainIncidentToken, IReadOnlyList<int> PinnedIncidentIds);

/// <summary>Total and reserved stock over all resources.</summary>
public record ResourceStock(decimal Total, decimal Reserved);

/// <summary>All database reads needed by the profile page and the role overviews.</summary>
public interface IOverviewRepository
{
    // Shared
    Task<int> CountUnreadMessagesAsync(int userId);
    Task<IReadOnlyList<Hendelse>> GetActiveIncidentsAsync();
    Task<int> CountActiveIncidentsAsync();
    Task<IncidentPins> GetIncidentPinsAsync(int userId);
    Task<IReadOnlyList<UncoveredNeed>> GetUncoveredNeedsAsync();
    Task<int> CountOpenNeedsAsync();
    Task<int> CountActiveAssignmentsAsync();
    Task<int> CountResourcesAsync(ResourceStatus? status = null);
    Task<IReadOnlyList<Hendelseslogg>> GetRecentAuditAsync(int? userId, int take);
    Task<IReadOnlyList<ProfileContact>> GetContactsAsync(int userId);

    // Leadership
    Task<int> CountNeedsForIncidentAsync(int incidentId);
    Task<IReadOnlyList<Behov>> GetOpenNeedsAsync(IReadOnlyCollection<int> needIds, bool urgentFirst, int take);
    Task<int> CountPendingRequestsAsync();
    Task<ResourceStock> GetResourceStockAsync();

    // Dispatch
    Task<int> CountAcceptedUnassignedRequestsAsync();
    Task<int> CountOpenRequestsAsync();
    Task<int> CountResourcesNeedingVerificationAsync(DateTime nowUtc);
    Task<IReadOnlyList<Forespørsel>> GetAcceptedUnassignedRequestsAsync(int take);
    Task<IReadOnlyList<Ressurs>> GetResourcesNeedingVerificationAsync(DateTime nowUtc, int take);
    Task<int> CountRequestsSentByAsync(int userId);
    Task<bool> AnyActiveAssignmentAsync();

    // Resource provider
    Task<int> CountOwnedResourcesAsync(int ownerId, ResourceStatus? status = null);
    Task<int> CountPendingRequestsForOwnerAsync(int ownerId);
    Task<int> CountActiveAssignmentsForOwnerAsync(int ownerId);
    Task<IReadOnlyList<Ressurs>> GetOwnedResourcesAsync(int ownerId, ResourceStatus? status = null, int? take = null);
    Task<IReadOnlyList<Forespørsel>> GetPendingRequestsForOwnerAsync(int ownerId, int take);
    Task<IReadOnlyList<Tildeling>> GetActiveAssignmentsForOwnerAsync(int ownerId, int take);

    // Public actor
    Task<int> CountNeedsRegisteredByAsync(int userId, params NeedStatus[] statuses);
    Task<int> CountUrgentOpenNeedsAsync(int? registeredById = null);
    Task<int> CountResolvedNeedsRegisteredByAsync(int userId);
    Task<IReadOnlyList<Behov>> GetNeedsRegisteredByAsync(int userId, int take);
    Task<IReadOnlyList<Hendelseslogg>> GetRecentAuditForUserNeedsAsync(int userId, int take);
}
