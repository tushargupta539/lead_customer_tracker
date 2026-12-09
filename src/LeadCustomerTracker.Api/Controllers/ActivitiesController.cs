using LeadCustomerTracker.Api.Data;
using LeadCustomerTracker.Api.DTOs;
using LeadCustomerTracker.Api.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LeadCustomerTracker.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ActivitiesController : ControllerBase
{
    private readonly CrmDbContext _db;

    public ActivitiesController(CrmDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<ActionResult<object>> GetActivities(
        [FromQuery] int? leadId,
        [FromQuery] int? customerId,
        [FromQuery] int? dealId,
        [FromQuery] ActivityType? type)
    {
        var query = _db.Activities
            .AsNoTracking()
            .Include(a => a.Lead)
            .Include(a => a.Customer)
            .Include(a => a.Deal)
            .AsQueryable();

        if (leadId.HasValue)
        {
            query = query.Where(a => a.LeadId == leadId.Value);
        }

        if (customerId.HasValue)
        {
            query = query.Where(a => a.CustomerId == customerId.Value);
        }

        if (dealId.HasValue)
        {
            query = query.Where(a => a.DealId == dealId.Value);
        }

        if (type.HasValue)
        {
            query = query.Where(a => a.Type == type.Value);
        }

        var items = await query
            .OrderByDescending(a => a.CreatedAt)
            .Select(a => new
            {
                a.Id,
                a.Type,
                a.Subject,
                a.Description,
                a.LeadId,
                LeadName = a.Lead != null ? a.Lead.FullName : null,
                a.CustomerId,
                CustomerName = a.Customer != null ? a.Customer.CompanyName : null,
                a.DealId,
                DealTitle = a.Deal != null ? a.Deal.Title : null,
                a.DueDate,
                a.IsCompleted,
                a.CreatedAt
            })
            .ToListAsync();

        return Ok(new { total = items.Count, items });
    }

    [HttpPost]
    public async Task<ActionResult<Activity>> CreateActivity([FromBody] ActivityCreateDto dto)
    {
        if (!dto.LeadId.HasValue && !dto.CustomerId.HasValue && !dto.DealId.HasValue)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Missing Association",
                Detail = "An activity must reference at least one LeadId, CustomerId, or DealId."
            });
        }

        if (dto.LeadId.HasValue && !await _db.Leads.AnyAsync(l => l.Id == dto.LeadId.Value))
        {
            return BadRequest(new ProblemDetails { Title = "Invalid Lead", Detail = $"Lead #{dto.LeadId} does not exist." });
        }

        if (dto.CustomerId.HasValue && !await _db.Customers.AnyAsync(c => c.Id == dto.CustomerId.Value))
        {
            return BadRequest(new ProblemDetails { Title = "Invalid Customer", Detail = $"Customer #{dto.CustomerId} does not exist." });
        }

        if (dto.DealId.HasValue && !await _db.Deals.AnyAsync(d => d.Id == dto.DealId.Value))
        {
            return BadRequest(new ProblemDetails { Title = "Invalid Deal", Detail = $"Deal #{dto.DealId} does not exist." });
        }

        var activity = new Activity
        {
            Type = dto.Type,
            Subject = dto.Subject.Trim(),
            Description = dto.Description?.Trim(),
            LeadId = dto.LeadId,
            CustomerId = dto.CustomerId,
            DealId = dto.DealId,
            DueDate = dto.DueDate,
            IsCompleted = false,
            CreatedAt = DateTime.UtcNow
        };

        _db.Activities.Add(activity);
        await _db.SaveChangesAsync();

        return Created($"/api/activities/{activity.Id}", activity);
    }

    [HttpPatch("{id:int}/toggle")]
    public async Task<ActionResult<Activity>> ToggleComplete(int id)
    {
        var activity = await _db.Activities.FindAsync(id);
        if (activity is null)
        {
            return NotFound(new ProblemDetails { Title = "Activity not found", Detail = $"Activity #{id} does not exist." });
        }

        activity.IsCompleted = !activity.IsCompleted;
        await _db.SaveChangesAsync();

        return Ok(activity);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeleteActivity(int id)
    {
        var activity = await _db.Activities.FindAsync(id);
        if (activity is null)
        {
            return NotFound(new ProblemDetails { Title = "Activity not found", Detail = $"Activity #{id} does not exist." });
        }

        _db.Activities.Remove(activity);
        await _db.SaveChangesAsync();
        return NoContent();
    }
}
