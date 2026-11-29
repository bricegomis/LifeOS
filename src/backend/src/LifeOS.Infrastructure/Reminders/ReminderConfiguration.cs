using LifeOS.Domain.Households;
using LifeOS.Domain.Reminders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LifeOS.Infrastructure.Reminders;

/// <summary>The Reminders module owns its PostgreSQL schema (ADR 0009, ADR 0024).</summary>
internal static class RemindersSchema
{
    public const string Name = "reminders";
}

internal sealed class ReminderSettingsConfiguration : IEntityTypeConfiguration<ReminderSettings>
{
    public void Configure(EntityTypeBuilder<ReminderSettings> builder)
    {
        builder.ToTable("settings", RemindersSchema.Name);
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.HasOne<Household>().WithMany().HasForeignKey(s => s.HouseholdId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(s => s.OwnerUserId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(s => new { s.HouseholdId, s.OwnerUserId }).IsUnique();
    }
}

internal sealed class PushDeviceConfiguration : IEntityTypeConfiguration<PushDevice>
{
    public void Configure(EntityTypeBuilder<PushDevice> builder)
    {
        builder.ToTable("devices", RemindersSchema.Name);
        builder.HasKey(d => d.Id);
        builder.Property(d => d.Id).ValueGeneratedNever();
        builder.Property(d => d.Endpoint).HasMaxLength(PushDevice.MaxEndpointLength).IsRequired();
        builder.Property(d => d.P256dh).HasMaxLength(200).IsRequired();
        builder.Property(d => d.Auth).HasMaxLength(100).IsRequired();
        builder.HasOne<Household>().WithMany().HasForeignKey(d => d.HouseholdId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(d => d.OwnerUserId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(d => d.Endpoint).IsUnique();
        builder.HasIndex(d => new { d.HouseholdId, d.OwnerUserId });
    }
}
