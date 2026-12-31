using System.Net;
using Bookly.Contracts;

namespace Bookly.Ui.Services;

/// <summary>During the welcome tour the pages show sample books instead of what the API answers.</summary>
public sealed partial class LibraryClient
{
    private static ApiResult<PagedResult<T>>? SamplePage<T>(IReadOnlyList<T> items, bool isTour) =>
        isTour ? Sample(new PagedResult<T>(items, items.Count)) : null;

    private static ApiResult<T> Sample<T>(T? value) => value is null
        ? new() { StatusCode = HttpStatusCode.NotFound, Error = "Dieses Buch gibt es nicht (mehr)." }
        : new() { StatusCode = HttpStatusCode.OK, Value = value };
}
