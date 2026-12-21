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

internal sealed class SentNotificationConfiguration : IEntityTypeConfiguration<SentNotification>
{
    public void Configure(EntityTypeBuilder<SentNotification> builder)
    {
        builder.ToTable("notifications", RemindersSchema.Name);
        builder.HasKey(n => n.Id);
        builder.Property(n => n.Id).ValueGeneratedNever();
        builder.Property(n => n.Kind).HasMaxLength(20).IsRequired();
        builder.Property(n => n.Key).HasMaxLength(SentNotification.MaxKeyLength).IsRequired();
        builder.Property(n => n.Title).HasMaxLength(SentNotification.MaxTitleLength).IsRequired();
        builder.Property(n => n.Body).HasMaxLength(SentNotification.MaxBodyLength).IsRequired();
        builder.Property(n => n.Url).HasMaxLength(SentNotification.MaxUrlLength).IsRequired();
        builder.HasOne<Household>().WithMany().HasForeignKey(n => n.HouseholdId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(n => n.OwnerUserId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(n => new { n.HouseholdId, n.OwnerUserId, n.Key }).IsUnique();
        builder.HasIndex(n => new { n.HouseholdId, n.OwnerUserId, n.SentAt });
        builder.HasIndex(n => n.SentAt);
    }
}

internal sealed class SeenProposalsConfiguration : IEntityTypeConfiguration<SeenProposals>
{
    public void Configure(EntityTypeBuilder<SeenProposals> builder)
    {
        builder.ToTable("seen_proposals", RemindersSchema.Name);
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.Key).HasMaxLength(20).IsRequired();
        builder.HasOne<Household>().WithMany().HasForeignKey(p => p.HouseholdId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(p => p.OwnerUserId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(p => new { p.HouseholdId, p.OwnerUserId, p.Key }).IsUnique();
    }
}
