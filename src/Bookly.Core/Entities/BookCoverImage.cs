namespace Bookly.Core.Entities;

/// <summary>Own copy of a cover. In a separate table, so that book lists do not load the images.</summary>
public class BookCoverImage
{
    public int BookId { get; set; }
    public required string SourceUrl { get; set; }
    public required string ContentType { get; set; }
    public required byte[] Content { get; set; }
}
