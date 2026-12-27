namespace Bookly.Core.Entities;

/// <summary>Feldlängen, gemeinsam genutzt von Datenbankschema und Validierung.</summary>
public static class BookLimits
{
    public const int Title = 500;
    public const int Subtitle = 500;
    public const int Publisher = 300;
    public const int Language = 10;
    public const int Description = 4000;
    public const int Notes = 4000;
    public const int LentTo = 200;
    public const int AuthorName = 300;
    public const int CoverUrl = 2048;
    public const int MetadataSource = 50;
}
