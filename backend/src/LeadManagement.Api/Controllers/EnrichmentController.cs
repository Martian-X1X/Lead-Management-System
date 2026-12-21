using System.Text.RegularExpressions;
using LeadManagement.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace LeadManagement.Api.Controllers;

[ApiController]
[Route("api/enrichment")]
public class EnrichmentController : ControllerBase
{
    private static readonly Regex DomainRegex = new(@"^(?!-)[A-Za-z0-9-]{1,63}(?<!-)(\.[A-Za-z]{2,})+$", RegexOptions.Compiled);
    private readonly ICompanyEnrichmentService _enrichment;
    public EnrichmentController(ICompanyEnrichmentService enrichment) => _enrichment = enrichment;

    [HttpGet("company")]
    public async Task<IActionResult> Enrich([FromQuery] string domain, CancellationToken ct)
    {
        var normalized = Normalize(domain);
        if (string.IsNullOrWhiteSpace(normalized) || !DomainRegex.IsMatch(normalized))
            return BadRequest(new { message = "A valid domain is required (e.g. example.com)." });

        try
        {
            var result = await _enrichment.EnrichByDomainAsync(normalized, ct);
            if (result is null) return NotFound(new { message = "No company data found for that domain." });
            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            // configuration or upstream failure - do not leak provider details
            return StatusCode(502, new { message = ex.Message });
        }
    }

    private static string Normalize(string? domain)
    {
        var v = (domain ?? string.Empty).Trim().ToLowerInvariant();
        if (v.Contains('@')) v = v.Split('@').Last();
        v = v.Replace("https://", "").Replace("http://", "").Trim().TrimEnd('/');
        if (v.StartsWith("www.")) v = v[4..];
        var slash = v.IndexOf('/');
        if (slash >= 0) v = v[..slash];
        return v;
    }
}

