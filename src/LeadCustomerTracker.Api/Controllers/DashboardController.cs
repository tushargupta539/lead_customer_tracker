using LeadCustomerTracker.Api.Data;
using LeadCustomerTracker.Api.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LeadCustomerTracker.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class DashboardController : ControllerBase
{
    private readonly CrmDbContext _db;

    public DashboardController(CrmDbContext db)
    {
        _db = db;
    }

    [HttpGet("summary")]
    public async Task<ActionResult<object>> GetSummary()
    {
        var leads = await _db.Leads.AsNoTracking().ToListAsync();
        var customersCount = await _db.Customers.CountAsync();
        var deals = await _db.Deals.AsNoTracking().ToListAsync();
        var openActivitiesCount = await _db.Activities.CountAsync(a => !a.IsCompleted);
        var recentSyncs = await _db.ConnectorLogs
            .AsNoTracking()
            .OrderByDescending(c => c.CreatedAt)
            .Take(5)
            .ToListAsync();

        var convertedCount = leads.Count(l => l.Status == LeadStatus.Converted);
        var conversionRate = leads.Count == 0
            ? 0
            : Math.Round((double)convertedCount / leads.Count * 100, 1);

        return Ok(new
        {
            totalLeads = leads.Count,
            qualifiedLeads = leads.Count(l => l.Status == LeadStatus.Qualified),
            convertedLeads = convertedCount,
            conversionRatePercent = conversionRate,
            totalCustomers = customersCount,
            activeDeals = deals.Count(d => d.Stage != DealStage.ClosedWon && d.Stage != DealStage.ClosedLost),
            pipelineValue = deals.Where(d => d.Stage != DealStage.ClosedLost).Sum(d => d.Amount),
            wonRevenue = deals.Where(d => d.Stage == DealStage.ClosedWon).Sum(d => d.Amount),
            openActivities = openActivitiesCount,
            leadStatusBreakdown = Enum.GetValues<LeadStatus>().Select(s => new
            {
                status = s.ToString(),
                count = leads.Count(l => l.Status == s)
            }),
            dealStageBreakdown = Enum.GetValues<DealStage>().Select(s => new
            {
                stage = s.ToString(),
                count = deals.Count(d => d.Stage == s),
                amount = deals.Where(d => d.Stage == s).Sum(d => d.Amount)
            }),
            recentSyncs
        });
    }
}
