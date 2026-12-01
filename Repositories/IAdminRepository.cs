namespace HeimevernetInnlevering1.Repositories;

public interface IAdminRepository
{
    /// <summary>Latest audit-log timestamp per user id.</summary>
    Task<Dictionary<int, DateTime>> GetLastAuditActivityByUserAsync();
}
