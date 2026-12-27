using System.Net;
using Bookly.Ui.Security;
using Microsoft.AspNetCore.Diagnostics;

namespace Bookly.Ui.Services;

/// <summary>
/// Passes calls of the iOS app on to the internal API. The API itself stays unreachable from outside;
/// the login is the same as for the pages (fallback policy).
/// </summary>
/// <remarks>
/// Other websites cannot misuse a browser's login here: the API only accepts JSON bodies,
/// which browsers do not send to foreign origins without a CORS permission that nobody grants.
/// </remarks>
internal static class LibraryGateway
{
    public const string HttpClientName = nameof(LibraryGateway);

    private static readonly string[] Methods =
        [HttpMethods.Get, HttpMethods.Post, HttpMethods.Put, HttpMethods.Delete];

    public static void MapLibraryGateway(this IEndpointRouteBuilder routes) =>
        routes.MapMethods("/api/library/{**path}", Methods, ForwardAsync);

    private static async Task ForwardAsync(
        HttpContext context, IHttpClientFactory clients, Visitor visitor, ILoggerFactory loggers)
    {
        // Without this the app would get the HTML error page of the UI
        context.Features.Get<IStatusCodePagesFeature>()?.Enabled = false;

        var source = context.Request;
        using var request = new HttpRequestMessage(
            HttpMethod.Parse(source.Method), $"{source.Path.ToUriComponent().TrimStart('/')}{source.QueryString}");

        if (HttpMethods.IsPost(source.Method) || HttpMethods.IsPut(source.Method))
        {
            request.Content = new StreamContent(source.Body);
            if (source.ContentType is not null)
                request.Content.Headers.TryAddWithoutValidation("Content-Type", source.ContentType);
        }

        var response = context.Response;
        response.Headers.CacheControl = "no-store";
        try
        {
            var client = clients.CreateClient(HttpClientName);
            visitor.AddTo(client);
            using var answer = await client.SendAsync(
                request, HttpCompletionOption.ResponseHeadersRead, context.RequestAborted);

            // A rejected key is a configuration error of the server, not a missing login of the app
            if (answer.StatusCode == HttpStatusCode.Unauthorized)
                throw new HttpRequestException("The API rejected the internal key.");

            response.StatusCode = (int)answer.StatusCode;
            response.ContentType = answer.Content.Headers.ContentType?.ToString();
            await answer.Content.CopyToAsync(response.Body, context.RequestAborted);
        }
        catch (Exception ex) when (
            !context.RequestAborted.IsCancellationRequested && !response.HasStarted
            && ex is HttpRequestException or Polly.ExecutionRejectedException or OperationCanceledException)
        {
            loggers.CreateLogger(typeof(LibraryGateway)).LogError(ex, "Forwarding {Method} {Path} failed", source.Method, source.Path);
            await Results.Problem(
                    detail: "Die Bibliothek ist gerade nicht erreichbar. Bitte gleich noch einmal versuchen.",
                    statusCode: StatusCodes.Status502BadGateway)
                .ExecuteAsync(context);
        }
    }
}
