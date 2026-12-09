using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using LeadCustomerTracker.Api.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LeadCustomerTracker.Tests.IntegrationTests;

public class CrmApiIntegrationTests : IClassFixture<CrmApiIntegrationTests.CustomWebAppFactory>
{
    private readonly CustomWebAppFactory _factory;
    private readonly HttpClient _client;

    public CrmApiIntegrationTests(CustomWebAppFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task LeadsCrudAndFilterWorkflow_ShouldWorkEndToEnd()
    {
        // Create Lead
        var createPayload = new
        {
            fullName = "Karan Johar Test",
            email = "karan.test@crmdemo.io",
            phone = "+91-9000011111",
            company = "Orbit Analytics",
            jobTitle = "CIO",
            source = "LinkedIn",
            status = "New",
            estimatedValue = 55000,
            notes = "Integration test lead"
        };

        var createResponse = await _client.PostAsJsonAsync("/api/leads", createPayload);
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);

        var createdJson = await createResponse.Content.ReadFromJsonAsync<JsonElement>();
        var leadId = createdJson.GetProperty("id").GetInt32();

        // Search filter
        var listResponse = await _client.GetAsync("/api/leads?search=Orbit&status=New");
        listResponse.EnsureSuccessStatusCode();
        var listJson = await listResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(listJson.GetProperty("total").GetInt32() >= 1);

        // Patch status
        var patchResponse = await _client.PatchAsJsonAsync($"/api/leads/{leadId}/status", new { status = "Qualified" });
        Assert.Equal(HttpStatusCode.OK, patchResponse.StatusCode);

        // Convert lead to customer + deal
        var convertResponse = await _client.PostAsJsonAsync($"/api/leads/{leadId}/convert", new
        {
            industry = "Analytics",
            tier = "Gold",
            createInitialDeal = true,
            dealTitle = "Orbit Connector Rollout"
        });
        Assert.Equal(HttpStatusCode.OK, convertResponse.StatusCode);
        var convertJson = await convertResponse.Content.ReadFromJsonAsync<JsonElement>();
        var customerId = convertJson.GetProperty("customerId").GetInt32();
        Assert.True(customerId > 0);
    }

    [Fact]
    public async Task CreateLead_WithInvalidEmail_ShouldReturnBadRequestProblemDetails()
    {
        var invalidPayload = new
        {
            fullName = "Bad Email",
            email = "not-an-email",
            company = "Test Co",
            source = "Website",
            status = "New",
            estimatedValue = 1000
        };

        var response = await _client.PostAsJsonAsync("/api/leads", invalidPayload);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task MockSoapAndWebhookEndpoints_ShouldReturnValidPayloads()
    {
        const string soapBody = """
            <soapenv:Envelope xmlns:soapenv="http://schemas.xmlsoap.org/soap/envelope/" xmlns:crm="http://virtuos-demo.crm/connectors/v1">
              <soapenv:Header><crm:TargetSystem>OracleCX</crm:TargetSystem></soapenv:Header>
              <soapenv:Body><crm:SyncLeadRequest><crm:LeadId>1</crm:LeadId></crm:SyncLeadRequest></soapenv:Body>
            </soapenv:Envelope>
            """;

        using var soapContent = new StringContent(soapBody, Encoding.UTF8, "text/xml");
        var soapResp = await _client.PostAsync("/api/mock-external-crm/soap", soapContent);
        Assert.Equal(HttpStatusCode.OK, soapResp.StatusCode);
        var soapText = await soapResp.Content.ReadAsStringAsync();
        Assert.Contains("SUCCESS", soapText);
        Assert.Contains("ORA-CX-", soapText);

        var webhookResp = await _client.PostAsJsonAsync("/api/mock-external-crm/webhook", new { @event = "lead.synced" });
        Assert.Equal(HttpStatusCode.OK, webhookResp.StatusCode);
        var webhookJson = await webhookResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("acknowledged", webhookJson.GetProperty("status").GetString());
    }

    [Fact]
    public async Task DashboardSummary_ShouldReturnExpectedKpis()
    {
        var response = await _client.GetAsync("/api/dashboard/summary");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(json.GetProperty("totalLeads").GetInt32() >= 1);
        Assert.True(json.GetProperty("totalCustomers").GetInt32() >= 1);
    }

    public sealed class CustomWebAppFactory : WebApplicationFactory<Program>, IDisposable
    {
        private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"mini_crm_test_{Guid.NewGuid():N}.db");

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.ConfigureServices(services =>
            {
                var descriptor = services.SingleOrDefault(d => d.ServiceType == typeof(DbContextOptions<CrmDbContext>));
                if (descriptor != null)
                {
                    services.Remove(descriptor);
                }

                services.AddDbContext<CrmDbContext>(options =>
                {
                    options.UseSqlite($"Data Source={_dbPath}");
                });
            });
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (File.Exists(_dbPath))
            {
                try { File.Delete(_dbPath); } catch { /* ignore cleanup lock */ }
            }
        }
    }
}
