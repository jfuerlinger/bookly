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

        // Order = priority
        services.AddTransient<IBookMetadataProvider>(sp => sp.GetRequiredService<DnbProvider>());
        services.AddTransient<IBookMetadataProvider>(sp => sp.GetRequiredService<OpenLibraryProvider>());
        services.AddTransient<IBookMetadataProvider>(sp => sp.GetRequiredService<GoogleBooksProvider>());
        services.AddScoped<BookLookupOrchestrator>();

        // Cover sources for books whose catalog entry has none, order = priority
        services.AddHttpClient<GoogleBooksCoverFinder>(client => client.Timeout = ProviderTimeout);
        services.AddTransient<ICoverFinder>(sp => sp.GetRequiredService<GoogleBooksCoverFinder>());
        services.AddScoped<CoverLookup>();
        services.AddHttpClient<ICoverDownloader, CoverDownloader>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(15);
            client.MaxResponseContentBufferSize = CoverDownloader.MaxBytes;
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Bookly/2.0");
        });
        services.AddScoped<IIsbnMetadataService, IsbnMetadataService>();

        services.AddScoped<IBookRepository, BookRepository>();
        services.AddScoped<IAuthorRepository, AuthorRepository>();

        services.AddScoped<IAddBookUseCase, AddBookUseCase>();
        services.AddScoped<IAddBookManuallyUseCase, AddBookManuallyUseCase>();
        services.AddScoped<IListBooksUseCase, ListBooksUseCase>();
        services.AddScoped<IGetBookUseCase, GetBookUseCase>();
        services.AddScoped<IUpdateBookUseCase, UpdateBookUseCase>();
        services.AddScoped<IDeleteBookUseCase, DeleteBookUseCase>();
        services.AddScoped<IGetLibraryStatsUseCase, GetLibraryStatsUseCase>();
        services.AddScoped<IExportLibraryUseCase, ExportLibraryUseCase>();
        services.AddScoped<IImportLibraryUseCase, ImportLibraryUseCase>();
        services.AddScoped<IListAuthorsUseCase, ListAuthorsUseCase>();
        services.AddScoped<IGetAuthorUseCase, GetAuthorUseCase>();
        services.AddScoped<IAddAuthorUseCase, AddAuthorUseCase>();
        services.AddScoped<IUpdateAuthorUseCase, UpdateAuthorUseCase>();
        services.AddScoped<IDeleteAuthorUseCase, DeleteAuthorUseCase>();
        services.AddScoped<ILoadCoverUseCase, LoadCoverUseCase>();
        services.AddScoped<IFillMissingCoversUseCase, FillMissingCoversUseCase>();

        return services;
    }
}
