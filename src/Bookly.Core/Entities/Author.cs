namespace Bookly.Core.Entities;

public class Author
{
    public int Id { get; set; }
    /// <summary>Every user has authors of their own, so that renaming one changes no foreign library.</summary>
    public int OwnerId { get; set; }
    public required string Name { get; set; }
    public ICollection<BookAuthor> BookAuthors { get; set; } = [];
}
