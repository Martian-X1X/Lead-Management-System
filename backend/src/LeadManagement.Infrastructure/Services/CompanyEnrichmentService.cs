using System.Net.Http.Json;
using System.Text.Json;
using LeadManagement.Application.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LeadManagement.Infrastructure.Services;

public class CompanyEnrichmentOptions
{
    public string ApiKey { get; set; } = string.Empty;
    public string BaseUrl { get; set; } = "https://companyenrichment.abstractapi.com/v1/";
}

public class CompanyEnrichmentService : ICompanyEnrichmentService
{
    private readonly HttpClient _http;
    private readonly CompanyEnrichmentOptions _options;
    private readonly ILogger<CompanyEnrichmentService> _logger;

    public CompanyEnrichmentService(HttpClient http, IOptions<CompanyEnrichmentOptions> options, ILogger<CompanyEnrichmentService> logger)
    {
        _http = http;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<CompanyEnrichmentResult?> EnrichByDomainAsync(string domain, CancellationToken ct = default)
    {
        domain = NormalizeDomain(domain);
        if (string.IsNullOrWhiteSpace(domain))
            throw new ArgumentException("A valid domain is required.");

        if (string.IsNullOrWhiteSpace(_options.ApiKey))
            throw new InvalidOperationException("Company enrichment API key is not configured.");

        var url = $"{_options.BaseUrl}?api_key={Uri.EscapeDataString(_options.ApiKey)}&domain={Uri.EscapeDataString(domain)}";
        using var response = await _http.GetAsync(url, ct);

        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            return null;

        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(ct);
            _logger.LogWarning("Company enrichment failed. Status={Status} BodyLength={Length}", (int)response.StatusCode, body?.Length ?? 0);
            throw new InvalidOperationException("Company enrichment provider request failed.");
        }

        using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
        var root = doc.RootElement;

        // AbstractAPI returns fields like name, domain, year_founded, industry, employees_count, locality, country.
        string? name = GetString(root, "name");
        string? domainOut = GetString(root, "domain") ?? domain;
        string? locality = GetString(root, "locality");
        string? country = GetString(root, "country");
        string? location = string.Join(", ", new[] { locality, country }.Where(s => !string.IsNullOrWhiteSpace(s)));
        int? employees = GetInt(root, "employees_count");
        string? industry = GetString(root, "industry");

        if (string.IsNullOrWhiteSpace(name) && string.IsNullOrWhiteSpace(industry) && string.IsNullOrWhiteSpace(location))
            return null;

        return new CompanyEnrichmentResult(
            Name: name,
            Domain: domainOut,
            Description: industry is null ? null : $"Industry: {industry}",
            Location: string.IsNullOrWhiteSpace(location) ? null : location,
            EmployeeCount: employees,
            Industry: industry,
            LogoUrl: null,
            Provider: "abstractapi.companyenrichment"
        );
    }

    private static string NormalizeDomain(string domain)
    {
        domain = (domain ?? string.Empty).Trim().ToLowerInvariant();
        domain = domain.Replace("https://", "").Replace("http://", "").Trim('/');
        if (domain.Contains('/')) domain = domain.Split('/')[0];
        // basic allowlist: letters, digits, dots, hyphens
        if (domain.Length == 0 || domain.Length > 253) return string.Empty;
        foreach (var ch in domain)
        {
            if (!(char.IsLetterOrDigit(ch) || ch == '.' || ch == '-')) return string.Empty;
        }
        if (!domain.Contains('.')) return string.Empty;
        return domain;
    }

    private static string? GetString(JsonElement root, string name)
    {
        if (root.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String)
        {
            var v = p.GetString();
            return string.IsNullOrWhiteSpace(v) ? null : v;
        }
        return null;
    }

    private static int? GetInt(JsonElement root, string name)
    {
        if (root.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.Number && p.TryGetInt32(out var i))
            return i;
        return null;
    }
}
