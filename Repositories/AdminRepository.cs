using HeimevernetInnlevering1.Data;
using Microsoft.EntityFrameworkCore;

namespace HeimevernetInnlevering1.Repositories;

public class AdminRepository(AppDbContext db) : IAdminRepository
{
    public Task<Dictionary<int, DateTime>> GetLastAuditActivityByUserAsync() =>
        db.Hendelseslogg.GroupBy(l => l.UtførtAvID)
            .Select(g => new { g.Key, T = g.Max(l => l.Tidspunkt) })
            .ToDictionaryAsync(x => x.Key, x => x.T);
}
