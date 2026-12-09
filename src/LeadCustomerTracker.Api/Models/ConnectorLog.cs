using System.ComponentModel.DataAnnotations;

namespace LeadCustomerTracker.Api.Models;

public enum ConnectorType
{
    SOAP,
    Webhook
}

public enum ConnectorSyncStatus
{
    Success,
    Failed
}

public class ConnectorLog
{
    public int Id { get; set; }

    public ConnectorType ConnectorType { get; set; }

    [Required, MaxLength(80)]
    public string TargetSystem { get; set; } = "SalesforceConnector";

    [Required, MaxLength(40)]
    public string EntityType { get; set; } = string.Empty;

    public int EntityId { get; set; }

    [MaxLength(300)]
    public string EndpointUrl { get; set; } = string.Empty;

    public ConnectorSyncStatus Status { get; set; }

    public int? HttpStatusCode { get; set; }

    [MaxLength(80)]
    public string? ExternalReferenceId { get; set; }

    public string RequestPayload { get; set; } = string.Empty;
    public string ResponsePayload { get; set; } = string.Empty;

    public long DurationMs { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
