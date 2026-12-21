using LeadManagement.Domain.Enums;

namespace LeadManagement.Domain.Entities;

public class Lead
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Company { get; set; }
    public string? Phone { get; set; }
    public string? Message { get; set; }
    public LeadSource Source { get; set; } = LeadSource.Website;
    public LeadStatus Status { get; set; } = LeadStatus.New;
    public decimal? EstimatedValue { get; set; }

    public string? AiSummary { get; set; }
    public string? AiRecommendedNextAction { get; set; }
    public LeadCategory? AiCategory { get; set; }
    public int? AiScore { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public List<LeadActivity> Activities { get; set; } = new();
}
