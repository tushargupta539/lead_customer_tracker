using LeadCustomerTracker.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace LeadCustomerTracker.Api.Data;

public class CrmDbContext : DbContext
{
    public CrmDbContext(DbContextOptions<CrmDbContext> options) : base(options)
    {
    }

    public DbSet<Lead> Leads => Set<Lead>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Deal> Deals => Set<Deal>();
    public DbSet<Activity> Activities => Set<Activity>();
    public DbSet<ConnectorLog> ConnectorLogs => Set<ConnectorLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Lead>(entity =>
        {
            entity.Property(e => e.Source).HasConversion<string>().HasMaxLength(30);
            entity.Property(e => e.Status).HasConversion<string>().HasMaxLength(30);

            entity.HasIndex(e => e.Email).IsUnique();
            entity.HasIndex(e => e.Status);
            entity.HasIndex(e => e.Source);
            entity.HasIndex(e => e.CreatedAt);

            entity.HasOne(e => e.ConvertedCustomer)
                .WithMany()
                .HasForeignKey(e => e.ConvertedCustomerId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<Customer>(entity =>
        {
            entity.Property(e => e.Tier).HasConversion<string>().HasMaxLength(30);

            entity.HasIndex(e => e.Email).IsUnique();
            entity.HasIndex(e => e.CompanyName);
            entity.HasIndex(e => e.Tier);
        });

        modelBuilder.Entity<Deal>(entity =>
        {
            entity.Property(e => e.Stage).HasConversion<string>().HasMaxLength(30);

            entity.HasIndex(e => e.Stage);
            entity.HasIndex(e => e.CustomerId);
            entity.HasIndex(e => e.ExpectedCloseDate);

            entity.HasOne(e => e.Customer)
                .WithMany(c => c.Deals)
                .HasForeignKey(e => e.CustomerId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Activity>(entity =>
        {
            entity.Property(e => e.Type).HasConversion<string>().HasMaxLength(30);

            entity.HasIndex(e => e.LeadId);
            entity.HasIndex(e => e.CustomerId);
            entity.HasIndex(e => e.DealId);
            entity.HasIndex(e => e.CreatedAt);

            entity.HasOne(e => e.Lead)
                .WithMany(l => l.Activities)
                .HasForeignKey(e => e.LeadId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.Customer)
                .WithMany(c => c.Activities)
                .HasForeignKey(e => e.CustomerId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.Deal)
                .WithMany(d => d.Activities)
                .HasForeignKey(e => e.DealId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ConnectorLog>(entity =>
        {
            entity.Property(e => e.ConnectorType).HasConversion<string>().HasMaxLength(20);
            entity.Property(e => e.Status).HasConversion<string>().HasMaxLength(20);

            entity.HasIndex(e => new { e.EntityType, e.EntityId });
            entity.HasIndex(e => e.CreatedAt);
        });
    }
}
