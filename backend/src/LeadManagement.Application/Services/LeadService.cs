using System.Text.RegularExpressions;
using LeadManagement.Application.DTOs;
using LeadManagement.Application.Interfaces;
using LeadManagement.Domain.Entities;
using LeadManagement.Domain.Enums;
using LeadManagement.Domain.Interfaces;

namespace LeadManagement.Application.Services;

public class LeadService : ILeadService
{
    private readonly ILeadRepository _leads;
    private readonly ILeadActivityRepository _activities;
    private readonly IAiInsightsService _ai;
    private static readonly Regex EmailRegex = new(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public LeadService(ILeadRepository leads, ILeadActivityRepository activities, IAiInsightsService ai)
    {
        _leads = leads;
        _activities = activities;
        _ai = ai;
    }

    public async Task<PagedResult<LeadListItemDto>> GetLeadsAsync(string? search, string? status, int page, int pageSize, CancellationToken ct = default)
    {
        page = page < 1 ? 1 : page;
        pageSize = Math.Clamp(pageSize, 1, 100);
        var (items, total) = await _leads.GetPagedAsync(search?.Trim(), status, page, pageSize, ct);
        return new PagedResult<LeadListItemDto>(items.Select(ToListItem).ToList(), total, page, pageSize);
    }

    public async Task<LeadDto?> GetLeadAsync(Guid id, CancellationToken ct = default)
    {
        var lead = await _leads.GetByIdAsync(id, ct);
        return lead is null ? null : ToDto(lead);
    }

    public async Task<LeadDto> CreateLeadAsync(LeadCreateRequest request, CancellationToken ct = default)
    {
        Validate(request.FullName, request.Email, request.Source, request.Status, request.EstimatedValue, request.Message);
        var email = NormalizeEmail(request.Email);
        if (await _leads.EmailExistsAsync(email, null, ct))
            throw new InvalidOperationException("A lead with this email already exists.");

        var lead = new Lead
        {
            FullName = request.FullName.Trim(),
            Email = email,
            Company = Clean(request.Company),
            Phone = Clean(request.Phone),
            Message = Clean(request.Message),
            Source = request.Source,
            Status = request.Status,
            EstimatedValue = request.EstimatedValue,
            CreatedAtUtc = DateTime.UtcNow,
            UpdatedAtUtc = DateTime.UtcNow
        };

        await _leads.AddAsync(lead, ct);
        await _activities.AddAsync(new LeadActivity
        {
            LeadId = lead.Id,
            Type = "note",
            Message = "Lead created.",
            CreatedAtUtc = DateTime.UtcNow
        }, ct);

        // Best-effort AI analysis on create (core requirement) - never block lead capture.
        try
        {
            await ApplyAiInsightAsync(lead, ct, "AI analysis completed on create");
        }
        catch
        {
            // ignored: lead is already saved; analysis can be retried via endpoint
        }

        return ToDto(lead);
    }

    public async Task<LeadDto?> UpdateLeadAsync(Guid id, LeadUpdateRequest request, CancellationToken ct = default)
    {
        Validate(request.FullName, request.Email, request.Source, request.Status, request.EstimatedValue, request.Message);
        var lead = await _leads.GetByIdAsync(id, ct);
        if (lead is null) return null;

        var email = NormalizeEmail(request.Email);
        if (await _leads.EmailExistsAsync(email, id, ct))
            throw new InvalidOperationException("A lead with this email already exists.");

        var oldStatus = lead.Status;
        lead.FullName = request.FullName.Trim();
        lead.Email = email;
        lead.Company = Clean(request.Company);
        lead.Phone = Clean(request.Phone);
        lead.Message = Clean(request.Message);
        lead.Source = request.Source;
        lead.Status = request.Status;
        lead.EstimatedValue = request.EstimatedValue;
        lead.UpdatedAtUtc = DateTime.UtcNow;

        await _leads.UpdateAsync(lead, ct);

        await _activities.AddAsync(new LeadActivity
        {
            LeadId = lead.Id,
            Type = oldStatus != lead.Status ? "status_change" : "note",
            Message = oldStatus != lead.Status
                ? $"Status changed from {oldStatus} to {lead.Status}."
                : "Lead details updated.",
            CreatedAtUtc = DateTime.UtcNow
        }, ct);

        return ToDto(lead);
    }

    public async Task<bool> DeleteLeadAsync(Guid id, CancellationToken ct = default)
    {
        var lead = await _leads.GetByIdAsync(id, ct);
        if (lead is null) return false;
        await _leads.DeleteAsync(lead, ct);
        return true;
    }

    public async Task<LeadStatsDto> GetStatsAsync(CancellationToken ct = default)
    {
        var counts = await _leads.GetStatusCountsAsync(ct);
        var total = counts.Values.Sum();
        var (items, _) = await _leads.GetPagedAsync(null, null, 1, 1000, ct);
        var analyzed = Enum.GetNames<LeadCategory>().ToDictionary(n => n, n => items.Count(x => x.AiCategory?.ToString() == n));
        return new LeadStatsDto(total, counts, analyzed);
    }

    public async Task<IReadOnlyList<LeadActivityDto>> GetActivitiesAsync(Guid leadId, CancellationToken ct = default)
    {
        var items = await _activities.GetByLeadIdAsync(leadId, ct);
        return items.Select(a => new LeadActivityDto(a.Id, a.Type, a.Message, a.CreatedAtUtc)).ToList();
    }

    public async Task<AiInsightDto?> GenerateAiInsightAsync(Guid leadId, CancellationToken ct = default)
    {
        var lead = await _leads.GetByIdAsync(leadId, ct);
        if (lead is null) return null;
        var result = await ApplyAiInsightAsync(lead, ct, "AI analysis requested");
        return new AiInsightDto(result.Summary, result.RecommendedNextAction, result.Category.ToString(), Math.Clamp(result.Score, 0, 100), result.Provider);
    }

    private async Task<AiInsightResult> ApplyAiInsightAsync(Lead lead, CancellationToken ct, string activityPrefix)
    {
        var result = await _ai.AnalyzeLeadAsync(lead, ct);
        lead.AiSummary = result.Summary;
        lead.AiRecommendedNextAction = result.RecommendedNextAction;
        lead.AiCategory = result.Category;
        lead.AiScore = Math.Clamp(result.Score, 0, 100);
        lead.UpdatedAtUtc = DateTime.UtcNow;
        await _leads.UpdateAsync(lead, ct);

        await _activities.AddAsync(new LeadActivity
        {
            LeadId = lead.Id,
            Type = "ai",
            Message = $"{activityPrefix} ({result.Provider}). Category: {result.Category}, Score: {lead.AiScore}.",
            CreatedAtUtc = DateTime.UtcNow
        }, ct);
        return result;
    }

    private static void Validate(string fullName, string email, LeadSource source, LeadStatus status, decimal? estimatedValue, string? message)
    {
        if (string.IsNullOrWhiteSpace(fullName) || fullName.Trim().Length < 2)
            throw new ArgumentException("Full name is required.");
        if (fullName.Trim().Length > 120)
            throw new ArgumentException("Full name is too long.");
        if (string.IsNullOrWhiteSpace(email) || !EmailRegex.IsMatch(email.Trim()) || email.Trim().Length > 256)
            throw new ArgumentException("A valid email is required.");
        if (!Enum.IsDefined(source))
            throw new ArgumentException("A valid source is required.");
        if (!Enum.IsDefined(status))
            throw new ArgumentException("A valid status is required.");
        if (estimatedValue.HasValue && estimatedValue.Value < 0)
            throw new ArgumentException("Estimated value cannot be negative.");
        if (message != null && message.Length > 4000)
            throw new ArgumentException("Message is too long.");
    }

    private static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();
    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static LeadDto ToDto(Lead l) => new(
        l.Id, l.FullName, l.Email, l.Company, l.Phone, l.Message, l.Source, l.Status,
        l.EstimatedValue, l.AiSummary, l.AiRecommendedNextAction, l.AiCategory, l.AiScore, l.CreatedAtUtc, l.UpdatedAtUtc);

    private static LeadListItemDto ToListItem(Lead l) => new(
        l.Id, l.FullName, l.Email, l.Company, l.Status, l.AiCategory, l.AiScore, l.CreatedAtUtc);
}


