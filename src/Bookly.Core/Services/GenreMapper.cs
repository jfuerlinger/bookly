using System.Text.RegularExpressions;
using Bookly.Contracts;

namespace Bookly.Core.Services;

/// <summary>Translates the classifications of the catalogs into the few genres of Bookly.</summary>
public static partial class GenreMapper
{
    private const int MaxFromCatalog = 3;

    private static readonly HashSet<Genre> Fiction =
    [
        Genre.Classic, Genre.Crime, Genre.Fantasy, Genre.ScienceFiction, Genre.Historical, Genre.Romance,
        Genre.Humor, Genre.Comic, Genre.Poetry, Genre.Children, Genre.YoungAdult,
    ];

    /// <summary>
    /// Product groups of the German book trade ("Warengruppen"), without the first digit, which is the binding.
    /// The longest matching beginning counts.
    /// </summary>
    private static readonly Dictionary<string, Genre[]> ProductGroups = new()
    {
        ["1"] = [Genre.Novel], ["111"] = [Genre.Classic], ["113"] = [Genre.Historical], ["12"] = [Genre.Crime],
        ["122"] = [Genre.Crime, Genre.Historical], ["130"] = [Genre.Fantasy, Genre.ScienceFiction],
        ["131"] = [Genre.ScienceFiction], ["132"] = [Genre.Fantasy], ["133"] = [Genre.Fantasy],
        ["141"] = [Genre.Romance], ["144"] = [Genre.Humor], ["140"] = [Genre.Poetry], ["15"] = [Genre.Poetry],
        ["17"] = [Genre.Romance], ["176"] = [Genre.Romance, Genre.Historical], ["177"] = [Genre.Romance, Genre.Fantasy],
        ["180"] = [Genre.Humor], ["181"] = [Genre.Comic], ["182"] = [Genre.Comic], ["183"] = [Genre.Comic, Genre.Humor],
        ["18"] = [Genre.Humor], ["19"] = [],
        ["2"] = [Genre.Children], ["22"] = [Genre.YoungAdult], ["224"] = [Genre.YoungAdult, Genre.Fantasy],
        ["229"] = [Genre.YoungAdult, Genre.ScienceFiction], ["26"] = [Genre.YoungAdult],
        ["3"] = [Genre.Travel], ["4"] = [Genre.Guide], ["45"] = [Genre.Cooking],
        ["5"] = [], ["52"] = [Genre.Philosophy], ["53"] = [Genre.Psychology], ["54"] = [Genre.Philosophy],
        ["55"] = [Genre.History], ["57"] = [Genre.Learning], ["58"] = [Genre.Art], ["59"] = [Genre.Art],
        ["6"] = [Genre.Science], ["63"] = [Genre.Computing], ["7"] = [Genre.Society], ["8"] = [Genre.Learning],
        ["9"] = [], ["92"] = [Genre.Philosophy], ["93"] = [Genre.Psychology], ["94"] = [Genre.History],
        ["95"] = [Genre.Art], ["96"] = [Genre.Art], ["97"] = [Genre.Society], ["98"] = [Genre.Science],
        ["921"] = [Genre.Biography, Genre.Philosophy], ["941"] = [Genre.Biography, Genre.History],
        ["951"] = [Genre.Biography, Genre.Art], ["961"] = [Genre.Biography, Genre.Art],
        ["971"] = [Genre.Biography, Genre.Society], ["981"] = [Genre.Biography, Genre.Science],
    };

