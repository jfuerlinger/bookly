using Bookly.Contracts;
using Bookly.Core.Tests.Fixtures;
using Bookly.Core.Services;
using Bookly.Core.UseCases;

namespace Bookly.Core.Tests.UseCases;

public class ExportImportUseCaseTests : LibraryTestBase
{
    private async Task<ImportResult> ImportAsync(LibraryExport export)
    {
        var result = await new ImportLibraryUseCase(Books, Authors, Db, new LibraryLimit(Db, User), Time)
            .ExecuteAsync(export, TestContext.Current.CancellationToken);
        Assert.Equal(UseCaseOutcome.Success, result.Outcome);
        return result.Value!;
    }

    private Task<LibraryExport> ExportAsync() =>
        new ExportLibraryUseCase(Books, Time).ExecuteAsync(TestContext.Current.CancellationToken);

    [Fact]
    public async Task ExportedLibrary_CanBeRestored()
    {
        await AddAsync(new()
        {
            Title = "Momo", Isbn = TestData.ValidIsbn13, Authors = ["Michael Ende"], Status = ReadingStatus.Finished,
            FinishedOn = new(2025, 3, 1), Rating = 5, Notes = "Lieblingsbuch", LentTo = "Anna",
        });
        await AddAsync(new() { Title = "Ohne ISBN", Authors = ["Oma"] });
        var export = await ExportAsync();

        Db.Books.RemoveRange(Db.Books);
        await Db.SaveChangesAsync(TestContext.Current.CancellationToken);
        Assert.Equal(new ImportResult(2, 0, 0), await ImportAsync(export));

        var restored = await ExportAsync();
        foreach (var (before, after) in export.Books.Zip(restored.Books))
            Assert.Equivalent(before with { Id = after.Id, UpdatedAtUtc = after.UpdatedAtUtc }, after);
    }

    [Fact]
    public async Task ImportingTwice_AddsNothing()
    {
        await AddAsync(new() { Title = "Momo", Isbn = TestData.ValidIsbn13 });
        await AddAsync(new() { Title = "Ohne ISBN", Authors = ["Oma"] });

        Assert.Equal(new ImportResult(0, 2, 0), await ImportAsync(await ExportAsync()));
    }

    [Fact]
    public async Task InvalidBooks_AreCountedAndSkipped()
    {
        await AddAsync(new() { Title = "Momo", Isbn = TestData.ValidIsbn13 });
        var momo = (await ExportAsync()).Books[0];

        var result = await ImportAsync(new LibraryExport
        {
            Books =
            [
                momo with { Title = "" },
                momo with { NormalizedIsbn = "123" },
                momo with { NormalizedIsbn = TestData.AnotherValidIsbn13, CoverMediumUrl = "javascript:alert(1)" },
            ],
        });

        Assert.Equal(new ImportResult(1, 0, 2), result);
        Assert.All(Db.Books, b => Assert.Null(b.CoverMediumUrl));
    }

    [Fact]
    public async Task UnknownVersion_IsRejected()
    {
        var result = await new ImportLibraryUseCase(Books, Authors, Db, new LibraryLimit(Db, User), Time)
            .ExecuteAsync(new LibraryExport { Version = 99 }, TestContext.Current.CancellationToken);

        Assert.Equal(UseCaseOutcome.Invalid, result.Outcome);
    }
}
