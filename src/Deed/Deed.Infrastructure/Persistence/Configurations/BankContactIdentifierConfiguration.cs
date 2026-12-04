using Deed.Domain.Entities;
using Deed.Infrastructure.Persistence.Constants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Deed.Infrastructure.Persistence.Configurations;

internal sealed class BankContactIdentifierConfiguration : IEntityTypeConfiguration<BankContactIdentifier>
{
    public void Configure(EntityTypeBuilder<BankContactIdentifier> builder)
    {
        builder.ToTable(TableConfigurationConstants.BankContactIdentifiers);

        builder.HasKey(i => i.Id);

        builder.Property(i => i.Type)
            .IsRequired()
            .HasConversion<int>();

        builder.Property(i => i.Value)
            .IsRequired()
            .HasMaxLength(64);

        builder.Property(i => i.CreatedBy)
            .IsRequired()
            .HasMaxLength(256);

        builder.HasIndex(i => new { i.CreatedBy, i.Type, i.Value })
            .IsUnique();
    }
}
