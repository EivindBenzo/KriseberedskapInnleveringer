using HeimevernetInnlevering1.Data;
using HeimevernetInnlevering1.Models;
using Microsoft.EntityFrameworkCore;

namespace HeimevernetInnlevering1.Repositories;

/// <summary>Entity Framework implementation of <see cref="IOverviewRepository"/>. All queries are read-only.</summary>
public class OverviewRepository(AppDbContext db) : IOverviewRepository
{
    // Where the user's incident choices are stored (Identity token table).
    private const string TokenProvider = "Profil";
    private const string MainIncidentTokenName = "Hovedhendelse";
    private const string PinnedIncidentsTokenName = "FestetHendelser";

    // Demo verification account that must not show up in the contact list.
    private const string VerificationAccountEmail = "verifisering@gmail.com";

    private IQueryable<Behov> OpenNeeds => db.Behov.AsNoTracking().Where(b => b.Status != NeedStatus.Resolved);
    private IQueryable<Tildeling> ActiveAssignments => db.Tildelinger.AsNoTracking().Where(t => t.Fremdrift != AssignmentProgress.Completed);

    public Task<int> CountUnreadMessagesAsync(int userId) =>
        db.Meldinger.AsNoTracking().CountAsync(m => m.MottakerID == userId && m.Lest == null);

    public async Task<IReadOnlyList<Hendelse>> GetActiveIncidentsAsync() =>
        await db.Hendelser.AsNoTracking().Where(h => h.Status == IncidentStatus.Active).OrderBy(h => h.Starttidspunkt).ToListAsync();

    public Task<int> CountActiveIncidentsAsync() =>
        db.Hendelser.AsNoTracking().CountAsync(h => h.Status == IncidentStatus.Active);

