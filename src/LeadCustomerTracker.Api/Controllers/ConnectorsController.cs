using System.Text;
using System.Xml.Linq;
using LeadCustomerTracker.Api.Data;
using LeadCustomerTracker.Api.DTOs;
using LeadCustomerTracker.Api.Models;
using LeadCustomerTracker.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LeadCustomerTracker.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ConnectorsController : ControllerBase
{
    private readonly CrmDbContext _db;
    private readonly ICrmConnectorService _connectorService;

    public ConnectorsController(CrmDbContext db, ICrmConnectorService connectorService)
    {
        _db = db;
        _connectorService = connectorService;
    }

    [HttpGet("logs")]
    public async Task<ActionResult<object>> GetLogs([FromQuery] ConnectorType? type)
    {
        var query = _db.ConnectorLogs.AsNoTracking().AsQueryable();
        if (type.HasValue)
        {
            query = query.Where(l => l.ConnectorType == type.Value);
        }

        var items = await query.OrderByDescending(l => l.CreatedAt).Take(50).ToListAsync();
        return Ok(new { total = items.Count, items });
    }

    [HttpGet("soap-envelope/lead/{id:int}")]
    public async Task<IActionResult> PreviewLeadSoapEnvelope(int id, [FromQuery] string targetSystem = "SalesforceConnector")
    {
        var lead = await _db.Leads.AsNoTracking().FirstOrDefaultAsync(l => l.Id == id);
        if (lead is null)
        {
            return NotFound(new ProblemDetails { Title = "Lead not found", Detail = $"Lead #{id} does not exist." });
        }

        var xml = _connectorService.BuildLeadSoapEnvelope(lead, targetSystem);
        return Content(xml, "application/xml", Encoding.UTF8);
    }

    [HttpPost("sync/lead/{id:int}")]
    public async Task<ActionResult<ConnectorLog>> SyncLead(int id, [FromBody] ConnectorSyncRequestDto dto)
    {
        var lead = await _db.Leads.FindAsync(id);
        if (lead is null)
        {
            return NotFound(new ProblemDetails { Title = "Lead not found", Detail = $"Lead #{id} does not exist." });
        }

        var endpointUrl = ResolveEndpointUrl(dto);
        var log = await _connectorService.SyncLeadAsync(lead, dto.ConnectorType, dto.TargetSystem, endpointUrl);
        return Ok(log);
    }

    [HttpPost("sync/customer/{id:int}")]
    public async Task<ActionResult<ConnectorLog>> SyncCustomer(int id, [FromBody] ConnectorSyncRequestDto dto)
    {
        var customer = await _db.Customers.FindAsync(id);
        if (customer is null)
        {
            return NotFound(new ProblemDetails { Title = "Customer not found", Detail = $"Customer #{id} does not exist." });
        }

        var endpointUrl = ResolveEndpointUrl(dto);
        var log = await _connectorService.SyncCustomerAsync(customer, dto.ConnectorType, dto.TargetSystem, endpointUrl);
        return Ok(log);
    }

    private string ResolveEndpointUrl(ConnectorSyncRequestDto dto)
    {
        if (!string.IsNullOrWhiteSpace(dto.CustomEndpointUrl))
        {
            return dto.CustomEndpointUrl.Trim();
        }

        var baseUrl = $"{Request.Scheme}://{Request.Host}";
        return dto.ConnectorType == ConnectorType.SOAP
            ? $"{baseUrl}/api/mock-external-crm/soap"
            : $"{baseUrl}/api/mock-external-crm/webhook";
    }
}

[ApiController]
[Route("api/mock-external-crm")]
public class MockExternalCrmController : ControllerBase
{
    private static readonly XNamespace SoapEnv = "http://schemas.xmlsoap.org/soap/envelope/";
    private static readonly XNamespace CrmNs = "http://virtuos-demo.crm/connectors/v1";

    [HttpPost("soap")]
    [Consumes("text/xml", "application/xml", "application/soap+xml")]
    public async Task<IActionResult> ReceiveSoapSync()
    {
        using var reader = new StreamReader(Request.Body, Encoding.UTF8);
        var rawXml = await reader.ReadToEndAsync();

        if (string.IsNullOrWhiteSpace(rawXml))
        {
            return BadRequest("SOAP body is empty.");
        }

        XDocument requestDoc;
        try
        {
            requestDoc = XDocument.Parse(rawXml);
        }
        catch (Exception ex)
        {
            return BadRequest($"Invalid SOAP XML payload: {ex.Message}");
        }

        var targetSystem = requestDoc.Descendants().FirstOrDefault(x => x.Name.LocalName == "TargetSystem")?.Value ?? "ExternalCRM";
        var prefix = targetSystem.Contains("Oracle", StringComparison.OrdinalIgnoreCase)
            ? "ORA-CX"
            : targetSystem.Contains("Dynamics", StringComparison.OrdinalIgnoreCase)
                ? "D365"
                : "SF";
        var externalId = $"{prefix}-{Random.Shared.Next(1000, 9999)}";

        var responseDoc = new XDocument(
            new XDeclaration("1.0", "utf-8", null),
            new XElement(SoapEnv + "Envelope",
                new XAttribute(XNamespace.Xmlns + "soapenv", SoapEnv.NamespaceName),
                new XAttribute(XNamespace.Xmlns + "crm", CrmNs.NamespaceName),
                new XElement(SoapEnv + "Body",
                    new XElement(CrmNs + "SyncResponse",
                        new XElement(CrmNs + "Status", "SUCCESS"),
                        new XElement(CrmNs + "TargetSystem", targetSystem),
                        new XElement(CrmNs + "ExternalId", externalId),
                        new XElement(CrmNs + "ProcessedAtUtc", DateTime.UtcNow.ToString("O"))
                    )
                )
            )
        );

        return Content(responseDoc.ToString(SaveOptions.DisableFormatting), "text/xml", Encoding.UTF8);
    }

    [HttpPost("webhook")]
    public async Task<IActionResult> ReceiveWebhook()
    {
        using var reader = new StreamReader(Request.Body, Encoding.UTF8);
        var rawJson = await reader.ReadToEndAsync();
        var signature = Request.Headers["X-CRM-Signature"].FirstOrDefault() ?? "none";
        var target = Request.Headers["X-CRM-Target"].FirstOrDefault() ?? "CustomWebhook";

        var externalId = $"WH-{Random.Shared.Next(10000, 99999)}";
        return Ok(new
        {
            status = "acknowledged",
            targetSystem = target,
            externalId,
            signatureVerified = signature.StartsWith("sha256=", StringComparison.OrdinalIgnoreCase),
            receivedBytes = Encoding.UTF8.GetByteCount(rawJson),
            processedAtUtc = DateTime.UtcNow
        });
    }
}
