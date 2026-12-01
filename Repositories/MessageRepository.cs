using HeimevernetInnlevering1.Data;
using HeimevernetInnlevering1.Models;
using Microsoft.EntityFrameworkCore;

namespace HeimevernetInnlevering1.Repositories;

public class MessageRepository(AppDbContext db) : IMessageRepository
{
    public async Task<HashSet<long>> MarkUnreadAsReadAsync(int userId)
    {
        var unread = await db.Meldinger.Where(m => m.MottakerID == userId && m.Lest == null).ToListAsync();
        var ids = unread.Select(m => m.MeldingID).ToHashSet();
        if (unread.Count > 0)
        {
            var readAt = DateTime.UtcNow;
            unread.ForEach(message => message.Lest = readAt);
            await db.SaveChangesAsync();
        }
        return ids;
    }

    public async Task<List<Melding>> GetConversationMessagesAsync(int userId, int maxCount)
    {
        var entities = await db.Meldinger.AsNoTracking().Where(m => m.MottakerID == userId || m.SendtAvID == userId)
            .Include(m => m.SendtAv).Include(m => m.Mottaker)
            .OrderByDescending(m => m.Sendt).Take(maxCount).ToListAsync();
        entities.Reverse();
        return entities;
    }

    public Task<List<Bruker>> GetUsersAsync() => db.Users.AsNoTracking().ToListAsync();

    public Task<List<Bruker>> GetUsersByIdsAsync(IReadOnlyCollection<int> ids) =>
        db.Users.AsNoTracking().Where(user => ids.Contains(user.Id)).ToListAsync();

    public Task<Bruker?> GetUserAsync(int id) => db.Users.AsNoTracking().FirstOrDefaultAsync(user => user.Id == id);

    public Task<bool> UserExistsAsync(int id) => db.Users.AnyAsync(user => user.Id == id);

    public async Task<Dictionary<int, string>> GetRoleByUserIdAsync()
    {
        var rows = await (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id select new { ur.UserId, r.Name }).ToListAsync();
        return rows.GroupBy(x => x.UserId).ToDictionary(g => g.Key, g => g.First().Name ?? "");
    }

    public async Task AddMessagesAsync(IEnumerable<Melding> messages)
    {
        db.Meldinger.AddRange(messages);
        await db.SaveChangesAsync();
    }
}
