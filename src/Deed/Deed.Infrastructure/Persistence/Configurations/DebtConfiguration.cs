using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Infrastructure.Persistence.Constants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Deed.Infrastructure.Persistence.Configurations;

internal sealed class DebtConfiguration : IEntityTypeConfiguration<Debt>
{
    public void Configure(EntityTypeBuilder<Debt> builder)
    {
        builder.ToTable(TableConfigurationConstants.Debts);

        builder.Property(d => d.IsDeleted)
            .HasDefaultValue(false);

        builder.HasQueryFilter(d => !d.IsDeleted);

        builder.HasIndex(d => d.IsDeleted)
            .HasFilter("\"IsDeleted\" = false");

        builder.HasIndex(d => new { d.CreatedBy, d.IsDeleted });

        builder.HasKey(d => d.Id);

        builder.Property(d => d.Item)
            .IsRequired()
            .HasMaxLength(64);

        builder.Property(d => d.Amount)
            .IsRequired()
            .HasPrecision(18, 2);

        builder.Property(d => d.RepaidAmount)
            .HasPrecision(18, 2)
            .HasDefaultValue(0m);

        builder.Property(d => d.Currency)
            .IsRequired()
            .HasConversion<int>();

        builder.Property(d => d.Source)
            .IsRequired()
            .HasMaxLength(128);

        builder.Property(d => d.Recipient)
            .IsRequired()
            .HasMaxLength(128);

        builder.Property(d => d.Note)
            .HasMaxLength(512);

        builder.Property(d => d.IsPaid)
            .HasDefaultValue(false);

        builder.Property(d => d.Direction)
            .HasConversion<int>()
            .HasDefaultValue(DebtDirection.Borrowed);

        builder.Property(d => d.BankExternalId)
            .HasMaxLength(128);

        builder.HasIndex(d => new { d.CreatedBy, d.BankExternalId })
            .HasFilter("\"BankExternalId\" IS NOT NULL");

        builder.Property(d => d.RepaidByExternalId)
            .HasMaxLength(128);

        builder.HasIndex(d => new { d.CreatedBy, d.ContactId })
            .HasFilter("\"ContactId\" IS NOT NULL");

        builder.HasOne(d => d.Capital)
            .WithMany()
            .HasForeignKey(d => d.CapitalId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.Property(d => d.OrderIndex)
            .HasDefaultValue(0);

        builder.Property(d => d.CreatedBy)
            .IsRequired()
            .HasMaxLength(256);

        builder.Property(d => d.UpdatedBy)
            .HasMaxLength(256);
    }
}
