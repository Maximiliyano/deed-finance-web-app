using Deed.Domain.Constants;
using Deed.Domain.Entities;
using Deed.Infrastructure.Persistence.Constants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Deed.Infrastructure.Persistence.Configurations;

internal sealed class TransferRequestConfiguration : IEntityTypeConfiguration<TransferRequest>
{
    public void Configure(EntityTypeBuilder<TransferRequest> builder)
    {
        builder.ToTable(TableConfigurationConstants.TransferRequests);

        builder.HasKey(r => r.Id);

        builder.HasIndex(r => new { r.RecipientUserId, r.Status });

        builder.HasIndex(r => new { r.CreatedBy, r.Status });

        builder.Property(r => r.RecipientUserId)
            .IsRequired()
            .HasMaxLength(256);

        builder.Property(r => r.SenderLabel)
            .HasMaxLength(256);

        builder.Property(r => r.RecipientLabel)
            .HasMaxLength(256);

        builder.Property(r => r.Amount)
            .IsRequired()
            .HasPrecision(18, 2);

        builder.Property(r => r.Currency)
            .IsRequired()
            .HasConversion<int>();

        builder.Property(r => r.Note)
            .HasMaxLength(ValidationConstants.MaxLengthPurpose);

        builder.Property(r => r.Status)
            .IsRequired()
            .HasConversion<int>();

        builder.Property(r => r.CreatedBy)
            .IsRequired()
            .HasMaxLength(256);

        builder.Property(r => r.UpdatedBy)
            .HasMaxLength(256);

        builder.Property(r => r.RowVersion)
            .HasColumnType("bytea")
            .IsConcurrencyToken()
            .ValueGeneratedOnAddOrUpdate();
    }
}
