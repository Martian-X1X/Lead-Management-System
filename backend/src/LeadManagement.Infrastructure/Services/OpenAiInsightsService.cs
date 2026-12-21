using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using LeadManagement.Application.Interfaces;
using LeadManagement.Domain.Entities;
using LeadManagement.Domain.Enums;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LeadManagement.Infrastructure.Services;

public class OpenAiOptions
{
    public string ApiKey { get; set; } = string.Empty;
    public string Model { get; set; } = "gpt-4o-mini";
    public string BaseUrl { get; set; } = "https://api.openai.com/v1/";
}

public class OpenAiInsightsService : IAiInsightsService
{
    private readonly HttpClient _http;
    private readonly OpenAiOptions _options;
    private readonly ILogger<OpenAiInsightsService> _logger;

    public OpenAiInsightsService(HttpClient http, IOptions<OpenAiOptions> options, ILogger<OpenAiInsightsService> logger)
    {
        _http = http;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<AiInsightResult> AnalyzeLeadAsync(Lead lead, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(_options.ApiKey))
        {
            return BuildFallback(lead, "local-fallback");
        }

        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, "chat/completions");
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ApiKey);

            var prompt = BuildPrompt(lead);
            var payload = new
            {
                model = _options.Model,
                temperature = 0.2,
                response_format = new { type = "json_object" },
                messages = new object[]
                {
                    new { role = "system", content = "You analyze sales leads. Return strict JSON with keys: category, summary, recommendedNextAction, score. category must be one of: Hot, Warm, Cold. summary must be under 60 words. recommendedNextAction must be under 30 words. score must be an integer 0-100." },
                    new { role = "user", content = prompt }
                }
            };

            req.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            using var resp = await _http.SendAsync(req, ct);
            if (!resp.IsSuccessStatusCode)
            {
                var body = await resp.Content.ReadAsStringAsync(ct);
                _logger.LogWarning("OpenAI request failed. Status={Status} BodyLength={Len}", (int)resp.StatusCode, body?.Length ?? 0);
                return BuildFallback(lead, "local-fallback");
            }

            using var stream = await resp.Content.ReadAsStreamAsync(ct);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
            var content = doc.RootElement
                .GetProperty("choices")[0]
                .GetProperty("message")
                .GetProperty("content")
                .GetString();

            if (string.IsNullOrWhiteSpace(content))
                return BuildFallback(lead, "local-fallback");

            var parsed = JsonDocument.Parse(content).RootElement;
            var summary = parsed.TryGetProperty("summary", out var s) ? s.GetString() : null;
            var next = parsed.TryGetProperty("recommendedNextAction", out var n) ? n.GetString() : null;
            var categoryStr = parsed.TryGetProperty("category", out var c) ? c.GetString() : null;
            var score = parsed.TryGetProperty("score", out var sc) && sc.TryGetInt32(out var sv) ? sv : ScoreLead(lead);

            if (string.IsNullOrWhiteSpace(summary) || string.IsNullOrWhiteSpace(next) || string.IsNullOrWhiteSpace(categoryStr))
                return BuildFallback(lead, "local-fallback");

            var category = ParseCategory(categoryStr, score);
            return new AiInsightResult(summary.Trim(), next.Trim(), category, Math.Clamp(score, 0, 100), "openai");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "OpenAI insight generation failed, using fallback");
            return BuildFallback(lead, "local-fallback");
        }
    }

    private static string BuildPrompt(Lead lead)
    {
        return $"Lead:\nName: {lead.FullName}\nEmail: {lead.Email}\nCompany: {lead.Company ?? "-"}\nPhone: {lead.Phone ?? "-"}\nStatus: {lead.Status}\nSource: {lead.Source}\nEstimatedValue: {lead.EstimatedValue?.ToString() ?? "-"}\nMessage: {lead.Message ?? "-"}";
    }

    private static AiInsightResult BuildFallback(Lead lead, string provider)
    {
        var score = ScoreLead(lead);
        var category = CategoryFromScore(score);
        var summary = $"{lead.FullName}{(lead.Company is null ? "" : $" from {lead.Company}")} is a {category.ToString().ToLowerInvariant()} lead ({lead.Status}). " +
                      $"Source: {lead.Source}. " +
                      (string.IsNullOrWhiteSpace(lead.Message) ? "No message provided." : $"Message indicates: {Truncate(lead.Message!, 80)}");
        var next = category switch
        {
            LeadCategory.Hot => "Contact within 24 hours and book a discovery call.",
            LeadCategory.Warm => "Send a tailored follow-up and qualify budget/timeline.",
            _ => "Nurture with helpful info and recheck interest later."
        };
        return new AiInsightResult(summary, next, category, score, provider);
    }

    private static int ScoreLead(Lead lead)
    {
        var score = 25;
        if (!string.IsNullOrWhiteSpace(lead.Company)) score += 10;
        if (!string.IsNullOrWhiteSpace(lead.Phone)) score += 10;
        if (!string.IsNullOrWhiteSpace(lead.Message)) score += Math.Min(15, lead.Message.Length / 20);
        if (lead.EstimatedValue.HasValue) score += lead.EstimatedValue.Value >= 10000 ? 20 : 10;
        score += lead.Status switch
        {
            LeadStatus.New => 0,
            LeadStatus.Contacted => 10,
            LeadStatus.Qualified => 20,
            LeadStatus.Closed => -5,
            _ => 0
        };
        score += lead.Source switch
        {
            LeadSource.Referral => 10,
            LeadSource.LinkedIn => 5,
            LeadSource.Website => 5,
            _ => 0
        };

        // simple intent hints from message
        var msg = (lead.Message ?? string.Empty).ToLowerInvariant();
        if (msg.Contains("urgent") || msg.Contains("asap") || msg.Contains("buy") || msg.Contains("pricing") || msg.Contains("demo")) score += 10;
        if (msg.Contains("just browsing") || msg.Contains("not interested")) score -= 15;

        return Math.Clamp(score, 0, 100);
    }

    private static LeadCategory CategoryFromScore(int score)
    {
        if (score >= 70) return LeadCategory.Hot;
        if (score >= 40) return LeadCategory.Warm;
        return LeadCategory.Cold;
    }

    private static LeadCategory ParseCategory(string value, int score)
    {
        return value.Trim().ToLowerInvariant() switch
        {
            "hot" => LeadCategory.Hot,
            "warm" => LeadCategory.Warm,
            "cold" => LeadCategory.Cold,
            _ => CategoryFromScore(score)
        };
    }

    private static string Truncate(string value, int max)
    {
        if (string.IsNullOrEmpty(value) || value.Length <= max) return value;
        return value.Substring(0, max).Trim() + "...";
    }
}
