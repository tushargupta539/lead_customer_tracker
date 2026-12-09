using LeadCustomerTracker.Api.Data;
using LeadCustomerTracker.Api.DTOs;
using LeadCustomerTracker.Api.Models;
using LeadCustomerTracker.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LeadCustomerTracker.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class LeadsController : ControllerBase
{
    private readonly CrmDbContext _db;
    private readonly ILeadConversionService _conversionService;

    public LeadsController(CrmDbContext db, ILeadConversionService conversionService)
    {
        _db = db;
        _conversionService = conversionService;
    }

    [HttpGet]
    public async Task<ActionResult<object>> GetLeads(
        [FromQuery] string? search,
        [FromQuery] LeadStatus? status,
        [FromQuery] LeadSource? source,
        [FromQuery] string? sort = "newest")
    {
        var query = _db.Leads.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(l =>
                l.FullName.ToLower().Contains(term) ||
                l.Email.ToLower().Contains(term) ||
                l.Company.ToLower().Contains(term));
        }

        if (status.HasValue)
        {
            query = query.Where(l => l.Status == status.Value);
        }

        if (source.HasValue)
        {
            query = query.Where(l => l.Source == source.Value);
        }

        query = sort?.ToLowerInvariant() switch
        {
            "value_desc" => query.OrderByDescending(l => (double)l.EstimatedValue),
            "value_asc" => query.OrderBy(l => (double)l.EstimatedValue),
            "name" => query.OrderBy(l => l.FullName),
            _ => query.OrderByDescending(l => l.CreatedAt)
        };

        var items = await query.ToListAsync();
        return Ok(new { total = items.Count, items });
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<Lead>> GetLead(int id)
    {
        var lead = await _db.Leads
            .AsNoTracking()
            .Include(l => l.ConvertedCustomer)
            .Include(l => l.Activities.OrderByDescending(a => a.CreatedAt))
            .FirstOrDefaultAsync(l => l.Id == id);

        if (lead is null)
        {
            return NotFound(new ProblemDetails { Title = "Lead not found", Detail = $"Lead #{id} does not exist." });
        }

        return Ok(lead);
    }

    [HttpPost]
    public async Task<ActionResult<Lead>> CreateLead([FromBody] LeadCreateDto dto)
    {
        var normalizedEmail = dto.Email.Trim().ToLowerInvariant();
        if (await _db.Leads.AnyAsync(l => l.Email.ToLower() == normalizedEmail))
        {
            return Conflict(new ProblemDetails
            {
                Title = "Duplicate Lead Email",
                Detail = $"A lead with email '{dto.Email}' already exists."
            });
        }

        var lead = new Lead
        {
            FullName = dto.FullName.Trim(),
            Email = normalizedEmail,
            Phone = dto.Phone?.Trim(),
            Company = dto.Company.Trim(),
            JobTitle = dto.JobTitle?.Trim(),
            Source = dto.Source,
            Status = dto.Status,
            EstimatedValue = dto.EstimatedValue,
            Notes = dto.Notes?.Trim(),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        _db.Leads.Add(lead);
        await _db.SaveChangesAsync();

        return CreatedAtAction(nameof(GetLead), new { id = lead.Id }, lead);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<Lead>> UpdateLead(int id, [FromBody] LeadUpdateDto dto)
    {
        var lead = await _db.Leads.FindAsync(id);
        if (lead is null)
        {
            return NotFound(new ProblemDetails { Title = "Lead not found", Detail = $"Lead #{id} does not exist." });
        }

        var normalizedEmail = dto.Email.Trim().ToLowerInvariant();
        if (await _db.Leads.AnyAsync(l => l.Id != id && l.Email.ToLower() == normalizedEmail))
        {
            return Conflict(new ProblemDetails
            {
                Title = "Duplicate Lead Email",
                Detail = $"Another lead with email '{dto.Email}' already exists."
            });
        }

        lead.FullName = dto.FullName.Trim();
        lead.Email = normalizedEmail;
        lead.Phone = dto.Phone?.Trim();
        lead.Company = dto.Company.Trim();
        lead.JobTitle = dto.JobTitle?.Trim();
        lead.Source = dto.Source;
        lead.Status = dto.Status;
        lead.EstimatedValue = dto.EstimatedValue;
        lead.Notes = dto.Notes?.Trim();
        lead.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();
        return Ok(lead);
    }

    [HttpPatch("{id:int}/status")]
    public async Task<ActionResult<Lead>> PatchStatus(int id, [FromBody] LeadStatusPatchDto dto)
    {
        var lead = await _db.Leads.FindAsync(id);
        if (lead is null)
        {
            return NotFound(new ProblemDetails { Title = "Lead not found", Detail = $"Lead #{id} does not exist." });
        }

        lead.Status = dto.Status;
        lead.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        return Ok(lead);
    }

    [HttpPost("{id:int}/convert")]
    public async Task<ActionResult<object>> ConvertLead(int id, [FromBody] ConvertLeadRequestDto? dto)
    {
        try
        {
            var result = await _conversionService.ConvertLeadAsync(id, dto ?? new ConvertLeadRequestDto(null));
            return Ok(new
            {
                message = "Lead converted successfully.",
                leadId = result.Lead.Id,
                customerId = result.Customer.Id,
                dealId = result.Deal?.Id,
                customer = result.Customer,
                deal = result.Deal
            });
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new ProblemDetails { Title = "Lead not found", Detail = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new ProblemDetails { Title = "Conversion conflict", Detail = ex.Message });
        }
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeleteLead(int id)
    {
        var lead = await _db.Leads.FindAsync(id);
        if (lead is null)
        {
            return NotFound(new ProblemDetails { Title = "Lead not found", Detail = $"Lead #{id} does not exist." });
        }

        _db.Leads.Remove(lead);
        await _db.SaveChangesAsync();
        return NoContent();
    }
}
