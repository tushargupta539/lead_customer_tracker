using System.ComponentModel.DataAnnotations;

namespace LeadCustomerTracker.Api.Models;

public enum CustomerTier
{
    Standard,
    Silver,
    Gold,
    Enterprise
}

public class Customer
{
    public int Id { get; set; }

    [Required, MaxLength(150)]
    public string CompanyName { get; set; } = string.Empty;

    [Required, MaxLength(120)]
    public string PrimaryContactName { get; set; } = string.Empty;

    [Required, EmailAddress, MaxLength(180)]
    public string Email { get; set; } = string.Empty;

    [MaxLength(40)]
    public string? Phone { get; set; }

    [MaxLength(100)]
    public string? Industry { get; set; }

    public CustomerTier Tier { get; set; } = CustomerTier.Standard;

    [MaxLength(80)]
    public string? ExternalCrmId { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<Deal> Deals { get; set; } = new List<Deal>();
    public ICollection<Activity> Activities { get; set; } = new List<Activity>();
}
