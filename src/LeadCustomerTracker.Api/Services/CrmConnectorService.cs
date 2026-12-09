using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using LeadCustomerTracker.Api.Data;
using LeadCustomerTracker.Api.Models;

namespace LeadCustomerTracker.Api.Services;

public class CrmConnectorService : ICrmConnectorService
{
    private static readonly XNamespace SoapEnv = "http://schemas.xmlsoap.org/soap/envelope/";
    private static readonly XNamespace CrmNs = "http://virtuos-demo.crm/connectors/v1";

    private readonly CrmDbContext _db;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<CrmConnectorService> _logger;

    public CrmConnectorService(
        CrmDbContext db,
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration,
        ILogger<CrmConnectorService> logger)
    {
        _db = db;
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
        _logger = logger;
    }

    public string BuildLeadSoapEnvelope(Lead lead, string targetSystem)
    {
        var doc = new XDocument(
            new XDeclaration("1.0", "utf-8", null),
            new XElement(SoapEnv + "Envelope",
                new XAttribute(XNamespace.Xmlns + "soapenv", SoapEnv.NamespaceName),
                new XAttribute(XNamespace.Xmlns + "crm", CrmNs.NamespaceName),
                new XElement(SoapEnv + "Header",
                    new XElement(CrmNs + "TargetSystem", targetSystem),
                    new XElement(CrmNs + "CorrelationId", Guid.NewGuid().ToString("N"))
                ),
                new XElement(SoapEnv + "Body",
                    new XElement(CrmNs + "SyncLeadRequest",
                        new XElement(CrmNs + "LeadId", lead.Id),
                        new XElement(CrmNs + "FullName", lead.FullName),
                        new XElement(CrmNs + "Email", lead.Email),
                        new XElement(CrmNs + "Phone", lead.Phone ?? string.Empty),
                        new XElement(CrmNs + "Company", lead.Company),
                        new XElement(CrmNs + "JobTitle", lead.JobTitle ?? string.Empty),
                        new XElement(CrmNs + "Source", lead.Source.ToString()),
                        new XElement(CrmNs + "Status", lead.Status.ToString()),
                        new XElement(CrmNs + "EstimatedValue", lead.EstimatedValue.ToString("F2"))
                    )
                )
            )
        );

        return doc.ToString(SaveOptions.DisableFormatting);
    }

    public string BuildCustomerSoapEnvelope(Customer customer, string targetSystem)
    {
        var doc = new XDocument(
            new XDeclaration("1.0", "utf-8", null),
            new XElement(SoapEnv + "Envelope",
                new XAttribute(XNamespace.Xmlns + "soapenv", SoapEnv.NamespaceName),
                new XAttribute(XNamespace.Xmlns + "crm", CrmNs.NamespaceName),
                new XElement(SoapEnv + "Header",
                    new XElement(CrmNs + "TargetSystem", targetSystem),
                    new XElement(CrmNs + "CorrelationId", Guid.NewGuid().ToString("N"))
                ),
                new XElement(SoapEnv + "Body",
                    new XElement(CrmNs + "SyncCustomerRequest",
                        new XElement(CrmNs + "CustomerId", customer.Id),
                        new XElement(CrmNs + "CompanyName", customer.CompanyName),
                        new XElement(CrmNs + "PrimaryContactName", customer.PrimaryContactName),
                        new XElement(CrmNs + "Email", customer.Email),
                        new XElement(CrmNs + "Phone", customer.Phone ?? string.Empty),
                        new XElement(CrmNs + "Industry", customer.Industry ?? string.Empty),
                        new XElement(CrmNs + "Tier", customer.Tier.ToString())
                    )
                )
            )
        );

        return doc.ToString(SaveOptions.DisableFormatting);
    }

    public string ComputeHmacSignature(string payload)
    {
        var secret = _configuration["ConnectorSettings:WebhookSecret"] ?? "mini-crm-demo-hmac-secret";
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(payload));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    public async Task<ConnectorLog> SyncLeadAsync(
        Lead lead,
        ConnectorType connectorType,
        string targetSystem,
        string endpointUrl,
        CancellationToken cancellationToken = default)
    {
        string requestPayload = connectorType == ConnectorType.SOAP
            ? BuildLeadSoapEnvelope(lead, targetSystem)
            : JsonSerializer.Serialize(new
            {
                @event = "lead.synced",
                targetSystem,
                timestampUtc = DateTime.UtcNow,
                data = new
                {
                    lead.Id,
                    lead.FullName,
                    lead.Email,
                    lead.Phone,
                    lead.Company,
                    lead.JobTitle,
                    Source = lead.Source.ToString(),
                    Status = lead.Status.ToString(),
                    lead.EstimatedValue
                }
            });

        return await DispatchAsync(
            connectorType,
            targetSystem,
            "Lead",
            lead.Id,
            endpointUrl,
            requestPayload,
            leadId: lead.Id,
            customerId: lead.ConvertedCustomerId,
            cancellationToken: cancellationToken);
    }