    /// <summary>Subject codes of the American book trade; German publishers deliver them as well.</summary>
    private static readonly Dictionary<string, Genre[]> Bisac = new()
    {
        ["FIC"] = [Genre.Novel], ["FIC004"] = [Genre.Classic], ["FIC009"] = [Genre.Fantasy], ["FIC014"] = [Genre.Historical],
        ["FIC015"] = [Genre.Crime], ["FIC016"] = [Genre.Humor], ["FIC022"] = [Genre.Crime], ["FIC027"] = [Genre.Romance],
        ["FIC028"] = [Genre.ScienceFiction], ["FIC030"] = [Genre.Crime], ["FIC031"] = [Genre.Crime],
        ["JUV"] = [Genre.Children], ["JUV037"] = [Genre.Children, Genre.Fantasy], ["JUV053"] = [Genre.Children, Genre.ScienceFiction],
        ["JNF"] = [Genre.Children], ["YAF"] = [Genre.YoungAdult], ["YAN"] = [Genre.YoungAdult],
        ["CGN"] = [Genre.Comic], ["POE"] = [Genre.Poetry], ["DRA"] = [Genre.Poetry], ["HUM"] = [Genre.Humor],
        ["BIO"] = [Genre.Biography], ["HIS"] = [Genre.History], ["POL"] = [Genre.Society], ["BUS"] = [Genre.Society],
        ["SOC"] = [Genre.Society], ["LAW"] = [Genre.Society], ["PHI"] = [Genre.Philosophy], ["REL"] = [Genre.Philosophy],
        ["PSY"] = [Genre.Psychology], ["SCI"] = [Genre.Science], ["TEC"] = [Genre.Science], ["MAT"] = [Genre.Science],
        ["NAT"] = [Genre.Science], ["MED"] = [Genre.Science], ["COM"] = [Genre.Computing],
        ["ART"] = [Genre.Art], ["MUS"] = [Genre.Art], ["PHO"] = [Genre.Art], ["PER"] = [Genre.Art], ["ARC"] = [Genre.Art], ["DES"] = [Genre.Art],
        ["HEA"] = [Genre.Guide], ["SEL"] = [Genre.Guide], ["FAM"] = [Genre.Guide], ["CRA"] = [Genre.Guide], ["GAR"] = [Genre.Guide],
        ["HOM"] = [Genre.Guide], ["PET"] = [Genre.Guide], ["SPO"] = [Genre.Guide], ["GAM"] = [Genre.Guide],
        ["CKB"] = [Genre.Cooking], ["TRV"] = [Genre.Travel], ["EDU"] = [Genre.Learning], ["STU"] = [Genre.Learning],
        ["LAN"] = [Genre.Learning], ["FOR"] = [Genre.Learning],
    };

    /// <summary>Subject groups of the German National Library, for books that the trade has not classified.</summary>
    private static readonly Dictionary<string, Genre[]> SubjectGroups = new()
    {
        ["B"] = [Genre.Novel], ["K"] = [Genre.Children], ["S"] = [Genre.Learning],
        ["004"] = [Genre.Computing], ["005"] = [Genre.Computing], ["1"] = [Genre.Philosophy], ["15"] = [Genre.Psychology],
        ["2"] = [Genre.Philosophy], ["3"] = [Genre.Society], ["37"] = [Genre.Learning], ["5"] = [Genre.Science], ["6"] = [Genre.Science],
        ["64"] = [Genre.Guide], ["641"] = [Genre.Cooking], ["65"] = [Genre.Society], ["7"] = [Genre.Art], ["741.5"] = [Genre.Comic],
        ["79"] = [Genre.Guide], ["9"] = [Genre.History], ["91"] = [Genre.Travel], ["920"] = [Genre.Biography],
    };

