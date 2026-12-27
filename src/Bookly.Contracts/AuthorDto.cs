namespace Bookly.Contracts;

public sealed record AuthorDto
{
    public int Id { get; init; }
    public required string Name { get; init; }
    public int BookCount { get; init; }
}

public sealed record AuthorInput
{
    public string? Name { get; init; }
}
