using HeimevernetInnlevering1.Data;
using HeimevernetInnlevering1.Models;
using HeimevernetInnlevering1.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace HeimevernetInnlevering1.Repositories;

/// <summary>Siste leveringsstatus for en ressurs, brukt til merket i kartpanelet.</summary>
public sealed record ResourceDelivery(int ResourceId, AssignmentProgress Progress, bool Completed);

/// <summary>Et loggpunkt for en ressurs.</summary>
public sealed record ResourceLogEntry(int ResourceId, AuditAction Action, string Description, DateTime Time);

/// <summary>Spørringer om ressurser, slik at kontrollerne slipper å kjenne databasen.</summary>
public interface IResourceRepository
{
    Task<Ressurs?> FindWithTypeAsync(int id);
    Task<List<Ressurs>> LoadAsync(ResourceFilter filter, DateTime nowUtc);
    Task<List<string>> ListTypeNamesAsync();
    Task<bool> TypeExistsAsync(string name);
    Task<List<ResourceHistoryEntry>> ListRegistrationHistoryAsync(int take);
    Task<List<ResourceLogEntry>> ListActivityAsync(IReadOnlyCollection<int> resourceIds, int take);
    Task<Dictionary<int, ResourceDelivery>> LatestDeliveriesAsync(IReadOnlyCollection<int> resourceIds);
}

public sealed class ResourceRepository(AppDbContext db) : IResourceRepository
{
    public Task<Ressurs?> FindWithTypeAsync(int id) =>
        db.Ressurser.AsNoTracking().Include(r => r.Ressurstype).SingleOrDefaultAsync(r => r.RessursID == id);

    public Task<List<Ressurs>> LoadAsync(ResourceFilter filter, DateTime nowUtc) =>
        ResourceQueries.LoadAsync(db, filter, nowUtc);

    public Task<List<string>> ListTypeNamesAsync() =>
        db.Ressurstyper.AsNoTracking().OrderBy(t => t.RessurstypeID).Select(t => t.Navn).ToListAsync();

    public Task<bool> TypeExistsAsync(string name) => db.Ressurstyper.AnyAsync(t => t.Navn == name);

    public Task<List<ResourceHistoryEntry>> ListRegistrationHistoryAsync(int take) =>
        (from log in db.Hendelseslogg.AsNoTracking()
         where log.Handling == AuditAction.ResourceRegistered || log.Handling == AuditAction.ResourceDeleted
         join actor in db.Users.AsNoTracking() on log.UtførtAvID equals actor.Id into actors
         from actor in actors.DefaultIfEmpty()
         orderby log.Tidspunkt descending, log.LoggID descending
         select new ResourceHistoryEntry
         {
             ResourceId = log.RessursID,
             Action = log.Handling,
             Description = log.Begrunnelse,
             Actor = actor == null ? "Ukjent bruker" : (actor.Email ?? actor.UserName ?? "Ukjent bruker"),
             OccurredAtUtc = log.Tidspunkt
         }).Take(take).ToListAsync();

    public async Task<List<ResourceLogEntry>> ListActivityAsync(IReadOnlyCollection<int> resourceIds, int take)
    {
        var ids = resourceIds.ToList();
        var rows = await db.Hendelseslogg.AsNoTracking()
            .Where(l => l.RessursID != null && ids.Contains(l.RessursID.Value))
            .OrderByDescending(l => l.Tidspunkt).Take(take)
            .Select(l => new { Id = l.RessursID!.Value, l.Handling, l.Begrunnelse, l.Tidspunkt }).ToListAsync();
        return rows.Select(r => new ResourceLogEntry(r.Id, r.Handling, r.Begrunnelse ?? "", r.Tidspunkt)).ToList();
    }

    public async Task<Dictionary<int, ResourceDelivery>> LatestDeliveriesAsync(IReadOnlyCollection<int> resourceIds)
    {
        var ids = resourceIds.ToList();
        var rows = await db.Tildelinger.AsNoTracking().Include(a => a.Forespørsel)
            .Where(a => ids.Contains(a.Forespørsel!.RessursID))
            .OrderByDescending(a => a.SistOppdatert)
            .Select(a => new { a.Forespørsel!.RessursID, a.Fremdrift, a.Fullført })
            .ToListAsync();
        return rows.GroupBy(a => a.RessursID).ToDictionary(g => g.Key,
            g => new ResourceDelivery(g.Key, g.First().Fremdrift, g.First().Fullført is not null));
    }
}

