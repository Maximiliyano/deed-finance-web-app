using Deed.Domain.Entities;
using Deed.Infrastructure.Persistence.Constants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Deed.Infrastructure.Persistence.Configurations;

internal sealed class BudgetEstimationConfiguration : IEntityTypeConfiguration<BudgetEstimation>
{
    public void Configure(EntityTypeBuilder<BudgetEstimation> builder)
    {
        builder.ToTable(TableConfigurationConstants.BudgetEstimations);

        builder.Property(e => e.IsDeleted)
            .HasDefaultValue(false);

        builder.HasQueryFilter(e => !e.IsDeleted);

        builder.HasIndex(e => e.IsDeleted)
            .HasFilter("\"IsDeleted\" = false");

        builder.HasIndex(e => new { e.CreatedBy, e.IsDeleted });

        builder.HasIndex(e => new { e.CreatedBy, e.PlannedFor });

        builder.HasKey(e => e.Id);

        builder.Property(e => e.Description)
            .IsRequired()
            .HasMaxLength(64);

        builder.Property(e => e.BudgetAmount)
            .IsRequired()
            .HasPrecision(18, 2);

        builder.Property(e => e.BudgetCurrency)
            .IsRequired()
            .HasConversion<int>();

        builder.Property(e => e.OrderIndex)
            .HasDefaultValue(0);

        builder.Property(e => e.IsCompleted)
            .HasDefaultValue(false);

        builder.Property(e => e.IsCancelled)
            .HasDefaultValue(false);

        builder.Property(e => e.RepeatMonthly)
            .HasDefaultValue(false);

        builder.HasIndex(e => e.PlannedFor)
            .HasFilter("\"RepeatMonthly\" = true AND \"IsDeleted\" = false");

        builder.HasIndex(e => new { e.CreatedBy, e.GoalId })
            .HasFilter("\"GoalId\" IS NOT NULL AND \"IsDeleted\" = false");

        builder.Property(e => e.CreatedBy)
            .IsRequired()
            .HasMaxLength(256);

        builder.Property(e => e.UpdatedBy)
            .HasMaxLength(256);

        builder.HasOne(e => e.Capital)
            .WithMany()
            .HasForeignKey(e => e.CapitalId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
