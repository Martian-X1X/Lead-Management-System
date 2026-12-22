using LeadManagement.Application.DTOs;
using LeadManagement.Application.Interfaces;
using LeadManagement.Domain.Enums;
using Microsoft.AspNetCore.Mvc;

namespace LeadManagement.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class LeadsController : ControllerBase
{
    private readonly ILeadService _service;
    public LeadsController(ILeadService service) => _service = service;

    [HttpGet]
    public async Task<ActionResult<PagedResult<LeadListItemDto>>> GetLeads(
        [FromQuery] string? search,
        [FromQuery] string? status,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        if (!string.IsNullOrWhiteSpace(status) &&
            (!Enum.TryParse<LeadStatus>(status, true, out var parsedStatus) || !Enum.IsDefined(parsedStatus)))
            return BadRequest(new { message = "A valid status is required." });

        page = page < 1 ? 1 : page;
        pageSize = Math.Clamp(pageSize, 1, 100);
        var result = await _service.GetLeadsAsync(search, status, page, pageSize, ct);
        return Ok(result);
    }

    [HttpGet("stats")]
    public async Task<ActionResult<LeadStatsDto>> GetStats(CancellationToken ct)
    {
        return Ok(await _service.GetStatsAsync(ct));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<LeadDto>> GetLead(Guid id, CancellationToken ct)
    {
        var lead = await _service.GetLeadAsync(id, ct);
        return lead is null ? NotFound() : Ok(lead);
    }

    [HttpPost]
    public async Task<ActionResult<LeadDto>> CreateLead([FromBody] LeadCreateRequest request, CancellationToken ct)
    {
        try
        {
            var created = await _service.CreateLeadAsync(request, ct);
            return CreatedAtAction(nameof(GetLead), new { id = created.Id }, created);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<LeadDto>> UpdateLead(Guid id, [FromBody] LeadUpdateRequest request, CancellationToken ct)
    {
        try
        {
            var updated = await _service.UpdateLeadAsync(id, request, ct);
            return updated is null ? NotFound() : Ok(updated);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteLead(Guid id, CancellationToken ct)
    {
        var ok = await _service.DeleteLeadAsync(id, ct);
        return ok ? NoContent() : NotFound();
    }

    [HttpGet("{id:guid}/activities")]
    public async Task<ActionResult<IReadOnlyList<LeadActivityDto>>> GetActivities(Guid id, CancellationToken ct)
    {
        var lead = await _service.GetLeadAsync(id, ct);
        if (lead is null) return NotFound();
        return Ok(await _service.GetActivitiesAsync(id, ct));
    }

    [HttpPost("{id:guid}/ai-insight")]
    public async Task<ActionResult<AiInsightDto>> GenerateAiInsight(Guid id, CancellationToken ct)
    {
        var result = await _service.GenerateAiInsightAsync(id, ct);
        return result is null ? NotFound() : Ok(result);
    }
}

