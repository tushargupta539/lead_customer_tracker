using LeadCustomerTracker.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace LeadCustomerTracker.Api.Data;

public static class DbInitializer
{
    public static async Task SeedAsync(CrmDbContext db)
    {
        if (await db.Customers.AnyAsync() || await db.Leads.AnyAsync())
        {
            return;
        }

        var now = DateTime.UtcNow;

        var customers = new List<Customer>
        {
            new()
            {
                CompanyName = "Apex Retail Systems",
                PrimaryContactName = "Ananya Verma",
                Email = "ananya.verma@apexretail.in",
                Phone = "+91-9811223344",
                Industry = "Retail & E-Commerce",
                Tier = CustomerTier.Enterprise,
                ExternalCrmId = "SF-ACC-9041",
                CreatedAt = now.AddDays(-25),
                UpdatedAt = now.AddDays(-3)
            },
            new()
            {
                CompanyName = "FinBridge Solutions",
                PrimaryContactName = "Rohan Kulkarni",
                Email = "rohan.k@finbridge.io",
                Phone = "+91-9822334455",
                Industry = "FinTech",
                Tier = CustomerTier.Gold,
                ExternalCrmId = "ORA-CX-2219",
                CreatedAt = now.AddDays(-18),
                UpdatedAt = now.AddDays(-1)
            },
            new()
            {
                CompanyName = "MedCore Diagnostics",
                PrimaryContactName = "Dr. Meera Nair",
                Email = "meera.nair@medcore.org",
                Phone = "+91-9845001122",
                Industry = "Healthcare",
                Tier = CustomerTier.Silver,
                ExternalCrmId = "D365-ACC-4402",
                CreatedAt = now.AddDays(-10),
                UpdatedAt = now.AddDays(-2)
            }
        };

        db.Customers.AddRange(customers);
        await db.SaveChangesAsync();

        var leads = new List<Lead>
        {
            new()
            {
                FullName = "Vikramaditya Sen",
                Email = "vikram.sen@cloudmatrix.co",
                Phone = "+91-9900112233",
                Company = "CloudMatrix Technologies",
                JobTitle = "VP of Engineering",
                Source = LeadSource.LinkedIn,
                Status = LeadStatus.Qualified,
                EstimatedValue = 45000m,
                Notes = "Interested in Salesforce-to-ERP connector and CLM sync.",
                CreatedAt = now.AddDays(-7),
                UpdatedAt = now.AddDays(-1)
            },
            new()
            {
                FullName = "Priya Deshmukh",
                Email = "priya@logitrack.in",
                Phone = "+91-9876543210",
                Company = "LogiTrack Freight",
                JobTitle = "Head of Operations",
                Source = LeadSource.Website,
                Status = LeadStatus.New,
                EstimatedValue = 28000m,
                Notes = "Requested demo for automated lead capture and webhook notifications.",
                CreatedAt = now.AddDays(-4),
                UpdatedAt = now.AddDays(-4)
            },
            new()
            {
                FullName = "Siddharth Malhotra",
                Email = "s.malhotra@novapay.com",
                Phone = "+91-9711009988",
                Company = "NovaPay Payments",
                JobTitle = "Director of Partnerships",
                Source = LeadSource.Partner,
                Status = LeadStatus.Contacted,
                EstimatedValue = 62000m,
                Notes = "Evaluating Oracle CX integration accelerator.",
                CreatedAt = now.AddDays(-5),
                UpdatedAt = now.AddDays(-2)
            },
            new()
            {
                FullName = "Neha Kapoor",
                Email = "neha.kapoor@eduspark.edu",
                Phone = "+91-9899887766",
                Company = "EduSpark Learning",
                JobTitle = "IT Lead",
                Source = LeadSource.TradeShow,
                Status = LeadStatus.New,
                EstimatedValue = 18500m,
                Notes = "Met at SaaS India Summit; needs Dynamics 365 contact sync.",
                CreatedAt = now.AddDays(-2),
                UpdatedAt = now.AddDays(-2)
            },
            new()
            {
                FullName = "Ananya Verma",
                Email = "ananya.verma@apexretail.in",
                Phone = "+91-9811223344",
                Company = "Apex Retail Systems",
                JobTitle = "CTO",
                Source = LeadSource.Referral,
                Status = LeadStatus.Converted,
                EstimatedValue = 85000m,
                Notes = "Converted to Enterprise account with active CLM implementation.",
                ConvertedCustomerId = customers[0].Id,
                CreatedAt = now.AddDays(-30),
                UpdatedAt = now.AddDays(-25)
            }
        };

        db.Leads.AddRange(leads);
        await db.SaveChangesAsync();

        var deals = new List<Deal>
        {
            new()
            {
                Title = "Salesforce CLM Connector License",
                CustomerId = customers[0].Id,
                Stage = DealStage.ClosedWon,
                Amount = 85000m,
                Probability = 100,
                ExpectedCloseDate = now.AddDays(-12),
                Notes = "Signed annual enterprise agreement.",
                CreatedAt = now.AddDays(-24),
                UpdatedAt = now.AddDays(-12)
            },
            new()
            {
                Title = "Oracle CX Data Migration Accelerator",
                CustomerId = customers[1].Id,
                Stage = DealStage.Negotiation,
                Amount = 54000m,
                Probability = 75,
                ExpectedCloseDate = now.AddDays(14),
                Notes = "Legal review on MSA in progress.",
                CreatedAt = now.AddDays(-15),
                UpdatedAt = now.AddDays(-1)
            },
            new()
            {
                Title = "Dynamics 365 Patient CRM Integration",
                CustomerId = customers[2].Id,
                Stage = DealStage.Proposal,
                Amount = 32000m,
                Probability = 50,
                ExpectedCloseDate = now.AddDays(28),
                Notes = "Technical architecture proposal shared with Dr. Nair.",
                CreatedAt = now.AddDays(-9),
                UpdatedAt = now.AddDays(-2)
            }
        };

        db.Deals.AddRange(deals);
        await db.SaveChangesAsync();

        var activities = new List<Activity>
        {
            new()
            {
                Type = ActivityType.Call,
                Subject = "Discovery call with CloudMatrix VP",
                Description = "Discussed SOAP XML legacy endpoints and REST webhook triggers.",
                LeadId = leads[0].Id,
                DueDate = now.AddDays(2),
                IsCompleted = true,
                CreatedAt = now.AddDays(-2)
            },
            new()
            {
                Type = ActivityType.Email,
                Subject = "Send pricing deck to NovaPay",
                Description = "Shared tiered connector licensing options.",
                LeadId = leads[2].Id,
                DueDate = now.AddDays(1),
                IsCompleted = false,
                CreatedAt = now.AddDays(-1)
            },
            new()
            {
                Type = ActivityType.Meeting,
                Subject = "Architecture review with FinBridge",
                Description = "Reviewed field mappings between Mini CRM and Oracle CX.",
                CustomerId = customers[1].Id,
                DealId = deals[1].Id,
                DueDate = now.AddDays(3),
                IsCompleted = false,
                CreatedAt = now.AddDays(-1)
            }
        };

        db.Activities.AddRange(activities);

        db.ConnectorLogs.Add(new ConnectorLog
        {
            ConnectorType = ConnectorType.SOAP,
            TargetSystem = "SalesforceConnector",
            EntityType = "Customer",
            EntityId = customers[0].Id,
            EndpointUrl = "/api/mock-external-crm/soap",
            Status = ConnectorSyncStatus.Success,
            HttpStatusCode = 200,
            ExternalReferenceId = "SF-ACC-9041",
            RequestPayload = "<soapenv:Envelope xmlns:soapenv=\"http://schemas.xmlsoap.org/soap/envelope/\"><soapenv:Body><SyncCustomer><CompanyName>Apex Retail Systems</CompanyName></SyncCustomer></soapenv:Body></soapenv:Envelope>",
            ResponsePayload = "<soapenv:Envelope xmlns:soapenv=\"http://schemas.xmlsoap.org/soap/envelope/\"><soapenv:Body><SyncResponse><Status>SUCCESS</Status><ExternalId>SF-ACC-9041</ExternalId></SyncResponse></soapenv:Body></soapenv:Envelope>",
            DurationMs = 18,
            CreatedAt = now.AddDays(-3)
        });

        await db.SaveChangesAsync();
    }
}
