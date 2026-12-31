using System.Reflection;
using Bookly.Contracts;
using Bookly.Core.Data;
using Bookly.Core.Entities;

namespace Bookly.Api.Demo;

/// <summary>What a visitor finds in the demo: a library, three other people, a chat and a friend request.</summary>
internal static class DemoSamples
{
    /// <summary>The reserved ending "invalid" can never belong to anybody.</summary>
    public const string Email = "demo@bookly.invalid";

    /// <summary>
    /// Far away from the numbers of real users. Should a demo ever reach the real database by mistake,
    /// it would find nothing there instead of the library of whoever has the same number.
    /// </summary>
    public const int FirstUserId = 2_000_000_000;

    private const int Me = FirstUserId;
    private const int Anna = FirstUserId + 1;
    private const int Karl = FirstUserId + 2;
    private const int Lisbeth = FirstUserId + 3;

    /// <summary>The covers are in the public domain, see wwwroot/tour/README.md of the UI.</summary>
    private static readonly Dictionary<string, (string Title, string Author, int Pages, Genre[] Genres)> Works = new()
    {
        ["alice"] = ("Alice im Wunderland", "Lewis Carroll", 138, [Genre.Children, Genre.Fantasy]),
        ["oz"] = ("Der Zauberer von Oz", "L. Frank Baum", 208, [Genre.Children, Genre.Fantasy]),
        ["geheimer-garten"] = ("Der geheime Garten", "Frances Hodgson Burnett", 320, [Genre.Children]),
        ["dschungelbuch"] = ("Das Dschungelbuch", "Rudyard Kipling", 240, [Genre.Children]),
        ["peter-pan"] = ("Peter Pan", "J. M. Barrie", 224, [Genre.Children, Genre.Fantasy]),
        ["sherlock-holmes"] = ("Die Abenteuer des Sherlock Holmes", "Arthur Conan Doyle", 352, [Genre.Crime, Genre.Classic]),
        ["zeichen-der-vier"] = ("Das Zeichen der Vier", "Arthur Conan Doyle", 176, [Genre.Crime, Genre.Classic]),
    };

    private static readonly Dictionary<string, byte[]> Covers = Works.Keys.ToDictionary(work => work, ReadCover);

