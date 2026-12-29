using Deed.Domain.Entities;
using Deed.Infrastructure.Persistence.Constants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Deed.Infrastructure.Persistence.Configurations;

internal sealed class TransferConfiguration : IEntityTypeConfiguration<Transfer>
{
    public void Configure(EntityTypeBuilder<Transfer> builder)
    {
        builder.ToTable(TableConfigurationConstants.Transfers);

        builder.Property(c => c.IsDeleted)
            .HasDefaultValue(false);

        builder.HasQueryFilter(c => !c.IsDeleted);

        builder.HasIndex(c => c.IsDeleted)
            .HasFilter("\"IsDeleted\" = false");

        builder.HasIndex(c => new { c.CreatedBy, c.IsDeleted });

        builder.HasKey(t => t.Id);

        builder.Property(x => x.Amount)
            .IsRequired()
            .HasPrecision(18, 2);

        builder.Property(x => x.DestinationAmount)
            .HasPrecision(18, 2);

        builder.Property(x => x.BankExternalId)
            .HasMaxLength(128);

        builder.Property(x => x.PairedExternalId)
            .HasMaxLength(128);

        builder.HasIndex(x => new { x.CreatedBy, x.BankExternalId })
            .HasFilter("\"BankExternalId\" IS NOT NULL AND \"IsDeleted\" = false");

        builder.Property(x => x.CreatedBy)
            .IsRequired()
            .HasMaxLength(256);

        builder.Property(x => x.UpdatedBy)
            .HasMaxLength(256);

        builder.HasOne(x => x.SourceCapital)
            .WithMany(x => x.TransfersOut)
            .HasForeignKey(x => x.SourceCapitalId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.DestinationCapital)
            .WithMany(x => x.TransfersIn)
            .HasForeignKey(x => x.DestinationCapitalId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
