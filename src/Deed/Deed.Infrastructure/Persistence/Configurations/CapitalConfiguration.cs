using Deed.Domain.Constants;
using Deed.Domain.Entities;
using Deed.Infrastructure.Persistence.Constants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Deed.Infrastructure.Persistence.Configurations;

internal sealed class CapitalConfiguration : IEntityTypeConfiguration<Capital>
{
    public void Configure(EntityTypeBuilder<Capital> builder)
    {
        builder.ToTable(TableConfigurationConstants.Capitals);

        builder.Property(c => c.IsDeleted)
            .HasDefaultValue(false);

        builder.HasQueryFilter(c => !c.IsDeleted);

        builder.HasIndex(c => c.IsDeleted)
            .HasFilter("\"IsDeleted\" = false");

        builder.HasIndex(c => new { c.CreatedBy, c.IsDeleted });

        builder.HasKey(c => c.Id);

        builder.Property(c => c.Name)
            .IsRequired()
            .HasMaxLength(ValidationConstants.MaxLengthName);

        builder.Property(c => c.Balance)
            .IsRequired()
            .HasPrecision(18, 2);

        builder.Property(c => c.Currency)
            .IsRequired()
            .HasConversion<int>();

        builder.Property(x => x.IncludeInTotal).HasDefaultValue(true);
        builder.Property(x => x.OnlyForSavings).HasDefaultValue(false);
        builder.Property(x => x.IsManaged).HasDefaultValue(false);
        builder.Property(x => x.OrderIndex).HasDefaultValue(0);

        builder.HasIndex(c => c.BankConnectionId)
            .HasFilter("\"BankConnectionId\" IS NOT NULL");

        builder.Property(c => c.CreatedBy)
            .IsRequired()
            .HasMaxLength(256);

        builder.Property(c => c.UpdatedBy)
            .HasMaxLength(256);

        builder.Property(p => p.RowVersion)
            .HasColumnType("bytea")
            .IsConcurrencyToken()
            .ValueGeneratedOnAddOrUpdate();

        builder.HasMany(c => c.Incomes)
            .WithOne(i => i.Capital)
            .HasForeignKey(i => i.CapitalId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(c => c.Expenses)
            .WithOne(e => e.Capital)
            .HasForeignKey(e => e.CapitalId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasMany(c => c.TransfersIn)
            .WithOne(t => t.DestinationCapital)
            .HasForeignKey(t => t.DestinationCapitalId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasMany(c => c.TransfersOut)
            .WithOne(t => t.SourceCapital)
            .HasForeignKey(t => t.SourceCapitalId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
