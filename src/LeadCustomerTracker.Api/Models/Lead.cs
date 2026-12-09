using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace LeadCustomerTracker.Api.Models;

public enum LeadSource
{
    Website,
    Referral,
    LinkedIn,
    TradeShow,
    Partner
}

public enum LeadStatus
{
    New,
    Contacted,
    Qualified,
    Converted,
    Lost
}

public class Lead
{
    public int Id { get; set; }

    [Required, MaxLength(120)]
    public string FullName { get; set; } = string.Empty;

    [Required, EmailAddress, MaxLength(180)]
    public string Email { get; set; } = string.Empty;

    [MaxLength(40)]
    public string? Phone { get; set; }

    [Required, MaxLength(150)]
    public string Company { get; set; } = string.Empty;

    [MaxLength(100)]
    public string? JobTitle { get; set; }

    public LeadSource Source { get; set; } = LeadSource.Website;

    public LeadStatus Status { get; set; } = LeadStatus.New;

    [Column(TypeName = "decimal(18,2)")]
    [Range(0, 100_000_000)]
    public decimal EstimatedValue { get; set; }

    [MaxLength(1000)]
    public string? Notes { get; set; }

    public int? ConvertedCustomerId { get; set; }
    public Customer? ConvertedCustomer { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<Activity> Activities { get; set; } = new List<Activity>();
}
