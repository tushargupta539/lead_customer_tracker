using LeadCustomerTracker.Api.Data;
using LeadCustomerTracker.Api.DTOs;
using LeadCustomerTracker.Api.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LeadCustomerTracker.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class CustomersController : ControllerBase
{
    private readonly CrmDbContext _db;

    public CustomersController(CrmDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<ActionResult<object>> GetCustomers(
        [FromQuery] string? search,
        [FromQuery] CustomerTier? tier)
    {
        var query = _db.Customers
            .AsNoTracking()
            .Include(c => c.Deals)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(c =>
                c.CompanyName.ToLower().Contains(term) ||
                c.PrimaryContactName.ToLower().Contains(term) ||
                c.Email.ToLower().Contains(term) ||
                (c.Industry != null && c.Industry.ToLower().Contains(term)));
        }

        if (tier.HasValue)
        {
            query = query.Where(c => c.Tier == tier.Value);
        }

        var items = await query
            .OrderByDescending(c => c.CreatedAt)
            .Select(c => new
            {
                c.Id,
                c.CompanyName,
                c.PrimaryContactName,
                c.Email,
                c.Phone,
                c.Industry,
                c.Tier,
                c.ExternalCrmId,
                c.CreatedAt,
                DealCount = c.Deals.Count,
                TotalPipelineValue = c.Deals.Sum(d => (double)d.Amount)
            })
            .ToListAsync();

        return Ok(new { total = items.Count, items });
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<Customer>> GetCustomer(int id)
    {
        var customer = await _db.Customers
            .AsNoTracking()
            .Include(c => c.Deals)
            .Include(c => c.Activities.OrderByDescending(a => a.CreatedAt))
            .FirstOrDefaultAsync(c => c.Id == id);

        if (customer is null)
        {
            return NotFound(new ProblemDetails { Title = "Customer not found", Detail = $"Customer #{id} does not exist." });
        }

        return Ok(customer);
    }

    [HttpPost]
    public async Task<ActionResult<Customer>> CreateCustomer([FromBody] CustomerCreateDto dto)
    {
        var normalizedEmail = dto.Email.Trim().ToLowerInvariant();
        if (await _db.Customers.AnyAsync(c => c.Email.ToLower() == normalizedEmail))
        {
            return Conflict(new ProblemDetails
            {
                Title = "Duplicate Customer Email",
                Detail = $"A customer with email '{dto.Email}' already exists."
            });
        }

        var customer = new Customer
        {
            CompanyName = dto.CompanyName.Trim(),
            PrimaryContactName = dto.PrimaryContactName.Trim(),
            Email = normalizedEmail,
            Phone = dto.Phone?.Trim(),
            Industry = dto.Industry?.Trim(),
            Tier = dto.Tier,
            ExternalCrmId = dto.ExternalCrmId?.Trim(),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        _db.Customers.Add(customer);
        await _db.SaveChangesAsync();

        return CreatedAtAction(nameof(GetCustomer), new { id = customer.Id }, customer);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<Customer>> UpdateCustomer(int id, [FromBody] CustomerUpdateDto dto)
    {
        var customer = await _db.Customers.FindAsync(id);
        if (customer is null)
        {
            return NotFound(new ProblemDetails { Title = "Customer not found", Detail = $"Customer #{id} does not exist." });
        }

        var normalizedEmail = dto.Email.Trim().ToLowerInvariant();
        if (await _db.Customers.AnyAsync(c => c.Id != id && c.Email.ToLower() == normalizedEmail))
        {
            return Conflict(new ProblemDetails
            {
                Title = "Duplicate Customer Email",
                Detail = $"Another customer with email '{dto.Email}' already exists."
            });
        }

        customer.CompanyName = dto.CompanyName.Trim();
        customer.PrimaryContactName = dto.PrimaryContactName.Trim();
        customer.Email = normalizedEmail;
        customer.Phone = dto.Phone?.Trim();
        customer.Industry = dto.Industry?.Trim();
        customer.Tier = dto.Tier;
        customer.ExternalCrmId = dto.ExternalCrmId?.Trim();
        customer.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();
        return Ok(customer);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeleteCustomer(int id)
    {
        var customer = await _db.Customers.FindAsync(id);
        if (customer is null)
        {
            return NotFound(new ProblemDetails { Title = "Customer not found", Detail = $"Customer #{id} does not exist." });
        }

        _db.Customers.Remove(customer);
        await _db.SaveChangesAsync();
        return NoContent();
    }
}
