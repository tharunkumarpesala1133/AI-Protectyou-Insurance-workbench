using ClaimsWorkbench.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace ClaimsWorkbench.Api.Data;

public sealed class WorkbenchDb(DbContextOptions<WorkbenchDb> options) : DbContext(options)
{
    private static readonly ValueConverter<DateTime, DateTime> UtcDateTimeConverter = new(
        value => value,
        value => DateTime.SpecifyKind(value, DateTimeKind.Utc));

    private static readonly ValueConverter<DateTime?, DateTime?> NullableUtcDateTimeConverter = new(
        value => value,
        value => value.HasValue ? DateTime.SpecifyKind(value.Value, DateTimeKind.Utc) : value);

    public DbSet<Adjuster> Adjusters => Set<Adjuster>();
    public DbSet<Repairer> Repairers => Set<Repairer>();
    public DbSet<Claimant> Claimants => Set<Claimant>();
    public DbSet<Policy> Policies => Set<Policy>();
    public DbSet<Claim> Claims => Set<Claim>();
    public DbSet<ClaimEvent> ClaimEvents => Set<ClaimEvent>();
    public DbSet<ClaimDocument> Documents => Set<ClaimDocument>();
    public DbSet<RepairerMessage> Messages => Set<RepairerMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Claim>()
            .Ignore(claim => claim.Outstanding)
            .HasIndex(claim => claim.ClaimNumber)
            .IsUnique();
        modelBuilder.Entity<Claim>().Property(claim => claim.Version).IsConcurrencyToken();
        modelBuilder.Entity<Policy>().HasIndex(policy => policy.PolicyNumber).IsUnique();

        modelBuilder.Entity<Claim>()
            .HasOne(claim => claim.Claimant)
            .WithMany()
            .HasForeignKey(claim => claim.ClaimantId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<Claim>()
            .HasOne(claim => claim.Policy)
            .WithMany()
            .HasForeignKey(claim => claim.PolicyId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<Claim>()
            .HasOne(claim => claim.Adjuster)
            .WithMany()
            .HasForeignKey(claim => claim.AdjusterId)
            .OnDelete(DeleteBehavior.SetNull);
        modelBuilder.Entity<Claim>()
            .HasOne(claim => claim.Repairer)
            .WithMany()
            .HasForeignKey(claim => claim.RepairerId)
            .OnDelete(DeleteBehavior.SetNull);
        modelBuilder.Entity<RepairerMessage>()
            .HasOne(message => message.Repairer)
            .WithMany()
            .HasForeignKey(message => message.RepairerId)
            .OnDelete(DeleteBehavior.Restrict);

        foreach (var property in modelBuilder.Model.GetEntityTypes().SelectMany(entity => entity.GetProperties()))
        {
            if (property.ClrType == typeof(DateTime))
                property.SetValueConverter(UtcDateTimeConverter);
            else if (property.ClrType == typeof(DateTime?))
                property.SetValueConverter(NullableUtcDateTimeConverter);
        }
    }
}