    public async Task<IncidentPins> GetIncidentPinsAsync(int userId)
    {
        async Task<string?> Read(string name) => await db.UserTokens.AsNoTracking()
            .Where(x => x.UserId == userId && x.LoginProvider == TokenProvider && x.Name == name)
            .Select(x => x.Value).FirstOrDefaultAsync();

        var main = await Read(MainIncidentTokenName);
        var pinned = (await Read(PinnedIncidentsTokenName) ?? "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(x => int.TryParse(x, out var id) ? id : -1)
            .ToList();
        return new IncidentPins(main, pinned);
    }

    public async Task<IReadOnlyList<UncoveredNeed>> GetUncoveredNeedsAsync() =>
        (await OpenNeeds.Include(b => b.Forespørsler).ThenInclude(f => f.Tildeling).ToListAsync())
            .Where(b => b.Mangler > 0)
            .Select(b => new UncoveredNeed(b.BehovID, b.Prioritet, b.RegistrertAvID))
            .ToList();

    public Task<int> CountOpenNeedsAsync() => OpenNeeds.CountAsync();

    public Task<int> CountActiveAssignmentsAsync() => ActiveAssignments.CountAsync();

    public Task<int> CountResourcesAsync(ResourceStatus? status = null) =>
        db.Ressurser.AsNoTracking().CountAsync(r => status == null || r.Status == status);

    public async Task<IReadOnlyList<Hendelseslogg>> GetRecentAuditAsync(int? userId, int take) =>
        await db.Hendelseslogg.AsNoTracking()
            .Where(l => userId == null || l.UtførtAvID == userId)
            .OrderByDescending(l => l.Tidspunkt).Take(take).ToListAsync();

    public async Task<IReadOnlyList<ProfileContact>> GetContactsAsync(int userId) =>
        await (from u in db.Users.AsNoTracking()
               join ur in db.UserRoles on u.Id equals ur.UserId
               join r in db.Roles on ur.RoleId equals r.Id
               where u.Id != userId && r.Name != null && AppRoles.All.Contains(r.Name) && u.Email != VerificationAccountEmail
               orderby u.Fornavn, u.Etternavn
               select new ProfileContact(u.Id, u.Fornavn + " " + u.Etternavn, r.Name!, u.Organisasjon, u.Email ?? u.UserName ?? "", u.PhoneNumber)).ToListAsync();

    public Task<int> CountNeedsForIncidentAsync(int incidentId) =>
        db.Behov.AsNoTracking().CountAsync(b => b.HendelseID == incidentId);

    public async Task<IReadOnlyList<Behov>> GetOpenNeedsAsync(IReadOnlyCollection<int> needIds, bool urgentFirst, int take)
    {
        var query = OpenNeeds.Where(b => needIds.Contains(b.BehovID)).Include(b => b.Behovstype).AsQueryable();
        var ordered = urgentFirst
            ? query.OrderByDescending(b => b.Prioritet == NeedPriority.Urgent).ThenByDescending(b => b.Registrert)
            : query.OrderByDescending(b => b.Registrert);
        return await ordered.Take(take).ToListAsync();
    }

    public Task<int> CountPendingRequestsAsync() =>
        db.Forespørsler.AsNoTracking().CountAsync(f => f.Svar == RequestResponse.Pending);

    public async Task<ResourceStock> GetResourceStockAsync() => new(
        await db.Ressurser.AsNoTracking().SumAsync(r => (decimal?)r.Antall) ?? 0,
        await db.Ressurser.AsNoTracking().SumAsync(r => (decimal?)r.ReservertAntall) ?? 0);

    public Task<int> CountAcceptedUnassignedRequestsAsync() =>
        db.Forespørsler.AsNoTracking().CountAsync(f => f.Svar == RequestResponse.Accepted && f.Tildeling == null);

    public Task<int> CountOpenRequestsAsync() =>
        db.Forespørsler.AsNoTracking().CountAsync(f => f.Svar == RequestResponse.Pending || (f.Svar == RequestResponse.Accepted && f.Tildeling == null));

    public Task<int> CountResourcesNeedingVerificationAsync(DateTime nowUtc) =>
        db.Ressurser.AsNoTracking().Where(WorkflowEligibility.TrengerVerifisering(nowUtc)).CountAsync();

    public async Task<IReadOnlyList<Forespørsel>> GetAcceptedUnassignedRequestsAsync(int take) =>
        await db.Forespørsler.AsNoTracking().Include(f => f.Ressurs).ThenInclude(r => r!.Eier)
            .Where(f => f.Svar == RequestResponse.Accepted && f.Tildeling == null)
            .OrderByDescending(f => f.Svart).Take(take).ToListAsync();

    public async Task<IReadOnlyList<Ressurs>> GetResourcesNeedingVerificationAsync(DateTime nowUtc, int take) =>
        await db.Ressurser.AsNoTracking().Where(WorkflowEligibility.TrengerVerifisering(nowUtc))
            .Include(r => r.Eier).Include(r => r.Ressurstype)
            .OrderBy(r => r.Registrert).Take(take).ToListAsync();

    public Task<int> CountRequestsSentByAsync(int userId) =>
        db.Forespørsler.AsNoTracking().CountAsync(f => f.SendtAvID == userId);

    public Task<bool> AnyActiveAssignmentAsync() => ActiveAssignments.AnyAsync();

    public Task<int> CountOwnedResourcesAsync(int ownerId, ResourceStatus? status = null) =>
        db.Ressurser.AsNoTracking().CountAsync(r => r.EierID == ownerId && (status == null || r.Status == status));

    public Task<int> CountPendingRequestsForOwnerAsync(int ownerId) =>
        db.Forespørsler.AsNoTracking().CountAsync(f => f.Svar == RequestResponse.Pending && f.Ressurs!.EierID == ownerId);

    public Task<int> CountActiveAssignmentsForOwnerAsync(int ownerId) =>
        ActiveAssignments.CountAsync(t => t.Forespørsel!.Ressurs!.EierID == ownerId);

    public async Task<IReadOnlyList<Ressurs>> GetOwnedResourcesAsync(int ownerId, ResourceStatus? status = null, int? take = null)
    {
        var query = db.Ressurser.AsNoTracking().Include(r => r.Ressurstype)
            .Where(r => r.EierID == ownerId && (status == null || r.Status == status));
        return await (take is { } limit ? query.Take(limit) : query).ToListAsync();
    }

    public async Task<IReadOnlyList<Forespørsel>> GetPendingRequestsForOwnerAsync(int ownerId, int take) =>
        await db.Forespørsler.AsNoTracking().Include(f => f.Ressurs).Include(f => f.Behov)
            .Where(f => f.Svar == RequestResponse.Pending && f.Ressurs!.EierID == ownerId)
            .Take(take).ToListAsync();

    public async Task<IReadOnlyList<Tildeling>> GetActiveAssignmentsForOwnerAsync(int ownerId, int take) =>
        await ActiveAssignments.Where(t => t.Forespørsel!.Ressurs!.EierID == ownerId)
            .Include(t => t.Forespørsel!).ThenInclude(f => f.Ressurs).ThenInclude(r => r!.Ressurstype)
            .Include(t => t.Forespørsel!).ThenInclude(f => f.Behov)
            .OrderByDescending(t => t.Tildelt).Take(take).ToListAsync();

    public Task<int> CountNeedsRegisteredByAsync(int userId, params NeedStatus[] statuses) =>
        db.Behov.AsNoTracking().CountAsync(b => b.RegistrertAvID == userId && (statuses.Length == 0 || statuses.Contains(b.Status)));

    public Task<int> CountUrgentOpenNeedsAsync(int? registeredById = null) =>
        OpenNeeds.CountAsync(b => b.Prioritet == NeedPriority.Urgent && (registeredById == null || b.RegistrertAvID == registeredById));

    public Task<int> CountResolvedNeedsRegisteredByAsync(int userId) =>
        db.Behov.AsNoTracking().CountAsync(b => b.RegistrertAvID == userId && b.Status == NeedStatus.Resolved);

    public async Task<IReadOnlyList<Behov>> GetNeedsRegisteredByAsync(int userId, int take) =>
        await db.Behov.AsNoTracking().Include(b => b.Behovstype).Where(b => b.RegistrertAvID == userId)
            .OrderByDescending(b => b.Registrert).Take(take).ToListAsync();

    public async Task<IReadOnlyList<Hendelseslogg>> GetRecentAuditForUserNeedsAsync(int userId, int take) =>
        await db.Hendelseslogg.AsNoTracking()
            .Where(l => l.BehovID != null && db.Behov.Any(b => b.BehovID == l.BehovID && b.RegistrertAvID == userId))
            .OrderByDescending(l => l.Tidspunkt).Take(take).ToListAsync();
}
