using LifeOS.Domain.Households;
using LifeOS.Domain.Notes;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LifeOS.Infrastructure.Notes;

/// <summary>The Notes module owns its PostgreSQL schema (ADR 0009, ADR 0046).</summary>
internal static class NotesSchema
{
    public const string Name = "notes";
}

internal sealed class NotePageConfiguration : IEntityTypeConfiguration<NotePage>
{
    public void Configure(EntityTypeBuilder<NotePage> builder)
    {
        builder.ToTable("pages", NotesSchema.Name);
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.HasAlternateKey(p => new { p.Id, p.OwnerUserId });
        builder.Property(p => p.Title).HasMaxLength(NotePage.MaxTitleLength).IsRequired();
        builder.Property(p => p.Content).IsRequired();
        builder.Property(p => p.Search).IsRequired();
        builder.Property(p => p.Icon).HasMaxLength(NotePage.MaxIconLength);
        builder.Property(p => p.Tags).IsRequired();
        // Two devices saving the same version at the same instant: the second is refused.
        builder.Property(p => p.Version).IsConcurrencyToken();
        builder.Ignore(p => p.IsArchived);
        builder.Ignore(p => p.LoneLink);
        builder.HasOne<Household>().WithMany().HasForeignKey(p => p.HouseholdId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(p => p.OwnerUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(p => new { p.HouseholdId, p.OwnerUserId });
        builder.HasIndex(p => p.WantsLinkTitle).HasFilter("\"WantsLinkTitle\"");
        // The parent belongs to the same account (nullable composite key: no parent, no check).
        builder.HasOne<NotePage>().WithMany().HasForeignKey(p => new { p.ParentId, p.OwnerUserId })
            .HasPrincipalKey(p => new { p.Id, p.OwnerUserId }).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class NoteLinkConfiguration : IEntityTypeConfiguration<NoteLink>
{
    public void Configure(EntityTypeBuilder<NoteLink> builder)
    {
        builder.ToTable("links", NotesSchema.Name);
        builder.HasKey(l => new { l.SourceId, l.Position });
        builder.Property(l => l.TitleKey).HasMaxLength(WikiLinks.MaxTitleLength).IsRequired();
        builder.HasOne<NotePage>().WithMany().HasForeignKey(l => new { l.SourceId, l.OwnerUserId })
            .HasPrincipalKey(p => new { p.Id, p.OwnerUserId }).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<NotePage>().WithMany().HasForeignKey(l => new { l.TargetId, l.OwnerUserId })
            .HasPrincipalKey(p => new { p.Id, p.OwnerUserId }).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(l => new { l.OwnerUserId, l.TitleKey });
    }
}

internal sealed class NoteFileConfiguration : IEntityTypeConfiguration<NoteFile>
{
    public void Configure(EntityTypeBuilder<NoteFile> builder)
    {
        builder.ToTable("files", NotesSchema.Name);
        builder.HasKey(f => f.Id);
        builder.Property(f => f.Id).ValueGeneratedNever();
        builder.Property(f => f.Name).HasMaxLength(NoteFile.MaxNameLength).IsRequired();
        builder.Property(f => f.FileName).HasMaxLength(100).IsRequired();
        builder.Property(f => f.ContentType).HasMaxLength(100).IsRequired();
        builder.Ignore(f => f.Path);
        builder.HasOne<NotePage>().WithMany().HasForeignKey(f => new { f.PageId, f.OwnerUserId })
            .HasPrincipalKey(p => new { p.Id, p.OwnerUserId }).OnDelete(DeleteBehavior.Cascade);
    }
}
