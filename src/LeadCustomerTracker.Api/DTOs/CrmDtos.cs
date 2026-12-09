using System.ComponentModel.DataAnnotations;
using LeadCustomerTracker.Api.Models;

namespace LeadCustomerTracker.Api.DTOs;

public record LeadCreateDto(
    [Required, MaxLength(120)] string FullName,
    [Required, EmailAddress, MaxLength(180)] string Email,
    [MaxLength(40)] string? Phone,
    [Required, MaxLength(150)] string Company,
    [MaxLength(100)] string? JobTitle,
    LeadSource Source,
    LeadStatus Status,
    [Range(0, 100_000_000)] decimal EstimatedValue,
    [MaxLength(1000)] string? Notes
);

public record LeadUpdateDto(
    [Required, MaxLength(120)] string FullName,
    [Required, EmailAddress, MaxLength(180)] string Email,
    [MaxLength(40)] string? Phone,
    [Required, MaxLength(150)] string Company,
    [MaxLength(100)] string? JobTitle,
    LeadSource Source,
    LeadStatus Status,
    [Range(0, 100_000_000)] decimal EstimatedValue,
    [MaxLength(1000)] string? Notes
);

public record LeadStatusPatchDto(
    [Required] LeadStatus Status
);

public record ConvertLeadRequestDto(
    [MaxLength(100)] string? Industry,
    CustomerTier Tier = CustomerTier.Standard,
    bool CreateInitialDeal = true,
    [MaxLength(160)] string? DealTitle = null,
    [Range(0, 100_000_000)] decimal? DealAmount = null
);

public record CustomerCreateDto(
    [Required, MaxLength(150)] string CompanyName,
    [Required, MaxLength(120)] string PrimaryContactName,
    [Required, EmailAddress, MaxLength(180)] string Email,
    [MaxLength(40)] string? Phone,
    [MaxLength(100)] string? Industry,
    CustomerTier Tier = CustomerTier.Standard,
    [MaxLength(80)] string? ExternalCrmId = null
);

public record CustomerUpdateDto(
    [Required, MaxLength(150)] string CompanyName,
    [Required, MaxLength(120)] string PrimaryContactName,
    [Required, EmailAddress, MaxLength(180)] string Email,
    [MaxLength(40)] string? Phone,
    [MaxLength(100)] string? Industry,
    CustomerTier Tier = CustomerTier.Standard,
    [MaxLength(80)] string? ExternalCrmId = null
);

public record DealCreateDto(
    [Required, MaxLength(160)] string Title,
    [Required, Range(1, int.MaxValue)] int CustomerId,
    DealStage Stage = DealStage.Prospecting,
    [Range(0, 100_000_000)] decimal Amount = 0,
    [Range(0, 100)] int Probability = 25,
    DateTime? ExpectedCloseDate = null,
    [MaxLength(1000)] string? Notes = null
);

public record DealUpdateDto(
    [Required, MaxLength(160)] string Title,
    [Required, Range(1, int.MaxValue)] int CustomerId,
    DealStage Stage,
    [Range(0, 100_000_000)] decimal Amount,
    [Range(0, 100)] int Probability,
    DateTime? ExpectedCloseDate,
    [MaxLength(1000)] string? Notes
);

public record DealStagePatchDto(
    [Required] DealStage Stage
);

public record ActivityCreateDto(
    ActivityType Type,
    [Required, MaxLength(180)] string Subject,
    [MaxLength(1500)] string? Description,
    int? LeadId,
    int? CustomerId,
    int? DealId,
    DateTime? DueDate
);

public record ConnectorSyncRequestDto(
    ConnectorType ConnectorType = ConnectorType.SOAP,
    [MaxLength(80)] string TargetSystem = "SalesforceConnector",
    [MaxLength(300)] string? CustomEndpointUrl = null
);
