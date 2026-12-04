using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Infrastructure.Persistence.Constants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Deed.Infrastructure.Persistence.Configurations;

internal sealed class UserSettingsConfiguration : IEntityTypeConfiguration<UserSettings>
{
    public void Configure(EntityTypeBuilder<UserSettings> builder)
    {
        builder.ToTable(TableConfigurationConstants.UserSettings);

        builder.HasKey(s => s.Id);

        builder.Property(s => s.Currency)
            .IsRequired()
            .HasConversion<int>();

        builder.Property(s => s.Theme)
            .IsRequired()
            .HasConversion<int>()
            .HasDefaultValue(ThemeType.System);

        builder.Property(s => s.BalanceReminderEnabled)
            .HasDefaultValue(false);

        builder.Property(s => s.BalanceReminderCron)
            .HasMaxLength(128);

        builder.Property(s => s.ExpenseReminderEnabled)
            .HasDefaultValue(false);

        builder.Property(s => s.ExpenseReminderCron)
            .HasMaxLength(128);

        builder.Property(s => s.DebtReminderEnabled)
            .HasDefaultValue(false);

        builder.Property(s => s.DebtReminderCron)
            .HasMaxLength(128);

        builder.Property(s => s.TimeZoneId)
            .HasMaxLength(64);

        builder.Property(s => s.UtilityBillReminderEnabled)
            .HasDefaultValue(false);

        builder.Property(s => s.UtilityBillReminderCron)
            .HasMaxLength(128);

        builder.Property(s => s.EmailNotificationsEnabled)
            .HasDefaultValue(false);

        builder.Property(s => s.BankAlertsEmailEnabled)
            .HasDefaultValue(false);

        builder.Property(s => s.AiCategorySuggestionsEnabled)
            .HasDefaultValue(false);

        builder.Property(s => s.Email)
            .HasMaxLength(256);

        builder.Property(s => s.CreatedBy)
            .IsRequired()
            .HasMaxLength(256);

        builder.Property(s => s.UpdatedBy)
            .HasMaxLength(256);

        builder.HasIndex(s => s.CreatedBy)
            .IsUnique();
    }
}
