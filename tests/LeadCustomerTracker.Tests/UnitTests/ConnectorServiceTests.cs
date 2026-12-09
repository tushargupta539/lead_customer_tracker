using System.Net;
using System.Text;
using System.Xml.Linq;
using LeadCustomerTracker.Api.Data;
using LeadCustomerTracker.Api.Models;
using LeadCustomerTracker.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace LeadCustomerTracker.Tests.UnitTests;

public class ConnectorServiceTests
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

    private static IConfiguration CreateTestConfig() =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectorSettings:WebhookSecret"] = "test-secret-key"
            })
            .Build();

    [Fact]
    public void BuildLeadSoapEnvelope_ShouldContainValidSoap11XmlAndLeadFields()
    {
        using var db = CreateInMemorySqliteDb();
        var service = new CrmConnectorService(
            db,
            new StubHttpClientFactory(_ => new HttpResponseMessage(HttpStatusCode.OK)),
            CreateTestConfig(),
            NullLogger<CrmConnectorService>.Instance);

        var lead = new Lead
        {
            Id = 42,
            FullName = "Aarav Mehta",
            Email = "aarav@acme.in",
            Company = "Acme Systems",
            Source = LeadSource.LinkedIn,
            Status = LeadStatus.Qualified,
            EstimatedValue = 50000m
        };

        var xml = service.BuildLeadSoapEnvelope(lead, "SalesforceConnector");
        var doc = XDocument.Parse(xml);

        Assert.Equal("Envelope", doc.Root?.Name.LocalName);
        Assert.Equal("SalesforceConnector", doc.Descendants().First(e => e.Name.LocalName == "TargetSystem").Value);
        Assert.Equal("Aarav Mehta", doc.Descendants().First(e => e.Name.LocalName == "FullName").Value);
        Assert.Equal("50000.00", doc.Descendants().First(e => e.Name.LocalName == "EstimatedValue").Value);
    }

    [Fact]
    public async Task SyncLeadAsync_SoapSuccess_ShouldPersistConnectorLogAndSyncActivity()
    {
        using var db = CreateInMemorySqliteDb();
        var lead = new Lead
        {
            FullName = "Riya Sharma",
            Email = "riya@cloudcorp.io",
            Company = "CloudCorp",
            Status = LeadStatus.Qualified,
            EstimatedValue = 30000m
        };
        db.Leads.Add(lead);
        await db.SaveChangesAsync();

        var soapResponse = """
            <soapenv:Envelope xmlns:soapenv="http://schemas.xmlsoap.org/soap/envelope/" xmlns:crm="http://virtuos-demo.crm/connectors/v1">
              <soapenv:Body>
                <crm:SyncResponse>
                  <crm:Status>SUCCESS</crm:Status>
                  <crm:ExternalId>SF-8821</crm:ExternalId>
                </crm:SyncResponse>
              </soapenv:Body>
            </soapenv:Envelope>
            """;

        var factory = new StubHttpClientFactory(req =>
        {
            Assert.Equal("text/xml", req.Content?.Headers.ContentType?.MediaType);
            Assert.True(req.Headers.Contains("SOAPAction"));
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(soapResponse, Encoding.UTF8, "text/xml")
            };
        });

        var service = new CrmConnectorService(db, factory, CreateTestConfig(), NullLogger<CrmConnectorService>.Instance);

        var log = await service.SyncLeadAsync(lead, ConnectorType.SOAP, "SalesforceConnector", "https://mock.crm/soap");

        Assert.Equal(ConnectorSyncStatus.Success, log.Status);
        Assert.Equal(200, log.HttpStatusCode);
        Assert.Equal("SF-8821", log.ExternalReferenceId);
        Assert.Single(db.ConnectorLogs);
        Assert.Single(db.Activities, a => a.Type == ActivityType.Sync && a.LeadId == lead.Id);
    }

    [Fact]
    public async Task SyncCustomerAsync_WebhookIncludesHmacSignatureAndUpdatesExternalCrmId()
    {
        using var db = CreateInMemorySqliteDb();
        var customer = new Customer
        {
            CompanyName = "Vertex FinTech",
            PrimaryContactName = "Kabir Rao",
            Email = "kabir@vertex.io",
            Tier = CustomerTier.Gold
        };
        db.Customers.Add(customer);
        await db.SaveChangesAsync();

        string? capturedSignature = null;
        var factory = new StubHttpClientFactory(req =>
        {
            capturedSignature = req.Headers.GetValues("X-CRM-Signature").FirstOrDefault();
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"status\":\"acknowledged\",\"externalId\":\"WH-77412\"}", Encoding.UTF8, "application/json")
            };
        });

        var service = new CrmConnectorService(db, factory, CreateTestConfig(), NullLogger<CrmConnectorService>.Instance);

        var log = await service.SyncCustomerAsync(customer, ConnectorType.Webhook, "OracleCX", "https://mock.crm/webhook");

        Assert.Equal(ConnectorSyncStatus.Success, log.Status);
        Assert.NotNull(capturedSignature);
        Assert.StartsWith("sha256=", capturedSignature);
        Assert.Equal("WH-77412", customer.ExternalCrmId);
    }

    private sealed class StubHttpClientFactory : IHttpClientFactory
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _handler;

        public StubHttpClientFactory(Func<HttpRequestMessage, HttpResponseMessage> handler)
        {
            _handler = handler;
        }

        public HttpClient CreateClient(string name) => new(new DelegateHandler(_handler));

        private sealed class DelegateHandler : HttpMessageHandler
        {
            private readonly Func<HttpRequestMessage, HttpResponseMessage> _handler;
            public DelegateHandler(Func<HttpRequestMessage, HttpResponseMessage> handler) => _handler = handler;

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
                => Task.FromResult(_handler(request));
        }
    }
}
