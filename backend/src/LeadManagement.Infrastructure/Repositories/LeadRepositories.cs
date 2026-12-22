using LeadManagement.Domain.Entities;
using LeadManagement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace LeadManagement.Infrastructure.Repositories;

public class LeadRepository : Domain.Interfaces.ILeadRepository
{
    private readonly AppDbContext _db;
    public LeadRepository(AppDbContext db) => _db = db;

    public Task<Lead?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        _db.Leads.FirstOrDefaultAsync(l => l.Id == id, ct);

    public async Task<(IReadOnlyList<Lead> Items, int Total)> GetPagedAsync(string? search, string? status, int page, int pageSize, CancellationToken ct = default)
    {
        var query = _db.Leads.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.ToLower();
            query = query.Where(l =>
                l.FullName.ToLower().Contains(s) ||
                l.Email.ToLower().Contains(s) ||
                (l.Company != null && l.Company.ToLower().Contains(s)));
        }

        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<Domain.Enums.LeadStatus>(status, true, out var st) && Enum.IsDefined(st))
        {
            query = query.Where(l => l.Status == st);
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(l => l.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, total);
    }

    public async Task<Lead> AddAsync(Lead lead, CancellationToken ct = default)
    {
        _db.Leads.Add(lead);
        await _db.SaveChangesAsync(ct);
        return lead;
    }

    public async Task UpdateAsync(Lead lead, CancellationToken ct = default)
    {
        _db.Leads.Update(lead);
        await _db.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(Lead lead, CancellationToken ct = default)
    {
        _db.Leads.Remove(lead);
        await _db.SaveChangesAsync(ct);
    }

    public Task<bool> EmailExistsAsync(string email, Guid? excludeId = null, CancellationToken ct = default)
    {
        var q = _db.Leads.AsQueryable().Where(l => l.Email == email);
        if (excludeId.HasValue) q = q.Where(l => l.Id != excludeId.Value);
        return q.AnyAsync(ct);
    }

    public async Task<Dictionary<string, int>> GetStatusCountsAsync(CancellationToken ct = default)
    {
        var raw = await _db.Leads.AsNoTracking()
            .GroupBy(l => l.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        return Enum.GetNames<Domain.Enums.LeadStatus>()
            .ToDictionary(name => name, name =>
            {
                var match = raw.FirstOrDefault(r => r.Status.ToString() == name);
                return match?.Count ?? 0;
            });
    }
}

public class LeadActivityRepository : Domain.Interfaces.ILeadActivityRepository
{
    private readonly AppDbContext _db;
    public LeadActivityRepository(AppDbContext db) => _db = db;

    public async Task AddAsync(LeadActivity activity, CancellationToken ct = default)
    {
        _db.LeadActivities.Add(activity);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<LeadActivity>> GetByLeadIdAsync(Guid leadId, CancellationToken ct = default)
    {
        return await _db.LeadActivities.AsNoTracking()
            .Where(a => a.LeadId == leadId)
            .OrderByDescending(a => a.CreatedAtUtc)
            .Take(100)
            .ToListAsync(ct);
    }
}
