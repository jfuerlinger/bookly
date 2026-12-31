using System.Text.Json.Serialization;

namespace Bookly.Contracts;

/// <summary>Bewusst wenige, damit sich Bücher aus verschiedenen Katalogen vergleichen lassen.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<Genre>))]
public enum Genre
{
    Novel,
    Classic,
    Crime,
    Fantasy,
    ScienceFiction,
    Historical,
    Romance,
    Humor,
    Comic,
    Poetry,
    Children,
    YoungAdult,
    Biography,
    History,
    Society,
    Philosophy,
    Psychology,
    Science,
    Computing,
    Art,
    Guide,
    Cooking,
    Travel,
    Learning,
}

public static class Genres
{
    public const int MaxPerBook = 5;

    public static string Label(this Genre genre) => genre switch
    {
        Genre.Novel => "Romane & Erzählungen",
        Genre.Classic => "Klassiker",
        Genre.Crime => "Krimi & Thriller",
        Genre.Fantasy => "Fantasy",
        Genre.ScienceFiction => "Science-Fiction",
        Genre.Historical => "Historische Romane",
        Genre.Romance => "Liebesromane",
        Genre.Humor => "Humor",
        Genre.Comic => "Comics & Manga",
        Genre.Poetry => "Lyrik & Theater",
        Genre.Children => "Kinderbücher",
        Genre.YoungAdult => "Jugendbücher",
        Genre.Biography => "Biografien",
        Genre.History => "Geschichte",
        Genre.Society => "Politik & Wirtschaft",
        Genre.Philosophy => "Philosophie & Religion",
        Genre.Psychology => "Psychologie",
        Genre.Science => "Natur & Technik",
        Genre.Computing => "Computer & Internet",
        Genre.Art => "Kunst & Musik",
        Genre.Guide => "Ratgeber",
        Genre.Cooking => "Kochen & Backen",
        Genre.Travel => "Reisen",
        Genre.Learning => "Schule & Lernen",
        _ => genre.ToString(),
    };
}
