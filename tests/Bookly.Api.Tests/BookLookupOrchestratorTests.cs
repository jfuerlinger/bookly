using Bookly.Core.Models;
using Bookly.Core.Services;
using Microsoft.Extensions.Logging.Abstractions;

namespace Bookly.Api.Tests;

public class BookLookupOrchestratorTests
{
    [Fact]
    public async Task LookupAsync_PrimarySucceeds_ReturnsPrimaryResult()
    {
        var primary = new FakeProvider("Primary", new BookMetadata
        {
            Title = "From Primary",
            Authors = ["Author"],
            Description = "Text",
            PageCount = 100,
            CoverMediumUrl = "https://example.com/m.jpg",
            Source = "Primary"
        });
        var secondary = new FakeProvider("Secondary", new BookMetadata
        {
            Title = "From Secondary",
            Source = "Secondary"
        });

        var orchestrator = new BookLookupOrchestrator(
            [primary, secondary],
            NullLogger<BookLookupOrchestrator>.Instance);

        var result = await orchestrator.LookupAsync("1234567890");

        Assert.NotNull(result);
        Assert.Equal("From Primary", result.Title);
        Assert.False(secondary.WasCalled);
    }

    [Fact]
    public async Task LookupAsync_IncompletePrimary_IsFilledFromSecondary()
    {
        var primary = new FakeProvider("Primary", new BookMetadata { Title = "Primary", PageCount = 100, Source = "Primary" });
        var secondary = new FakeProvider("Secondary", new BookMetadata
        {
            Title = "Secondary",
            PageCount = 200,
            Description = "Text",
            CoverMediumUrl = "https://example.com/m.jpg",
            Source = "Secondary"
        });

        var result = await new BookLookupOrchestrator([primary, secondary], NullLogger<BookLookupOrchestrator>.Instance)
            .LookupAsync("1234567890", TestContext.Current.CancellationToken);

        Assert.NotNull(result);
        Assert.Equal("Primary", result.Title);
        Assert.Equal(100, result.PageCount);
        Assert.Equal("Text", result.Description);
        Assert.Equal("https://example.com/m.jpg", result.CoverMediumUrl);
        Assert.Equal("Primary", result.Source);
    }

    [Fact]
    public async Task LookupAsync_PrimaryReturnsNull_FallsBackToSecondary()
    {
        var primary = new FakeProvider("Primary", null);
        var secondary = new FakeProvider("Secondary", new BookMetadata
        {
            Title = "From Secondary",
            Source = "Secondary"
        });

        var orchestrator = new BookLookupOrchestrator(
            [primary, secondary],
            NullLogger<BookLookupOrchestrator>.Instance);

        var result = await orchestrator.LookupAsync("1234567890");

        Assert.NotNull(result);
        Assert.Equal("From Secondary", result.Title);
        Assert.True(primary.WasCalled);
        Assert.True(secondary.WasCalled);
    }

    [Fact]
    public async Task LookupAsync_PrimaryThrows_FallsBackToSecondary()
    {
        var primary = new ThrowingProvider("Primary");
        var secondary = new FakeProvider("Secondary", new BookMetadata
        {
            Title = "Fallback",
            Source = "Secondary"
        });

        var orchestrator = new BookLookupOrchestrator(
            [primary, secondary],
            NullLogger<BookLookupOrchestrator>.Instance);

        var result = await orchestrator.LookupAsync("1234567890");

        Assert.NotNull(result);
        Assert.Equal("Fallback", result.Title);
    }

    [Fact]
    public async Task LookupAsync_AllProvidersFail_ReturnsNull()
    {
        var primary = new ThrowingProvider("Primary");
        var secondary = new FakeProvider("Secondary", null);

        var orchestrator = new BookLookupOrchestrator(
            [primary, secondary],
            NullLogger<BookLookupOrchestrator>.Instance);

        var result = await orchestrator.LookupAsync("1234567890");

        Assert.Null(result);
    }

    [Theory]
    [InlineData(true, "Second")]
    [InlineData(false, "First")]
    public async Task LookupAsync_ProviderThatKnowsTheIsbnBest_GoesFirst(bool knowsBest, string expected)
    {
        var first = new FakeProvider("First", new BookMetadata { Title = "First", Source = "First" });
        var second = new FakeProvider("Second", new BookMetadata { Title = "Second", Source = "Second" }, knowsBest);

        var result = await new BookLookupOrchestrator([first, second], NullLogger<BookLookupOrchestrator>.Instance)
            .LookupAsync("9783161484100", TestContext.Current.CancellationToken);

        Assert.Equal(expected, result?.Title);
    }

    private sealed class FakeProvider(string name, BookMetadata? result, bool knowsBest = false) : IBookMetadataProvider
    {
        public string SourceName => name;
        public bool KnowsBest(string isbn) => knowsBest;
        public bool WasCalled { get; private set; }

        public Task<BookMetadata?> LookupAsync(string isbn, CancellationToken cancellationToken = default)
        {
            WasCalled = true;
            return Task.FromResult(result);
        }
    }

    private sealed class ThrowingProvider(string name) : IBookMetadataProvider
    {
        public string SourceName => name;
        public Task<BookMetadata?> LookupAsync(string isbn, CancellationToken cancellationToken = default)
            => throw new HttpRequestException("Simulated failure");
    }
}
