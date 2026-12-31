using System.Net;
using Bookly.Core.Services;
using Bookly.Core.UseCases;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Bookly.Core;

public static class BooklyCoreServiceCollectionExtensions
{
    private static readonly TimeSpan ProviderTimeout = TimeSpan.FromSeconds(8);

    /// <summary>Registers everything except the DbContext, which each host configures itself.</summary>
    public static IServiceCollection AddBooklyCore(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);

        services.AddHttpClient<OpenLibraryProvider>(client =>
        {
            client.Timeout = ProviderTimeout;
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Bookly/2.0");
        });
        services.AddHttpClient<DnbProvider>(client => client.Timeout = ProviderTimeout);
        services.AddHttpClient<GoogleBooksProvider>(client => client.Timeout = ProviderTimeout);
        services.AddSingleton<AmazonAccess>();
        services.AddHttpClient<AmazonProvider>(client =>
        {
            client.Timeout = ProviderTimeout;
            client.MaxResponseContentBufferSize = 8 * 1024 * 1024;
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Bookly/2.0");
            client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("de-DE,de;q=0.9");
        })
            // Amazon compresses its pages even if nobody asks for it.
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AutomaticDecompression = DecompressionMethods.All })
            // Without the host's automatic retries: after a block Amazon must not be asked again.
            .ConfigureAdditionalHttpMessageHandlers((handlers, _) => handlers.Clear());

        services.AddHttpClient<IAmazonBookFinder, AmazonBookFinder>(client =>
        {
            client.Timeout = ProviderTimeout;
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Bookly/2.0");
        })
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false })
            .ConfigureAdditionalHttpMessageHandlers((handlers, _) => handlers.Clear());

        // Order = priority, only for ISBNs of German-language publishers the DNB goes first
        services.AddTransient<IBookMetadataProvider>(sp => sp.GetRequiredService<OpenLibraryProvider>());
        services.AddTransient<IBookMetadataProvider>(sp => sp.GetRequiredService<DnbProvider>());
        services.AddTransient<IBookMetadataProvider>(sp => sp.GetRequiredService<GoogleBooksProvider>());
        services.AddTransient<IBookMetadataProvider>(sp => sp.GetRequiredService<AmazonProvider>());
        services.AddScoped<BookLookupOrchestrator>();
        services.AddScoped<GenreLookup>();

        // Cover sources for books whose catalog entry has none, order = priority.
        // Amazon first: Google's images are often only 128 pixels wide.
        services.AddHttpClient<AmazonCoverFinder>(client =>
        {
            client.Timeout = ProviderTimeout;
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Bookly/2.0");
        })
            .ConfigureAdditionalHttpMessageHandlers((handlers, _) => handlers.Clear());
        services.AddHttpClient<GoogleBooksCoverFinder>(client => client.Timeout = ProviderTimeout);
        services.AddTransient<ICoverFinder>(sp => sp.GetRequiredService<AmazonCoverFinder>());
        services.AddTransient<ICoverFinder>(sp => sp.GetRequiredService<GoogleBooksCoverFinder>());
        services.AddScoped<CoverLookup>();
        services.AddHttpClient<ICoverDownloader, CoverDownloader>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(15);
            client.MaxResponseContentBufferSize = CoverDownloader.MaxBytes;
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Bookly/2.0");
        });
        services.AddScoped<IIsbnMetadataService, IsbnMetadataService>();

        services.AddScoped<CurrentUser>();
        services.AddScoped<Community>();
        services.AddScoped<LibraryLimit>();
        services.AddHttpClient<IPlaceFinder, OpenMeteoPlaceFinder>(client =>
        {
            client.Timeout = ProviderTimeout;
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Bookly/2.0");
        });
        services.AddScoped<IBookRepository, BookRepository>();
        services.AddScoped<IAuthorRepository, AuthorRepository>();

        services.AddScoped<IAddBookUseCase, AddBookUseCase>();
        services.AddScoped<IAddBookFromAmazonUseCase, AddBookFromAmazonUseCase>();
        services.AddScoped<IAddBookManuallyUseCase, AddBookManuallyUseCase>();
        services.AddScoped<IListBooksUseCase, ListBooksUseCase>();
        services.AddScoped<IGetBookUseCase, GetBookUseCase>();
        services.AddScoped<IUpdateBookUseCase, UpdateBookUseCase>();
        services.AddScoped<IRateBookUseCase, RateBookUseCase>();
        services.AddScoped<IGetTasteUseCase, GetTasteUseCase>();
        services.AddScoped<IRecommendBooksUseCase, RecommendBooksUseCase>();
        services.AddScoped<IFillMissingGenresUseCase, FillMissingGenresUseCase>();
        services.AddScoped<IDeleteBookUseCase, DeleteBookUseCase>();
        services.AddScoped<IGetLibraryStatsUseCase, GetLibraryStatsUseCase>();
        services.AddScoped<IExportLibraryUseCase, ExportLibraryUseCase>();
        services.AddScoped<IImportLibraryUseCase, ImportLibraryUseCase>();
        services.AddScoped<IListAuthorsUseCase, ListAuthorsUseCase>();
        services.AddScoped<IGetAuthorUseCase, GetAuthorUseCase>();
        services.AddScoped<IAddAuthorUseCase, AddAuthorUseCase>();
        services.AddScoped<IUpdateAuthorUseCase, UpdateAuthorUseCase>();
        services.AddScoped<IDeleteAuthorUseCase, DeleteAuthorUseCase>();
        services.AddScoped<IProfileUseCase, ProfileUseCase>();
        services.AddScoped<ISharedBooksUseCase, SharedBooksUseCase>();
        services.AddScoped<IPeopleUseCase, PeopleUseCase>();
        services.AddScoped<IFriendsUseCase, FriendsUseCase>();
        services.AddScoped<IBlocksUseCase, BlocksUseCase>();
        services.AddScoped<IChatUseCase, ChatUseCase>();
        services.AddScoped<IReportPersonUseCase, ReportPersonUseCase>();
        services.AddScoped<IModerationUseCase, ModerationUseCase>();
        services.AddScoped<IDeleteAccountUseCase, DeleteAccountUseCase>();
        services.AddScoped<ISignInUseCase, SignInUseCase>();
        services.AddScoped<IAssignFirstOwnerUseCase, AssignFirstOwnerUseCase>();
        services.AddScoped<IGetCoverUseCase, GetCoverUseCase>();
        services.AddScoped<ILoadCoverUseCase, LoadCoverUseCase>();
        services.AddScoped<IFillMissingCoversUseCase, FillMissingCoversUseCase>();

        return services;
    }
}
