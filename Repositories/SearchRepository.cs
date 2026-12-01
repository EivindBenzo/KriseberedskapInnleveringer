using HeimevernetInnlevering1.Data;
using HeimevernetInnlevering1.Models;
using Microsoft.EntityFrameworkCore;

namespace HeimevernetInnlevering1.Repositories;

/// <summary>Spørringene bak det operative søket, slik at <c>SearchController</c> slipper å kjenne databasen.</summary>
public interface ISearchRepository
{
    /// <summary>Ressurser som passer søket. Med <paramref name="ownerId"/> søkes det bare i den brukerens egne ressurser.</summary>
    Task<List<Ressurs>> SearchResourcesAsync(string query, int? ownerId, int limit);

    /// <summary>Behov som passer søket. Med <paramref name="registeredById"/> søkes det bare i behov brukeren har meldt.</summary>
    Task<List<Behov>> SearchNeedsAsync(string query, int? registeredById, int limit);
}

public sealed class SearchRepository(AppDbContext db) : ISearchRepository
{
    public Task<List<Ressurs>> SearchResourcesAsync(string query, int? ownerId, int limit)
    {
        var pattern = $"%{query}%";
        return db.Ressurser.AsNoTracking()
            .Include(r => r.Ressurstype)
            .Where(r => (ownerId == null || r.EierID == ownerId)
                && (EF.Functions.Like(r.Navn, pattern)
                    || EF.Functions.Like(r.Stedsnavn, pattern)
                    || (r.Beskrivelse != null && EF.Functions.Like(r.Beskrivelse, pattern))
                    || EF.Functions.Like(r.Ressurstype!.Navn, pattern)))
            .OrderBy(r => r.Status == ResourceStatus.Available ? 0 : 1)
            .ThenBy(r => r.Navn)
            .Take(limit)
            .ToListAsync();
    }

    public Task<List<Behov>> SearchNeedsAsync(string query, int? registeredById, int limit)
    {
        var pattern = $"%{query}%";
        return db.Behov.AsNoTracking()
            .Include(b => b.Behovstype)
            .Where(b => (registeredById == null || b.RegistrertAvID == registeredById)
                && (EF.Functions.Like(b.Stedsnavn, pattern)
                    || EF.Functions.Like(b.Beskrivelse, pattern)
                    || EF.Functions.Like(b.Behovstype!.Navn, pattern)))
            .OrderByDescending(b => b.Prioritet == NeedPriority.Urgent)
            .ThenByDescending(b => b.Registrert)
            .Take(limit)
            .ToListAsync();
    }
}
