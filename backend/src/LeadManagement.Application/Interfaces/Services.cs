using LeadManagement.Application.DTOs;
using LeadManagement.Domain.Entities;
using LeadManagement.Domain.Enums;

namespace LeadManagement.Application.Interfaces;

public interface ILeadService
{
    Task<PagedResult<LeadListItemDto>> GetLeadsAsync(string? search, string? status, int page, int pageSize, CancellationToken ct = default);
    Task<LeadDto?> GetLeadAsync(Guid id, CancellationToken ct = default);
    Task<LeadDto> CreateLeadAsync(LeadCreateRequest request, CancellationToken ct = default);
    Task<LeadDto?> UpdateLeadAsync(Guid id, LeadUpdateRequest request, CancellationToken ct = default);
    Task<bool> DeleteLeadAsync(Guid id, CancellationToken ct = default);
    Task<LeadStatsDto> GetStatsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<LeadActivityDto>> GetActivitiesAsync(Guid leadId, CancellationToken ct = default);
    Task<AiInsightDto?> GenerateAiInsightAsync(Guid leadId, CancellationToken ct = default);
}

public interface ICompanyEnrichmentService
{
    Task<CompanyEnrichmentResult?> EnrichByDomainAsync(string domain, CancellationToken ct = default);
}

public record CompanyEnrichmentResult(
    string? Name,
    string? Domain,
    string? Description,
    string? Location,
    int? EmployeeCount,
    string? Industry,
    string? LogoUrl,
    string Provider
);

public interface IAiInsightsService
{
    Task<AiInsightResult> AnalyzeLeadAsync(Lead lead, CancellationToken ct = default);
}

public record AiInsightResult(string Summary, string RecommendedNextAction, LeadCategory Category, int Score, string Provider);
