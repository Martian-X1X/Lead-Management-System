using LeadManagement.Domain.Entities;

namespace LeadManagement.Domain.Interfaces;

public interface ILeadRepository
{
    Task<Lead?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<(IReadOnlyList<Lead> Items, int Total)> GetPagedAsync(string? search, string? status, int page, int pageSize, CancellationToken ct = default);
    Task<Lead> AddAsync(Lead lead, CancellationToken ct = default);
    Task UpdateAsync(Lead lead, CancellationToken ct = default);
    Task DeleteAsync(Lead lead, CancellationToken ct = default);
    Task<bool> EmailExistsAsync(string email, Guid? excludeId = null, CancellationToken ct = default);
    Task<Dictionary<string, int>> GetStatusCountsAsync(CancellationToken ct = default);
}

public interface ILeadActivityRepository
{
    Task AddAsync(LeadActivity activity, CancellationToken ct = default);
    Task<IReadOnlyList<LeadActivity>> GetByLeadIdAsync(Guid leadId, CancellationToken ct = default);
}