    public static void AddTo(BooklyDbContext db, DateTime now)
    {
        var today = DateOnly.FromDateTime(now);
        db.Users.AddRange(
            Person(Me, "Maria", "Linz", 48.31, 14.29),
            Person(Anna, "Anna", "Leonding", 48.28, 14.25),
            Person(Karl, "Karl", "Traun", 48.22, 14.24),
            Person(Lisbeth, "Lisbeth", "Wels", 48.16, 14.03));

        // Written in this order, so the last one is the newest
        var order = 0;
        var authors = new Dictionary<(int Owner, string Name), Author>();
        AddWithCover(Me, "peter-pan", b => b.Status = ReadingStatus.Wishlist);
        AddWithCover(Me, "geheimer-garten", b => Finish(b, daysAgo: 95, rating: null));
        var kafka = AddBook(Me, "Die Verwandlung", "Franz Kafka", 80, b => Finish(b, daysAgo: 60, rating: 5));
        kafka.Genres = [Genre.Classic];
        (kafka.NormalizedIsbn, kafka.Isbn13, kafka.Publisher) = ("9783150099001", "9783150099001", "Reclam");
        AddWithCover(Me, "dschungelbuch", b => b.Status = ReadingStatus.Unread);
        AddWithCover(Me, "oz", b =>
        {
            Finish(b, daysAgo: 35, rating: 4);
            (b.LentTo, b.LentOn) = ("Anna", today.AddDays(-9));
        });
        AddWithCover(Me, "sherlock-holmes", b => (b.Status, b.StartedOn, b.IsPublished) = (ReadingStatus.Reading, today.AddDays(-5), true));
        AddWithCover(Me, "alice", b =>
        {
            Finish(b, daysAgo: 10, rating: 5);
            b.IsPublished = true;
            b.Notes = "Die Teegesellschaft ist die beste Stelle.";
            b.Description = "Alice folgt einem weißen Kaninchen in seinen Bau und landet in einer Welt, in der nichts so ist, wie es sein sollte.";
        });

        foreach (var (owner, work) in new[]
                 {
                     (Anna, "peter-pan"), (Anna, "zeichen-der-vier"), (Karl, "dschungelbuch"), (Karl, "geheimer-garten"), (Lisbeth, "oz"),
                 })
            AddWithCover(owner, work, b => b.IsPublished = true);

        db.Friendships.AddRange(
            new Friendship { LowerId = Me, HigherId = Anna, RequestedById = Anna, RequestedAtUtc = now.AddDays(-30), AcceptedAtUtc = now.AddDays(-29) },
            new Friendship { LowerId = Me, HigherId = Karl, RequestedById = Karl, RequestedAtUtc = now.AddHours(-3) });

        AddMessage(Me, Anna, "Hallo Anna, magst du den Zauberer von Oz noch haben?", now.AddDays(-10), isRead: true);
        AddMessage(Anna, Me, "Ja, sehr gerne! Ich hole ihn morgen ab.", now.AddDays(-10).AddMinutes(12), isRead: true);
        AddMessage(Anna, Me, "Bin fast durch. Möchtest du dafür Peter Pan ausborgen?", now.AddHours(-2), isRead: false);

        User Person(int id, string name, string place, double latitude, double longitude) => new()
        {
            Id = id,
            Email = id == Me ? Email : $"{name.ToLowerInvariant()}@bookly.invalid",
            Name = name,
            NameKey = name.ToUpperInvariant(),
            Place = place,
            Latitude = latitude,
            Longitude = longitude,
            ShowWelcomeTour = false,
            CreatedAtUtc = now.AddDays(-100),
        };

        void Finish(Book book, int daysAgo, int? rating) => (book.Status, book.StartedOn, book.FinishedOn, book.Rating) =
            (ReadingStatus.Finished, today.AddDays(-daysAgo - 7), today.AddDays(-daysAgo), rating);

        void AddMessage(int from, int to, string text, DateTime sentAt, bool isRead) => db.Messages.Add(new Message
        {
            SenderId = from, RecipientId = to, Text = text, SentAtUtc = sentAt, ReadAtUtc = isRead ? sentAt.AddMinutes(5) : null,
        });

        Book AddBook(int owner, string title, string author, int pages, Action<Book> change)
        {
            if (!authors.TryGetValue((owner, author), out var writer))
                authors[(owner, author)] = writer = new Author { OwnerId = owner, Name = author };
            var added = now.AddDays(-90).AddDays(order++);
            var book = new Book
            {
                OwnerId = owner,
                Title = title,
                PageCount = pages,
                Language = "de",
                MetadataSource = "manual",
                CreatedAtUtc = added,
                UpdatedAtUtc = added,
                BookAuthors = [new BookAuthor { Author = writer }],
            };
            change(book);
            db.Books.Add(book);
            return book;
        }

        void AddWithCover(int owner, string work, Action<Book> change)
        {
            var (title, author, pages, genres) = Works[work];
            var book = AddBook(owner, title, author, pages, change);
            book.Genres = [.. genres];
            // Never loaded, because the picture is already there
            book.CoverLargeUrl = $"https://bookly.invalid/{work}.jpg";
            db.SaveChanges();
            db.CoverImages.Add(new BookCoverImage
            {
                BookId = book.Id, SourceUrl = book.CoverLargeUrl, ContentType = "image/jpeg", Content = Covers[work],
            });
        }
    }

    private static byte[] ReadCover(string work)
    {
        using var file = Assembly.GetExecutingAssembly().GetManifestResourceStream($"{work}.jpg")
            ?? throw new InvalidOperationException($"The cover {work}.jpg is missing.");
        using var content = new MemoryStream();
        file.CopyTo(content);
        return content.ToArray();
    }
}
