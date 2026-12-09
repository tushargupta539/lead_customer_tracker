using System.ComponentModel.DataAnnotations;

namespace LeadCustomerTracker.Api.Models;

public enum ActivityType
{
    Call,
    Email,
    Meeting,
    Note,
    Sync
}

public class Activity
{
    public int Id { get; set; }

    public ActivityType Type { get; set; } = ActivityType.Note;

    [Required, MaxLength(180)]
    public string Subject { get; set; } = string.Empty;

    [MaxLength(1500)]
    public string? Description { get; set; }

    public int? LeadId { get; set; }
    public Lead? Lead { get; set; }

    public int? CustomerId { get; set; }
    public Customer? Customer { get; set; }

    public int? DealId { get; set; }
    public Deal? Deal { get; set; }

    public DateTime? DueDate { get; set; }
    public bool IsCompleted { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
