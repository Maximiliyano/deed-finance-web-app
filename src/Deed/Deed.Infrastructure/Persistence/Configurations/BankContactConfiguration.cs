using Deed.Domain.Entities;
using Deed.Infrastructure.Persistence.Constants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Deed.Infrastructure.Persistence.Configurations;

internal sealed class BankContactConfiguration : IEntityTypeConfiguration<BankContact>
{
    public void Configure(EntityTypeBuilder<BankContact> builder)
    {
        builder.ToTable(TableConfigurationConstants.BankContacts);

        builder.HasKey(c => c.Id);

        builder.Property(c => c.Name)
            .IsRequired()
            .HasMaxLength(128);

        builder.Property(c => c.Kind)
            .IsRequired()
            .HasConversion<int>();

        builder.Property(c => c.IsOwn)
            .HasDefaultValue(false);

        builder.Property(c => c.CreatedBy)
            .IsRequired()
            .HasMaxLength(256);

        builder.Property(c => c.UpdatedBy)
            .HasMaxLength(256);

        builder.HasIndex(c => c.CreatedBy);

        builder.HasMany(c => c.Identifiers)
            .WithOne()
            .HasForeignKey(i => i.ContactId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
