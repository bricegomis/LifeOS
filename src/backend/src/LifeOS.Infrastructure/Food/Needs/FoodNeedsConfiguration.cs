using LifeOS.Domain.Food.Foods;
using LifeOS.Domain.Food.Needs;
using LifeOS.Domain.Households;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LifeOS.Infrastructure.Food.Needs;

internal sealed class NeedRuleConfiguration : IEntityTypeConfiguration<NeedRule>
{
    public void Configure(EntityTypeBuilder<NeedRule> builder)
    {
        builder.ToTable("need_rules", FoodSchema.Name, t =>
        {
            t.HasCheckConstraint("ck_need_rule_level", "\"Level\" IN ('avoid', 'limit', 'reintroduce')");
            t.HasCheckConstraint("ck_need_rule_step", "\"Level\" <> 'reintroduce' OR \"Step\" IS NOT NULL");
        });
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.HasAlternateKey(r => new { r.Id, r.HouseholdId });
        builder.Property(r => r.Subject).HasMaxLength(NeedRule.MaxSubjectLength).IsRequired();
        builder.Property(r => r.Level).HasMaxLength(12).IsRequired();
        builder.Property(r => r.Detail).HasMaxLength(NeedRule.MaxDetailLength);
        builder.Property(r => r.Step).HasMaxLength(NeedRule.MaxStepLength);
        builder.HasOne<Household>().WithMany().HasForeignKey(r => r.HouseholdId).OnDelete(DeleteBehavior.Cascade);
        // A need belongs to a profile of its household; deleting the profile deletes its needs.
        builder.HasOne<MemberProfile>().WithMany().HasForeignKey(r => new { r.MemberProfileId, r.HouseholdId })
            .HasPrincipalKey(p => new { p.Id, p.HouseholdId }).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(r => new { r.MemberProfileId, r.Subject }).IsUnique();

        builder.OwnsMany(r => r.Entries, entries =>
        {
            entries.ToTable("need_entries", FoodSchema.Name, t =>
            {
                t.HasCheckConstraint("ck_need_entry_kind", "\"Kind\" IN ('trial', 'step')");
                t.HasCheckConstraint("ck_need_entry_trial",
                    "\"Kind\" <> 'trial' OR (\"Verdict\" IN ('good', 'mild', 'bad') AND (\"FoodItemId\" IS NOT NULL OR \"What\" IS NOT NULL))");
                t.HasCheckConstraint("ck_need_entry_step", "\"Kind\" <> 'step' OR \"ToStep\" IS NOT NULL");
            });
            entries.WithOwner().HasForeignKey("RuleId");
            entries.HasKey(e => e.Id);
            entries.Property(e => e.Id).ValueGeneratedNever();
            entries.Property(e => e.Kind).HasMaxLength(5).IsRequired();
            entries.Property(e => e.What).HasMaxLength(NeedEntry.MaxWhatLength);
            entries.Property(e => e.Portion).HasMaxLength(NeedEntry.MaxPortionLength);
            entries.Property(e => e.Verdict).HasMaxLength(4);
            entries.Property(e => e.Note).HasMaxLength(NeedEntry.MaxNoteLength);
            entries.Property(e => e.FromStep).HasMaxLength(NeedRule.MaxStepLength);
            entries.Property(e => e.ToStep).HasMaxLength(NeedRule.MaxStepLength);
            // The tested food is a food of the same household, a real link; a food with trials is archived, never deleted.
            entries.HasOne<FoodItem>().WithMany().HasForeignKey(e => new { e.FoodItemId, e.HouseholdId })
                .HasPrincipalKey(f => new { f.Id, f.HouseholdId }).OnDelete(DeleteBehavior.Restrict);
            entries.HasIndex(e => e.FoodItemId);
        });
        builder.Navigation(r => r.Entries).HasField("_entries").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class KitchenEquipmentConfiguration : IEntityTypeConfiguration<KitchenEquipment>
{
    public void Configure(EntityTypeBuilder<KitchenEquipment> builder)
    {
        builder.ToTable("kitchen_equipment", FoodSchema.Name);
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();
        builder.Property(e => e.Name).HasMaxLength(KitchenEquipment.MaxNameLength).IsRequired();
        builder.Property(e => e.Detail).HasMaxLength(KitchenEquipment.MaxDetailLength);
        builder.HasOne<Household>().WithMany().HasForeignKey(e => e.HouseholdId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(e => new { e.HouseholdId, e.Name }).IsUnique();
    }
}

internal sealed class FoodNeedsNoteConfiguration : IEntityTypeConfiguration<FoodNeedsNote>
{
    public void Configure(EntityTypeBuilder<FoodNeedsNote> builder)
    {
        builder.ToTable("needs_notes", FoodSchema.Name);
        builder.HasKey(n => n.Id);
        builder.Property(n => n.Id).ValueGeneratedNever();
        builder.Property(n => n.Text).HasMaxLength(FoodNeedsNote.MaxTextLength).IsRequired();
        builder.HasOne<Household>().WithMany().HasForeignKey(n => n.HouseholdId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<MemberProfile>().WithMany().HasForeignKey(n => new { n.MemberProfileId, n.HouseholdId })
            .HasPrincipalKey(p => new { p.Id, p.HouseholdId }).OnDelete(DeleteBehavior.Cascade);
        // One text per profile, and one for the household's cooking habits.
        builder.HasIndex(n => n.MemberProfileId).IsUnique().HasFilter("\"MemberProfileId\" IS NOT NULL");
        builder.HasIndex(n => n.HouseholdId).IsUnique().HasFilter("\"MemberProfileId\" IS NULL").HasDatabaseName("ix_needs_notes_household_habits");
    }
}
