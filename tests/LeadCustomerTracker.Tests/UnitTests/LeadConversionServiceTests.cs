using LeadCustomerTracker.Api.Data;
using LeadCustomerTracker.Api.DTOs;
using LeadCustomerTracker.Api.Models;
using LeadCustomerTracker.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace LeadCustomerTracker.Tests.UnitTests;

public class LeadConversionServiceTests
{
    private static CrmDbContext CreateInMemorySqliteDb()
    {
        var options = new DbContextOptionsBuilder<CrmDbContext>()
            .UseSqlite("DataSource=:memory:")
            .Options;

        var db = new CrmDbContext(options);
        db.Database.OpenConnection();
        db.Database.EnsureCreated();
        return db;
    }

    [Fact]
    public async Task ConvertLeadAsync_ShouldCreateCustomerDealAndMarkLeadConverted()
    {
        using var db = CreateInMemorySqliteDb();
        var lead = new Lead
        {
            FullName = "Ishaan Gupta",
            Email = "ishaan@nexgen.co",
            Company = "NexGen Systems",
            EstimatedValue = 40000m,
            Status = LeadStatus.Qualified
        };
        db.Leads.Add(lead);
        await db.SaveChangesAsync();

        var service = new LeadConversionService(db);
        var result = await service.ConvertLeadAsync(lead.Id, new ConvertLeadRequestDto(
            Industry: "SaaS",
            Tier: CustomerTier.Enterprise,
            CreateInitialDeal: true,
            DealTitle: "NexGen Annual Connector",
            DealAmount: 42000m));

        Assert.Equal(LeadStatus.Converted, result.Lead.Status);
        Assert.Equal(result.Customer.Id, result.Lead.ConvertedCustomerId);
        Assert.Equal("NexGen Systems", result.Customer.CompanyName);
        Assert.Equal(CustomerTier.Enterprise, result.Customer.Tier);
        Assert.NotNull(result.Deal);
        Assert.Equal(42000m, result.Deal!.Amount);
        Assert.Single(db.Activities, a => a.LeadId == lead.Id && a.CustomerId == result.Customer.Id);
    }

    [Fact]
    public async Task ConvertLeadAsync_WhenAlreadyConverted_ShouldThrowInvalidOperation()
    {
        using var db = CreateInMemorySqliteDb();
        var customer = new Customer
        {
            CompanyName = "Existing Co",
            PrimaryContactName = "Sam",
            Email = "sam@existing.co"
        };
        db.Customers.Add(customer);
        await db.SaveChangesAsync();

        var lead = new Lead
        {
            FullName = "Sam",
            Email = "sam@existing.co",
            Company = "Existing Co",
            Status = LeadStatus.Converted,
            ConvertedCustomerId = customer.Id
        };
        db.Leads.Add(lead);
        await db.SaveChangesAsync();

        var service = new LeadConversionService(db);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ConvertLeadAsync(lead.Id, new ConvertLeadRequestDto(null)));
    }
}
