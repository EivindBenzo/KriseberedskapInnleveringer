using HeimevernetInnlevering1.Models;

namespace HeimevernetInnlevering1.Repositories;

public interface IMessageRepository
{
    /// <summary>Marks all unread messages for the user as read and returns the ids that were unread.</summary>
    Task<HashSet<long>> MarkUnreadAsReadAsync(int userId);

    /// <summary>Returns the newest messages sent to or from the user (at most <paramref name="maxCount"/>), oldest first.</summary>
    Task<List<Melding>> GetConversationMessagesAsync(int userId, int maxCount);

    Task<List<Bruker>> GetUsersAsync();
    Task<List<Bruker>> GetUsersByIdsAsync(IReadOnlyCollection<int> ids);
    Task<Bruker?> GetUserAsync(int id);
    Task<bool> UserExistsAsync(int id);

    /// <summary>Maps user id to the first role name of that user.</summary>
    Task<Dictionary<int, string>> GetRoleByUserIdAsync();

    Task AddMessagesAsync(IEnumerable<Melding> messages);
}
