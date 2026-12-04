using Deed.Domain.Entities;
using Deed.Infrastructure.Persistence.Constants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Deed.Infrastructure.Persistence.Configurations;

internal sealed class BankRuleConfiguration : IEntityTypeConfiguration<BankRule>
{
    public void Configure(EntityTypeBuilder<BankRule> builder)
    {
        builder.ToTable(TableConfigurationConstants.BankRules);

        builder.HasKey(r => r.Id);

        builder.Property(r => r.Counterparty)
            .IsRequired()
            .HasMaxLength(128);

        builder.Property(r => r.Direction)
            .IsRequired()
            .HasConversion<int>();

        builder.Property(r => r.Action)
            .IsRequired()
            .HasConversion<int>();

        builder.Property(r => r.CreatedBy)
            .IsRequired()
            .HasMaxLength(256);

        builder.Property(r => r.UpdatedBy)
            .HasMaxLength(256);

        builder.HasIndex(r => new { r.CreatedBy, r.Direction, r.Counterparty })
            .IsUnique();
    }
}