/// <summary>Spørringer om behov.</summary>
public interface INeedRepository
{
    Task<List<Behovstype>> ListTypesAsync();
    Task<List<Behov>> ListUnresolvedUrgentAsync();
}

public sealed class NeedRepository(AppDbContext db) : INeedRepository
{
    public Task<List<Behovstype>> ListTypesAsync() =>
        db.Behovstyper.AsNoTracking().OrderBy(t => t.BehovstypeID).ToListAsync();

    public Task<List<Behov>> ListUnresolvedUrgentAsync() =>
        db.Behov.AsNoTracking().Include(b => b.Behovstype!)
            .ThenInclude(t => t.PassendeRessurstyper).ThenInclude(k => k.Ressurstype)
            .Where(b => b.Prioritet == NeedPriority.Urgent && b.Status != NeedStatus.Resolved)
            .OrderBy(b => b.Frist ?? DateTime.MaxValue).ToListAsync();
}

/// <summary>Spørringer om brukere og kontaktkatalogen.</summary>
public interface IUserRepository
{
    Task<Bruker?> FindAsync(int id);
    Task<List<ContactDirectoryEntry>> ListContactsAsync();
    Task<List<(int OwnerId, string Name, string Place, decimal Latitude, decimal Longitude)>> ListResourcesOwnedByAsync(IReadOnlyCollection<int> userIds);
    Task<List<(int UserId, AuditAction Action, DateTime Time)>> ListRecentActivityAsync(IReadOnlyCollection<int> userIds, int take);
}

public sealed class UserRepository(AppDbContext db) : IUserRepository
{
    /// <summary>Kontoen som brukes av verifiseringsflyten og ikke skal vises som en kontaktperson.</summary>
    private const string VerificationAccountEmail = "verifisering@gmail.com";

    public Task<Bruker?> FindAsync(int id) => db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == id);

    public Task<List<ContactDirectoryEntry>> ListContactsAsync() =>
        (from user in db.Users.AsNoTracking()
         join userRole in db.UserRoles on user.Id equals userRole.UserId
         join role in db.Roles on userRole.RoleId equals role.Id
         where role.Name != null && role.Name != AppRoles.OffentligAktor &&
               user.Email != VerificationAccountEmail && AppRoles.All.Contains(role.Name)
         orderby role.Name, user.Fornavn, user.Etternavn
         select new ContactDirectoryEntry(
             user.Id, user.FulltNavn, role.Name!, user.Organisasjon, user.Email ?? user.UserName ?? "Ikke oppgitt",
             user.PhoneNumber)).ToListAsync();

    public async Task<List<(int OwnerId, string Name, string Place, decimal Latitude, decimal Longitude)>> ListResourcesOwnedByAsync(IReadOnlyCollection<int> userIds)
    {
        var ids = userIds.ToList();
        var rows = await db.Ressurser.AsNoTracking().Where(r => ids.Contains(r.EierID))
            .Select(r => new { r.EierID, r.Navn, r.Stedsnavn, r.Breddegrad, r.Lengdegrad }).ToListAsync();
        return rows.Select(r => (r.EierID, r.Navn, r.Stedsnavn, r.Breddegrad, r.Lengdegrad)).ToList();
    }

    public async Task<List<(int UserId, AuditAction Action, DateTime Time)>> ListRecentActivityAsync(IReadOnlyCollection<int> userIds, int take)
    {
        var ids = userIds.ToList();
        var rows = await db.Hendelseslogg.AsNoTracking().Where(l => ids.Contains(l.UtførtAvID))
            .OrderByDescending(l => l.Tidspunkt).Select(l => new { l.UtførtAvID, l.Handling, l.Tidspunkt })
            .Take(take).ToListAsync();
        return rows.Select(r => (r.UtførtAvID, r.Handling, r.Tidspunkt)).ToList();
    }
}