    public async Task<ConnectorLog> SyncCustomerAsync(
        Customer customer,
        ConnectorType connectorType,
        string targetSystem,
        string endpointUrl,
        CancellationToken cancellationToken = default)
    {
        string requestPayload = connectorType == ConnectorType.SOAP
            ? BuildCustomerSoapEnvelope(customer, targetSystem)
            : JsonSerializer.Serialize(new
            {
                @event = "customer.synced",
                targetSystem,
                timestampUtc = DateTime.UtcNow,
                data = new
                {
                    customer.Id,
                    customer.CompanyName,
                    customer.PrimaryContactName,
                    customer.Email,
                    customer.Phone,
                    customer.Industry,
                    Tier = customer.Tier.ToString(),
                    customer.ExternalCrmId
                }
            });

        var log = await DispatchAsync(
            connectorType,
            targetSystem,
            "Customer",
            customer.Id,
            endpointUrl,
            requestPayload,
            leadId: null,
            customerId: customer.Id,
            cancellationToken: cancellationToken);

        if (log.Status == ConnectorSyncStatus.Success && !string.IsNullOrWhiteSpace(log.ExternalReferenceId))
        {
            customer.ExternalCrmId = log.ExternalReferenceId;
            customer.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
        }

        return log;
    }

    private async Task<ConnectorLog> DispatchAsync(
        ConnectorType connectorType,
        string targetSystem,
        string entityType,
        int entityId,
        string endpointUrl,
        string requestPayload,
        int? leadId,
        int? customerId,
        CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        var log = new ConnectorLog
        {
            ConnectorType = connectorType,
            TargetSystem = targetSystem,
            EntityType = entityType,
            EntityId = entityId,
            EndpointUrl = endpointUrl,
            RequestPayload = requestPayload,
            CreatedAt = DateTime.UtcNow
        };

        try
        {
            var client = _httpClientFactory.CreateClient("CrmConnector");
            using var request = new HttpRequestMessage(HttpMethod.Post, endpointUrl);

            if (connectorType == ConnectorType.SOAP)
            {
                request.Content = new StringContent(requestPayload, Encoding.UTF8, "text/xml");
                request.Headers.Add("SOAPAction", $"\"http://virtuos-demo.crm/connectors/v1/Sync{entityType}\"");
            }
            else
            {
                request.Content = new StringContent(requestPayload, Encoding.UTF8, "application/json");
                request.Headers.Add("X-CRM-Signature", $"sha256={ComputeHmacSignature(requestPayload)}");
                request.Headers.Add("X-CRM-Target", targetSystem);
            }

            using var response = await client.SendAsync(request, cancellationToken);
            var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);

            stopwatch.Stop();
            log.HttpStatusCode = (int)response.StatusCode;
            log.ResponsePayload = responseBody;
            log.DurationMs = stopwatch.ElapsedMilliseconds;
            log.Status = response.IsSuccessStatusCode ? ConnectorSyncStatus.Success : ConnectorSyncStatus.Failed;
            log.ExternalReferenceId = ExtractExternalReference(connectorType, responseBody);
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _logger.LogWarning(ex, "Connector dispatch failed for {EntityType} #{EntityId} to {Endpoint}", entityType, entityId, endpointUrl);
            log.Status = ConnectorSyncStatus.Failed;
            log.ResponsePayload = $"Connector Error: {ex.Message}";
            log.DurationMs = stopwatch.ElapsedMilliseconds;
        }

        _db.ConnectorLogs.Add(log);

        _db.Activities.Add(new Activity
        {
            Type = ActivityType.Sync,
            Subject = $"{connectorType} sync to {targetSystem} ({log.Status})",
            Description = $"Synced {entityType} #{entityId} to {endpointUrl}. Ref: {log.ExternalReferenceId ?? "N/A"}",
            LeadId = leadId,
            CustomerId = customerId,
            IsCompleted = log.Status == ConnectorSyncStatus.Success,
            CreatedAt = DateTime.UtcNow
        });

        await _db.SaveChangesAsync(cancellationToken);
        return log;
    }

    private static string? ExtractExternalReference(ConnectorType connectorType, string responseBody)
    {
        if (string.IsNullOrWhiteSpace(responseBody))
        {
            return null;
        }

        try
        {
            if (connectorType == ConnectorType.SOAP)
            {
                var doc = XDocument.Parse(responseBody);
                return doc.Descendants().FirstOrDefault(x => x.Name.LocalName == "ExternalId")?.Value;
            }

            using var json = JsonDocument.Parse(responseBody);
            if (json.RootElement.TryGetProperty("externalId", out var prop))
            {
                return prop.GetString();
            }
        }
        catch
        {
            // External endpoints may return non-standard payload shapes; keep raw ResponsePayload without failing.
        }

        return null;
    }
}
