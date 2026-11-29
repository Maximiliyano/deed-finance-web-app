using Deed.Domain.Entities;
using Deed.Infrastructure.Persistence.Constants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Deed.Infrastructure.Persistence.Configurations;

internal sealed class UserDeviceConfiguration : IEntityTypeConfiguration<UserDevice>
{
    public void Configure(EntityTypeBuilder<UserDevice> builder)
    {
        builder.ToTable(TableConfigurationConstants.UserDevices);

        builder.HasKey(d => d.Id);

        builder.Property(d => d.IsDeleted)
            .HasDefaultValue(false);

        builder.HasQueryFilter(d => !d.IsDeleted);

        builder.HasIndex(d => new { d.CreatedBy, d.DeviceKey })
            .IsUnique()
            .HasFilter("[IsDeleted] = 0");

        builder.Property(d => d.DeviceKey)
            .IsRequired()
            .HasMaxLength(64);

        builder.Property(d => d.Label)
            .IsRequired()
            .HasMaxLength(128)
            .HasDefaultValue(string.Empty);

        builder.Property(d => d.UserAgent)
            .IsRequired()
            .HasMaxLength(512)
            .HasDefaultValue(string.Empty);

        builder.Property(d => d.IpAddress)
            .HasMaxLength(64);

        builder.Property(d => d.IsAcknowledged)
            .HasDefaultValue(false);

        builder.Property(d => d.CreatedBy)
            .IsRequired()
            .HasMaxLength(256);

        builder.Property(d => d.UpdatedBy)
            .HasMaxLength(256);
    }
}
