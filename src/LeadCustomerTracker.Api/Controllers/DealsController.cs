using LeadCustomerTracker.Api.Data;
using LeadCustomerTracker.Api.DTOs;
using LeadCustomerTracker.Api.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LeadCustomerTracker.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class DealsController : ControllerBase
{
    private readonly CrmDbContext _db;

    public DealsController(CrmDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<ActionResult<object>> GetDeals(
        [FromQuery] string? search,
        [FromQuery] DealStage? stage,
        [FromQuery] int? customerId)
    {
        var query = _db.Deals
            .AsNoTracking()
            .Include(d => d.Customer)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(d =>
                d.Title.ToLower().Contains(term) ||
                (d.Customer != null && d.Customer.CompanyName.ToLower().Contains(term)));
        }

        if (stage.HasValue)
        {
            query = query.Where(d => d.Stage == stage.Value);
        }

        if (customerId.HasValue)
        {
            query = query.Where(d => d.CustomerId == customerId.Value);
        }

        var items = await query
            .OrderByDescending(d => d.UpdatedAt)
            .Select(d => new
            {
                d.Id,
                d.Title,
                d.CustomerId,
                CustomerName = d.Customer != null ? d.Customer.CompanyName : string.Empty,
                d.Stage,
                d.Amount,
                d.Probability,
                d.ExpectedCloseDate,
                d.Notes,
                d.CreatedAt,
                d.UpdatedAt
            })
            .ToListAsync();

        return Ok(new { total = items.Count, items });
    }

    [HttpGet("pipeline-summary")]
    public async Task<ActionResult<object>> GetPipelineSummary()
    {
        var deals = await _db.Deals.AsNoTracking().ToListAsync();
        var byStage = Enum.GetValues<DealStage>()
            .Select(stage => new
            {
                stage = stage.ToString(),
                count = deals.Count(d => d.Stage == stage),
                totalAmount = deals.Where(d => d.Stage == stage).Sum(d => d.Amount)
            });

        return Ok(new
        {
            totalDeals = deals.Count,
            totalPipelineAmount = deals.Where(d => d.Stage != DealStage.ClosedLost).Sum(d => d.Amount),
            wonAmount = deals.Where(d => d.Stage == DealStage.ClosedWon).Sum(d => d.Amount),
            stages = byStage
        });
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<Deal>> GetDeal(int id)
    {
        var deal = await _db.Deals
            .AsNoTracking()
            .Include(d => d.Customer)
            .FirstOrDefaultAsync(d => d.Id == id);

        if (deal is null)
        {
            return NotFound(new ProblemDetails { Title = "Deal not found", Detail = $"Deal #{id} does not exist." });
        }

        return Ok(deal);
    }

    [HttpPost]
    public async Task<ActionResult<Deal>> CreateDeal([FromBody] DealCreateDto dto)
    {
        var customerExists = await _db.Customers.AnyAsync(c => c.Id == dto.CustomerId);
        if (!customerExists)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Invalid Customer",
                Detail = $"Customer #{dto.CustomerId} does not exist."
            });
        }

        var deal = new Deal
        {
            Title = dto.Title.Trim(),
            CustomerId = dto.CustomerId,
            Stage = dto.Stage,
            Amount = dto.Amount,
            Probability = dto.Stage == DealStage.ClosedWon ? 100 : (dto.Stage == DealStage.ClosedLost ? 0 : dto.Probability),
            ExpectedCloseDate = dto.ExpectedCloseDate,
            Notes = dto.Notes?.Trim(),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        _db.Deals.Add(deal);
        await _db.SaveChangesAsync();

        return CreatedAtAction(nameof(GetDeal), new { id = deal.Id }, deal);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<Deal>> UpdateDeal(int id, [FromBody] DealUpdateDto dto)
    {
        var deal = await _db.Deals.FindAsync(id);
        if (deal is null)
        {
            return NotFound(new ProblemDetails { Title = "Deal not found", Detail = $"Deal #{id} does not exist." });
        }

        var customerExists = await _db.Customers.AnyAsync(c => c.Id == dto.CustomerId);
        if (!customerExists)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Invalid Customer",
                Detail = $"Customer #{dto.CustomerId} does not exist."
            });
        }

        deal.Title = dto.Title.Trim();
        deal.CustomerId = dto.CustomerId;
        deal.Stage = dto.Stage;
        deal.Amount = dto.Amount;
        deal.Probability = dto.Probability;
        deal.ExpectedCloseDate = dto.ExpectedCloseDate;
        deal.Notes = dto.Notes?.Trim();
        deal.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();
        return Ok(deal);
    }

    [HttpPatch("{id:int}/stage")]
    public async Task<ActionResult<Deal>> PatchStage(int id, [FromBody] DealStagePatchDto dto)
    {
        var deal = await _db.Deals.FindAsync(id);
        if (deal is null)
        {
            return NotFound(new ProblemDetails { Title = "Deal not found", Detail = $"Deal #{id} does not exist." });
        }

        deal.Stage = dto.Stage;
        deal.Probability = dto.Stage switch
        {
            DealStage.Prospecting => 20,
            DealStage.Qualification => 40,
            DealStage.Proposal => 60,
            DealStage.Negotiation => 80,
            DealStage.ClosedWon => 100,
            DealStage.ClosedLost => 0,
            _ => deal.Probability
        };
        deal.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();
        return Ok(deal);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeleteDeal(int id)
    {
        var deal = await _db.Deals.FindAsync(id);
        if (deal is null)
        {
            return NotFound(new ProblemDetails { Title = "Deal not found", Detail = $"Deal #{id} does not exist." });
        }

        _db.Deals.Remove(deal);
        await _db.SaveChangesAsync();
        return NoContent();
    }
}