    /// <summary>Beginnings of German genre names, in catalog headings and in subtitles such as "Kriminalroman".</summary>
    private static readonly (string Word, Genre Genre)[] Words =
    [
        ("krimi", Genre.Crime), ("thriller", Genre.Crime), ("psychothriller", Genre.Crime), ("horror", Genre.Crime),
        ("historische kriminal", Genre.Historical), ("historischer kriminal", Genre.Historical),
        ("historischer roman", Genre.Historical), ("historische roman", Genre.Historical),
        ("fantasy", Genre.Fantasy), ("romantasy", Genre.Fantasy), ("fantastische literatur", Genre.Fantasy),
        ("science fiction", Genre.ScienceFiction), ("science-fiction", Genre.ScienceFiction),
        ("liebesroman", Genre.Romance), ("liebesgeschichte", Genre.Romance), ("romantasy", Genre.Romance), ("new adult", Genre.Romance),
        ("humor", Genre.Humor), ("comic", Genre.Comic), ("manga", Genre.Comic), ("graphic novel", Genre.Comic),
        ("lyrik", Genre.Poetry), ("gedichte", Genre.Poetry), ("dramatik", Genre.Poetry),
        ("kinderb", Genre.Children), ("bilderb", Genre.Children), ("vorleseb", Genre.Children), ("erstlesealter", Genre.Children),
        ("jugendb", Genre.YoungAdult), ("jugendroman", Genre.YoungAdult), ("young adult", Genre.YoungAdult),
        ("autobiogra", Genre.Biography), ("biogra", Genre.Biography),
        ("hauptwerk vor 1945", Genre.Classic), ("kochbuch", Genre.Cooking), ("reiseführer", Genre.Travel),
        ("erzählende literatur", Genre.Novel), ("roman", Genre.Novel),
    ];

    private static readonly Dictionary<string, Genre> EnglishSubjects = new(StringComparer.OrdinalIgnoreCase)
    {
        ["fantasy"] = Genre.Fantasy, ["fantasy fiction"] = Genre.Fantasy,
        ["science fiction"] = Genre.ScienceFiction, ["dystopian fiction"] = Genre.ScienceFiction, ["dystopias"] = Genre.ScienceFiction,
        ["detective and mystery stories"] = Genre.Crime, ["mystery fiction"] = Genre.Crime, ["mystery and detective stories"] = Genre.Crime,
        ["mystery & detective"] = Genre.Crime, ["thriller"] = Genre.Crime, ["thrillers"] = Genre.Crime, ["suspense fiction"] = Genre.Crime,
        ["suspense"] = Genre.Crime, ["crime"] = Genre.Crime, ["crime fiction"] = Genre.Crime, ["horror"] = Genre.Crime,
        ["horror tales"] = Genre.Crime, ["horror stories"] = Genre.Crime,
        ["romance"] = Genre.Romance, ["love stories"] = Genre.Romance, ["romance fiction"] = Genre.Romance,
        ["historical"] = Genre.Historical, ["historical fiction"] = Genre.Historical,
        ["humor"] = Genre.Humor, ["humorous stories"] = Genre.Humor, ["humorous"] = Genre.Humor, ["humorous fiction"] = Genre.Humor,
        ["comics & graphic novels"] = Genre.Comic, ["graphic novels"] = Genre.Comic, ["comic books"] = Genre.Comic, ["manga"] = Genre.Comic,
        ["poetry"] = Genre.Poetry, ["drama"] = Genre.Poetry, ["classics"] = Genre.Classic, ["classic literature"] = Genre.Classic,
        ["juvenile fiction"] = Genre.Children, ["juvenile nonfiction"] = Genre.Children, ["children's fiction"] = Genre.Children,
        ["children's stories"] = Genre.Children, ["young adult fiction"] = Genre.YoungAdult, ["young adult nonfiction"] = Genre.YoungAdult,
        ["biography"] = Genre.Biography, ["biography & autobiography"] = Genre.Biography, ["autobiography"] = Genre.Biography,
        ["history"] = Genre.History, ["political science"] = Genre.Society, ["social science"] = Genre.Society, ["economics"] = Genre.Society,
        ["business & economics"] = Genre.Society, ["law"] = Genre.Society, ["philosophy"] = Genre.Philosophy, ["religion"] = Genre.Philosophy,
        ["psychology"] = Genre.Psychology, ["science"] = Genre.Science, ["mathematics"] = Genre.Science, ["nature"] = Genre.Science,
        ["medical"] = Genre.Science, ["technology & engineering"] = Genre.Science, ["computers"] = Genre.Computing,
        ["computer programming"] = Genre.Computing, ["computer science"] = Genre.Computing, ["art"] = Genre.Art, ["music"] = Genre.Art,
        ["photography"] = Genre.Art, ["self-help"] = Genre.Guide, ["health & fitness"] = Genre.Guide, ["gardening"] = Genre.Guide,
        ["cooking"] = Genre.Cooking, ["cookbooks"] = Genre.Cooking, ["travel"] = Genre.Travel, ["education"] = Genre.Learning,
        ["study aids"] = Genre.Learning, ["fiction"] = Genre.Novel,
    };

