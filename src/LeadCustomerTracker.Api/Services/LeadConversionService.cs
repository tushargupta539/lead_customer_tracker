using LeadCustomerTracker.Api.Data;
using LeadCustomerTracker.Api.DTOs;
using LeadCustomerTracker.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace LeadCustomerTracker.Api.Services;

public record LeadConversionResult(Customer Customer, Deal? Deal, Lead Lead);

public interface ILeadConversionService
{
    Task<LeadConversionResult> ConvertLeadAsync(int leadId, ConvertLeadRequestDto request, CancellationToken cancellationToken = default);
}

public class LeadConversionService : ILeadConversionService
{
    private readonly CrmDbContext _db;

    public LeadConversionService(CrmDbContext db)
    {
        _db = db;
    }

    public async Task<LeadConversionResult> ConvertLeadAsync(
        int leadId,
        ConvertLeadRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var lead = await _db.Leads.FirstOrDefaultAsync(l => l.Id == leadId, cancellationToken)
            ?? throw new KeyNotFoundException($"Lead #{leadId} was not found.");

        if (lead.Status == LeadStatus.Converted && lead.ConvertedCustomerId.HasValue)
        {
            throw new InvalidOperationException($"Lead #{leadId} has already been converted to Customer #{lead.ConvertedCustomerId}.");
        }

        var existingCustomer = await _db.Customers
            .FirstOrDefaultAsync(c => c.Email == lead.Email, cancellationToken);

        Customer customer;
        if (existingCustomer != null)
        {
            customer = existingCustomer;
        }
        else
        {
            customer = new Customer
            {
                CompanyName = lead.Company,
                PrimaryContactName = lead.FullName,
                Email = lead.Email,
                Phone = lead.Phone,
                Industry = request.Industry,
                Tier = request.Tier,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };
            _db.Customers.Add(customer);
            await _db.SaveChangesAsync(cancellationToken);
        }

        Deal? deal = null;
        if (request.CreateInitialDeal)
        {
            deal = new Deal
            {
                Title = string.IsNullOrWhiteSpace(request.DealTitle)
                    ? $"{lead.Company} - Initial CRM Opportunity"
                    : request.DealTitle.Trim(),
                CustomerId = customer.Id,
                Stage = DealStage.Qualification,
                Amount = request.DealAmount ?? lead.EstimatedValue,
                Probability = 40,
                ExpectedCloseDate = DateTime.UtcNow.AddDays(30),
                Notes = $"Created automatically from converted Lead #{lead.Id} ({lead.FullName}).",
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };
            _db.Deals.Add(deal);
            await _db.SaveChangesAsync(cancellationToken);
        }

        lead.Status = LeadStatus.Converted;
        lead.ConvertedCustomerId = customer.Id;
        lead.UpdatedAt = DateTime.UtcNow;

        _db.Activities.Add(new Activity
        {
            Type = ActivityType.Note,
            Subject = $"Lead converted to customer: {customer.CompanyName}",
            Description = deal is null
                ? $"Converted Lead #{lead.Id} to Customer #{customer.Id}."
                : $"Converted Lead #{lead.Id} to Customer #{customer.Id} and created Deal #{deal.Id} ({deal.Title}).",
            LeadId = lead.Id,
            CustomerId = customer.Id,
            DealId = deal?.Id,
            IsCompleted = true,
            CreatedAt = DateTime.UtcNow
        });

        await _db.SaveChangesAsync(cancellationToken);

        return new LeadConversionResult(customer, deal, lead);
    }
}
