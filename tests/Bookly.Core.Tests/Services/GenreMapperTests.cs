using Bookly.Contracts;
using Bookly.Core.Services;

namespace Bookly.Core.Tests.Services;

/// <summary>The keywords are those the catalogs really deliver.</summary>
public class GenreMapperTests
{
    [Fact]
    public void Dnb_ProductGroupAndHeading_GiveOneGenre() =>
        Assert.Equal([Genre.Crime], GenreMapper.FromDnb(
            ["(Produktform)Paperback / softback", "(BISAC Subject Heading)FIC031000", "Schule",
                "(VLB-WN)2121: Taschenbuch / Belletristik/Krimis, Thriller, Spionage"],
            ["Fiktionale Darstellung", "Krimis, Thriller, Spionage"], ["830", "B"], "Thriller"));

    [Fact]
    public void Dnb_FreeKeywords_AreIgnored() =>
        Assert.Equal([Genre.Classic], GenreMapper.FromDnb(
            ["(BISAC Subject Heading)FIC004000", "Fantasy", "Bildband", "Germanistik"],
            ["Erzählende Literatur: Hauptwerk vor 1945", "Erzählende Literatur"], ["830", "B"], null));

    [Theory]
    [InlineData("(VLB-WN)1122: Hardcover, Softcover / Belletristik/Historische Kriminalromane", Genre.Crime, Genre.Historical)]
    [InlineData("(VLB-WN)1182: Hardcover, Softcover / Belletristik/Comic, Cartoon, Humor, Satire/Manga, Manhwa", Genre.Comic)]
    [InlineData("(VLB-WN)1112: Hardcover, Softcover / Belletristik/Gegenwartsliteratur (ab 1945)", Genre.Novel)]
    [InlineData("(VLB-WN)1260: Hardcover, Softcover / Kinder- und Jugendbücher/Jugendbücher ab 12 Jahre", Genre.YoungAdult)]
    [InlineData("(VLB-WN)1250: Hardcover, Softcover / Kinder- und Jugendbücher/Kinderbücher bis 11 Jahre", Genre.Children)]
    [InlineData("(VLB-WN)9637", Genre.Computing)]
    [InlineData("(VLB-WN)1455: Hardcover, Softcover / Ratgeber/Essen, Trinken/Themenkochbücher", Genre.Cooking)]
    [InlineData("(VLB-WN)1971: Hardcover, Softcover / Sachbücher/Politik, Gesellschaft, Wirtschaft/Biographien, Autobiographien", Genre.Biography, Genre.Society)]
    [InlineData("(VLB-WN)1191: Hardcover, Softcover / Belletristik/Geschenkbücher")]
    [InlineData("(BISAC Subject Heading)U")]
    public void Dnb_Codes(string keyword, params Genre[] expected) =>
        Assert.Equal(expected, GenreMapper.FromDnb([keyword], [], [], null));

    [Theory]
    [InlineData("Kriminalroman", "B", Genre.Crime)]
    [InlineData("ein Märchen-Roman", "K", Genre.Novel)]
    [InlineData("historischer Roman", "B", Genre.Historical)]
    [InlineData("Autobiographie", "920", Genre.Biography)]
    [InlineData("alles über Romane", "004", Genre.Novel)]
    [InlineData("eine Romanze", "K", Genre.Novel)]
    [InlineData(null, "K", Genre.Children)]
    [InlineData(null, "914.36", Genre.Travel)]
    [InlineData(null, "005.8", Genre.Computing)]
    public void Dnb_WithoutTradeData_UsesSubtitleOrSubjectGroup(string? subtitle, string group, Genre expected) =>
        Assert.Equal([expected], GenreMapper.FromDnb([], [], [group], subtitle));

    [Fact]
    public void Subjects_OfANovel_AreNotTakenAsNonFiction() =>
        Assert.Equal([Genre.ScienceFiction, Genre.Children, Genre.YoungAdult], GenreMapper.FromSubjects(
            ["survival", "Science fiction", "Dystopian fiction", "Fiction", "Juvenile fiction", "Young adult fiction", "History", "Television programs"]));

    [Theory]
    [InlineData("Fiction, fantasy, general", Genre.Fantasy)]
    [InlineData("Fiction / Mystery & Detective / General", Genre.Crime)]
    [InlineData("Biography & Autobiography", Genre.Biography)]
    [InlineData("Fiction", Genre.Novel)]
    [InlineData("Computers", Genre.Computing)]
    public void Subjects_AreSplit(string subject, Genre expected) =>
        Assert.Equal([expected], GenreMapper.FromSubjects([subject]));

    [Fact]
    public void Unknown_GivesNothing()
    {
        Assert.Empty(GenreMapper.FromSubjects(["Owls", ""]));
        Assert.Empty(GenreMapper.FromDnb(["Eule"], ["Fiktionale Darstellung"], [], null));
    }
}