    /// <param name="keywords">Field 653, which holds the coded classifications between free keywords.</param>
    /// <param name="headings">Field 655, the form of the work.</param>
    /// <param name="subjectGroups">Fields 082 to 084.</param>
    /// <param name="subtitle">Often the only hint for older books, such as "Kriminalroman".</param>
    public static List<Genre> FromDnb(
        IEnumerable<string> keywords, IEnumerable<string> headings, IEnumerable<string> subjectGroups, string? subtitle)
    {
        // Free keywords are left out: Kafka's "Verwandlung" carries "Fantasy" and "Bildband" there
        var found = keywords.SelectMany(FromCode)
            .Concat(headings.SelectMany(FromWords))
            .Concat(FromWords(subtitle ?? ""))
            .ToList();
        if (found.Count == 0)
            found = [.. subjectGroups.SelectMany(group => Longest(SubjectGroups, group))];
        return Select(found);
    }

    /// <summary>Subjects from Open Library or categories from Google such as "Fiction, fantasy, general".</summary>
    public static List<Genre> FromSubjects(IEnumerable<string> subjects)
    {
        var found = subjects
            .SelectMany(s => s.Split([',', '/'], StringSplitOptions.TrimEntries).Append(s.Trim()))
            .Select(part => EnglishSubjects.TryGetValue(part, out var genre) ? genre : (Genre?)null)
            .OfType<Genre>()
            .ToList();
        // Subjects also say what a novel is about, "history" does not make it non-fiction
        if (found.Any(g => g == Genre.Novel || Fiction.Contains(g)))
            found.RemoveAll(g => g != Genre.Novel && !Fiction.Contains(g));
        return Select(found);
    }

    private static IEnumerable<Genre> FromCode(string keyword)
    {
        if (ProductGroupPattern().Match(keyword) is { Success: true } group)
            return Longest(ProductGroups, group.Groups[1].Value);
        if (BisacPattern().Match(keyword) is { Success: true } subject)
            return Longest(Bisac, subject.Groups[1].Value);
        return [];
    }

    private static IEnumerable<Genre> FromWords(string text) =>
        Words.Where(w => Regex.IsMatch(text, $@"(?<!\p{{L}}){Regex.Escape(w.Word)}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
            .Select(w => w.Genre);

    private static Genre[] Longest(Dictionary<string, Genre[]> table, string code)
    {
        for (var length = code.Length; length > 0; length--)
        {
            if (table.TryGetValue(code[..length], out var genres))
                return genres;
        }
        return [];
    }

    /// <summary>The most often named first; "novel" says nothing once there is something more precise.</summary>
    private static List<Genre> Select(List<Genre> found)
    {
        var distinct = found.GroupBy(g => g).OrderByDescending(g => g.Count()).Select(g => g.Key).ToList();
        if (distinct.Any(Fiction.Contains))
            distinct.Remove(Genre.Novel);
        return [.. distinct.Take(MaxFromCatalog)];
    }

    [GeneratedRegex(@"^\(VLB-WN\)[0-9]([0-9]{3})")]
    private static partial Regex ProductGroupPattern();

    [GeneratedRegex(@"^\(BISAC Subject Heading\)([A-Z]{3}[0-9]{6})")]
    private static partial Regex BisacPattern();
}
