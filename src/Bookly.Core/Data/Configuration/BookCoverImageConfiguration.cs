using Bookly.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Bookly.Core.Data.Configuration;

public class BookCoverImageConfiguration : IEntityTypeConfiguration<BookCoverImage>
{
    public void Configure(EntityTypeBuilder<BookCoverImage> builder)
    {
        builder.HasKey(c => c.BookId);
        builder.Property(c => c.BookId).ValueGeneratedNever();
        builder.HasOne<Book>().WithOne().HasForeignKey<BookCoverImage>(c => c.BookId).OnDelete(DeleteBehavior.Cascade);

        builder.Property(c => c.SourceUrl).IsRequired().HasMaxLength(BookLimits.CoverUrl);
        builder.Property(c => c.ContentType).IsRequired().HasMaxLength(50);
        builder.Property(c => c.Content).IsRequired();
    }
}
