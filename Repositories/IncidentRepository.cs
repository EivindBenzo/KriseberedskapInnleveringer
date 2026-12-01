using HeimevernetInnlevering1.Data;
using HeimevernetInnlevering1.Models;
using HeimevernetInnlevering1.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace HeimevernetInnlevering1.Repositories;

/// <summary>Én tildeling knyttet til en hendelse, brukt til å regne ut fremdriften på hendelseskortet.</summary>
public sealed record IncidentAssignmentSummary(int IncidentId, int ResourceId, bool Completed);

/// <summary>Spørringer om hendelser, slik at kontrollerne slipper å kjenne databasen.</summary>
public interface IIncidentRepository
{
    Task<List<Hendelse>> ListWithNeedsAsync();
    Task<List<Hendelse>> ListActiveAsync();
    Task<List<Hendelse>> ListMappableAsync();
    Task<Hendelse?> FindAsync(int id);
    Task<bool> ExistsAsync(int id);
    Task<List<IncidentAssignmentSummary>> ListAssignmentSummariesAsync();
    Task<List<(int IncidentId, int UserId)>> ListActorsAsync();
    Task<List<HendelseLoggRad>> ListActivityAsync(int incidentId, int take);
    Task<List<Behov>> ListOpenNeedsAsync(int incidentId);
    Task<List<Tildeling>> ListOpenAssignmentsAsync(int incidentId);
    Task AddDecisionAsync(int incidentId, int userId, string text);
}

public sealed class IncidentRepository(AppDbContext db) : IIncidentRepository
{
    public Task<List<Hendelse>> ListWithNeedsAsync() =>
        db.Hendelser.AsNoTracking().Include(h => h.Behov).ToListAsync();

    public Task<List<Hendelse>> ListActiveAsync() =>
        db.Hendelser.AsNoTracking().Where(h => h.Status == IncidentStatus.Active)
            .OrderByDescending(h => h.Starttidspunkt).ToListAsync();

    public Task<List<Hendelse>> ListMappableAsync() =>
        db.Hendelser.AsNoTracking()
            .Where(h => h.Status != IncidentStatus.Ended && h.Breddegrad != null && h.Lengdegrad != null).ToListAsync();

    public Task<Hendelse?> FindAsync(int id) =>
        db.Hendelser.AsNoTracking().SingleOrDefaultAsync(h => h.HendelseID == id);

    public Task<bool> ExistsAsync(int id) => db.Hendelser.AnyAsync(h => h.HendelseID == id);

    public Task<List<IncidentAssignmentSummary>> ListAssignmentSummariesAsync() =>
        db.Tildelinger.AsNoTracking()
            .Where(t => t.Forespørsel!.Behov!.HendelseID != null)
            .Select(t => new IncidentAssignmentSummary(t.Forespørsel!.Behov!.HendelseID!.Value,
                t.Forespørsel.RessursID, t.Fullført != null))
            .ToListAsync();

    public async Task<List<(int IncidentId, int UserId)>> ListActorsAsync()
    {
        var rows = await db.Hendelseslogg.AsNoTracking().Where(l => l.HendelseID != null)
            .Select(l => new { Id = l.HendelseID!.Value, l.UtførtAvID }).Distinct().ToListAsync();
        return rows.Select(r => (r.Id, r.UtførtAvID)).ToList();
    }

    public Task<List<HendelseLoggRad>> ListActivityAsync(int incidentId, int take) =>
        (from l in db.Hendelseslogg.AsNoTracking()
         join b in db.Users.AsNoTracking() on l.UtførtAvID equals b.Id
         where l.HendelseID == incidentId
         orderby l.Tidspunkt descending
         select new HendelseLoggRad(l.Tidspunkt, l.Handling, l.Begrunnelse, b.Fornavn + " " + b.Etternavn))
        .Take(take).ToListAsync();

    public Task<List<Behov>> ListOpenNeedsAsync(int incidentId) =>
        db.Behov.AsNoTracking().Include(b => b.Behovstype)
            .Where(b => b.HendelseID == incidentId && StatusGroups.ActiveNeeds.Contains(b.Status))
            .OrderByDescending(b => b.Prioritet == NeedPriority.Urgent)
            .ThenBy(b => b.Frist)
            .ToListAsync();

    public Task<List<Tildeling>> ListOpenAssignmentsAsync(int incidentId) =>
        db.Tildelinger.AsNoTracking()
            .Include(t => t.Forespørsel!).ThenInclude(f => f.Ressurs)
            .Include(t => t.Forespørsel!).ThenInclude(f => f.Behov).ThenInclude(b => b!.Behovstype)
            .Where(t => t.Forespørsel!.Behov!.HendelseID == incidentId && t.Fremdrift != AssignmentProgress.Completed)
            .OrderByDescending(t => t.SistOppdatert)
            .ToListAsync();

    public async Task AddDecisionAsync(int incidentId, int userId, string text)
    {
        db.Hendelseslogg.Add(new Hendelseslogg
        {
            HendelseID = incidentId,
            UtførtAvID = userId,
            Handling = AuditAction.OperationalDecision,
            Begrunnelse = text,
            Tidspunkt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
    }
}
