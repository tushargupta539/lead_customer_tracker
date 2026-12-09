using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace LeadCustomerTracker.Api.Models;

public enum DealStage
{
    Prospecting,
    Qualification,
    Proposal,
    Negotiation,
    ClosedWon,
    ClosedLost
}

public class Deal
{
    public int Id { get; set; }

    [Required, MaxLength(160)]
    public string Title { get; set; } = string.Empty;

    [Required]
    public int CustomerId { get; set; }
    public Customer? Customer { get; set; }

    public DealStage Stage { get; set; } = DealStage.Prospecting;

    [Column(TypeName = "decimal(18,2)")]
    [Range(0, 100_000_000)]
    public decimal Amount { get; set; }

    [Range(0, 100)]
    public int Probability { get; set; } = 20;

    public DateTime? ExpectedCloseDate { get; set; }

    [MaxLength(1000)]
    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<Activity> Activities { get; set; } = new List<Activity>();
}
