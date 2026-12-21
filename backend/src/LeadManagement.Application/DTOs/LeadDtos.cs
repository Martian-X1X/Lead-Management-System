using LeadManagement.Domain.Enums;

namespace LeadManagement.Application.DTOs;

public record LeadCreateRequest(
    string FullName,
    string Email,
    string? Company,
    string? Phone,
    string? Message,
    LeadSource Source,
    LeadStatus Status,
    decimal? EstimatedValue
);

public record LeadUpdateRequest(
    string FullName,
    string Email,
    string? Company,
    string? Phone,
    string? Message,
    LeadSource Source,
    LeadStatus Status,
    decimal? EstimatedValue
);

public record LeadDto(
    Guid Id,
    string FullName,
    string Email,
    string? Company,
    string? Phone,
    string? Message,
    LeadSource Source,
    LeadStatus Status,
    decimal? EstimatedValue,
    string? AiSummary,
    string? AiRecommendedNextAction,
    LeadCategory? AiCategory,
    int? AiScore,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc
);

public record LeadListItemDto(
    Guid Id,
    string FullName,
    string Email,
    string? Company,
    LeadStatus Status,
    LeadCategory? AiCategory,
    int? AiScore,
    DateTime CreatedAtUtc
);

public record PagedResult<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);

public record LeadStatsDto(int Total, Dictionary<string, int> ByStatus, Dictionary<string, int> ByCategory);

public record LeadActivityDto(Guid Id, string Type, string Message, DateTime CreatedAtUtc);

public record AiInsightDto(string Summary, string RecommendedNextAction, string Category, int Score, string Provider);
