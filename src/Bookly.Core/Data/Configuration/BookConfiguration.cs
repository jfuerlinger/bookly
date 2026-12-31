using Bookly.Contracts;
using Bookly.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Bookly.Core.Data.Configuration;

public class BookConfiguration : IEntityTypeConfiguration<Book>
{
    public void Configure(EntityTypeBuilder<Book> builder)
    {
        builder.HasKey(b => b.Id);

        // Null for books without an ISBN; PostgreSQL allows any number of nulls in a unique index.
        builder.Property(b => b.NormalizedIsbn).HasMaxLength(13);

        builder.HasOne(b => b.Owner).WithMany().HasForeignKey(b => b.OwnerId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(b => new { b.OwnerId, b.NormalizedIsbn })
            .IsUnique();

        builder.Property(b => b.Isbn10).HasMaxLength(10);
        builder.Property(b => b.Isbn13).HasMaxLength(13);

        builder.Property(b => b.Title)
            .IsRequired()
            .HasMaxLength(BookLimits.Title);

        builder.HasIndex(b => new { b.OwnerId, b.Title });

        builder.Property(b => b.Subtitle).HasMaxLength(BookLimits.Subtitle);
        builder.Property(b => b.Publisher).HasMaxLength(BookLimits.Publisher);
        builder.Property(b => b.Language).HasMaxLength(BookLimits.Language);
        builder.Property(b => b.Description).HasMaxLength(BookLimits.Description);

        builder.PrimitiveCollection(b => b.Genres)
            .ElementType(genre => genre.HasConversion<string>().HasMaxLength(20));

        builder.Property(b => b.CoverSmallUrl).HasMaxLength(BookLimits.CoverUrl);
        builder.Property(b => b.CoverMediumUrl).HasMaxLength(BookLimits.CoverUrl);
        builder.Property(b => b.CoverLargeUrl).HasMaxLength(BookLimits.CoverUrl);

        builder.Property(b => b.MetadataSource)
            .IsRequired()
            .HasMaxLength(BookLimits.MetadataSource);

        builder.Property(b => b.Status)
            .HasConversion<string>()
            .HasMaxLength(20)
            .HasDefaultValue(ReadingStatus.Unread)
            .HasSentinel(ReadingStatus.Unread);
        builder.HasIndex(b => new { b.OwnerId, b.Status });

        builder.Property(b => b.Notes).HasMaxLength(BookLimits.Notes);
        builder.Property(b => b.LentTo).HasMaxLength(BookLimits.LentTo);
        builder.ToTable(t => t.HasCheckConstraint("CK_Books_Rating", "\"Rating\" BETWEEN 1 AND 5"));

        builder.Property(b => b.CreatedAtUtc).IsRequired();
        builder.Property(b => b.UpdatedAtUtc).IsRequired();
    }
}
