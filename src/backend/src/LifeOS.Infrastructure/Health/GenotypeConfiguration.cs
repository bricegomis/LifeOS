using LifeOS.Domain.Health;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LifeOS.Infrastructure.Health;

internal sealed class GeneticVariantConfiguration : IEntityTypeConfiguration<GeneticVariant>
{
    public void Configure(EntityTypeBuilder<GeneticVariant> builder)
    {
        builder.ToTable("genetic_variants", HealthSchema.Name, t =>
            t.HasCheckConstraint("ck_genetic_variant_watch", "\"WatchAllele\" IS NULL OR \"WatchAllele\" IN ('A', 'C', 'G', 'T')"));
        builder.HasKey(v => v.Id);
        builder.Property(v => v.Id).ValueGeneratedNever();
        builder.Property(v => v.Rsid).HasMaxLength(20).IsRequired();
        builder.Property(v => v.Gene).HasMaxLength(40).IsRequired();
        builder.Property(v => v.Name).HasMaxLength(100).IsRequired();
        builder.Property(v => v.Group).HasMaxLength(60).IsRequired();
        builder.Property(v => v.WatchAllele).HasMaxLength(1);
        builder.Property(v => v.Genotype).HasMaxLength(4);
        builder.Property(v => v.About).HasMaxLength(GeneticVariant.MaxTextLength);
        builder.Property(v => v.Means).HasMaxLength(GeneticVariant.MaxTextLength);
        builder.Property(v => v.Todo).HasMaxLength(GeneticVariant.MaxTextLength);
        builder.Property(v => v.MarkerIds).HasColumnName("marker_ids").IsRequired();
        builder.Ignore(v => v.Status);
        builder.Ignore(v => v.Copies);
        HealthOwnership.Configure(builder);
        builder.HasIndex(v => new { v.HouseholdId, v.OwnerUserId, v.Rsid }).IsUnique();
    }
}

internal sealed class GenotypeSourceConfiguration : IEntityTypeConfiguration<GenotypeSource>
{
    public void Configure(EntityTypeBuilder<GenotypeSource> builder)
    {
        builder.ToTable("genotype_sources", HealthSchema.Name);
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        HealthOwnership.Configure(builder);
        // One genotype file per account; it goes with its document.
        builder.HasIndex(s => new { s.HouseholdId, s.OwnerUserId }).IsUnique();
        builder.HasOne<HealthDocument>().WithMany().HasForeignKey(s => s.DocumentId).OnDelete(DeleteBehavior.Cascade);
    }
}
