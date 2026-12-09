using LeadCustomerTracker.Api.Models;

namespace LeadCustomerTracker.Api.Services;

public interface ICrmConnectorService
{
    string BuildLeadSoapEnvelope(Lead lead, string targetSystem);
    string BuildCustomerSoapEnvelope(Customer customer, string targetSystem);
    string ComputeHmacSignature(string payload);

    Task<ConnectorLog> SyncLeadAsync(
        Lead lead,
        ConnectorType connectorType,
        string targetSystem,
        string endpointUrl,
        CancellationToken cancellationToken = default);

    Task<ConnectorLog> SyncCustomerAsync(
        Customer customer,
        ConnectorType connectorType,
        string targetSystem,
        string endpointUrl,
        CancellationToken cancellationToken = default);
}
