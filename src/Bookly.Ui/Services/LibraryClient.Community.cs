using Bookly.Contracts;
using Microsoft.AspNetCore.WebUtilities;

namespace Bookly.Ui.Services;

public sealed partial class LibraryClient
{
    private const string Api = "api/library";

    public async Task<ApiResult<ProfileDto>> GetProfileAsync(CancellationToken ct = default)
    {
        var result = await SendAsync<ProfileDto>(HttpMethod.Get, $"{Api}/profile", null, ct);
        return _tour.Step?.Path == "entdecken" && result.Value is { } profile
            ? result with { Value = profile with { Location = TourSamples.Location } }
            : result;
    }

    public Task<ApiResult<ProfileDto>> UpdateProfileAsync(ProfileInput input, CancellationToken ct = default) =>
        SendAsync<ProfileDto>(HttpMethod.Put, $"{Api}/profile", input, ct);

    public Task<ApiResult<ProfileDto>> SetLocationAsync(LocationInput input, CancellationToken ct = default) =>
        SendAsync<ProfileDto>(HttpMethod.Put, $"{Api}/profile/location", input, ct);

    public Task<ApiResult<object>> ClearLocationAsync(CancellationToken ct = default) =>
        SendAsync<object>(HttpMethod.Delete, $"{Api}/profile/location", null, ct);

    public Task<ApiResult<ProfileDto>> SetWelcomeTourAsync(bool show, CancellationToken ct = default) =>
        SendAsync<ProfileDto>(HttpMethod.Put, $"{Api}/profile/welcome-tour", new WelcomeTourInput { Show = show }, ct);

    public Task<ApiResult<List<PlaceDto>>> FindPlacesAsync(string? search, CancellationToken ct = default) =>
        SendAsync<List<PlaceDto>>(HttpMethod.Get, WithQuery($"{Api}/places", ("search", search)), null, ct);

    public Task<ApiResult<VisibilityResult>> PublishAllAsync(bool isPublished, CancellationToken ct = default) =>
        SendAsync<VisibilityResult>(
            HttpMethod.Put, $"{Books}/visibility", new VisibilityInput { IsPublished = isPublished }, ct);

    public Task<ApiResult<PagedResult<SharedBookDto>>> FindNearbyAsync(NearbyQuery query, CancellationToken ct = default) =>
        SamplePage(TourSamples.Offered, _tour.Step is not null) is { } samples
            ? Task.FromResult(samples)
            : SendAsync<PagedResult<SharedBookDto>>(
            HttpMethod.Get,
            WithQuery($"{Api}/nearby", ("search", query.Search), ("radiusKm", query.RadiusKm), ("skip", query.Skip), ("take", query.Take)),
            null, ct);

    public Task<ApiResult<PagedResult<RecommendationDto>>> RecommendAsync(RecommendationQuery query, CancellationToken ct = default) =>
        SendAsync<PagedResult<RecommendationDto>>(
            HttpMethod.Get,
            WithQuery($"{Api}/recommendations", ("radiusKm", query.RadiusKm), ("skip", query.Skip), ("take", query.Take)),
            null, ct);

    public Task<ApiResult<SharedBookDto>> GetSharedAsync(int id, CancellationToken ct = default) =>
        _tour.Step is not null
            ? Task.FromResult(Sample(TourSamples.Offered.FirstOrDefault(b => b.Id == id)))
            : SendAsync<SharedBookDto>(HttpMethod.Get, $"{Api}/shared/{id}", null, ct);

    public Task<ApiResult<PagedResult<PersonDto>>> FindPeopleAsync(string? search, CancellationToken ct = default) =>
        SendAsync<PagedResult<PersonDto>>(HttpMethod.Get, WithQuery($"{Api}/people", ("search", search)), null, ct);

    public Task<ApiResult<PersonDto>> GetPersonAsync(int id, CancellationToken ct = default) =>
        SendAsync<PersonDto>(HttpMethod.Get, $"{Api}/people/{id}", null, ct);

    public Task<ApiResult<PagedResult<SharedBookDto>>> ListBooksOfPersonAsync(
        int id, SharedBookQuery query, CancellationToken ct = default) =>
        SendAsync<PagedResult<SharedBookDto>>(
            HttpMethod.Get,
            WithQuery($"{Api}/people/{id}/books", ("search", query.Search), ("skip", query.Skip), ("take", query.Take)),
            null, ct);

    public Task<ApiResult<List<PersonDto>>> ListFriendsAsync(CancellationToken ct = default) =>
        SendAsync<List<PersonDto>>(HttpMethod.Get, $"{Api}/friends", null, ct);

    public Task<ApiResult<PersonDto>> AddFriendAsync(int id, CancellationToken ct = default) =>
        SendAsync<PersonDto>(HttpMethod.Put, $"{Api}/friends/{id}", null, ct);

    public Task<ApiResult<object>> RemoveFriendAsync(int id, CancellationToken ct = default) =>
        SendAsync<object>(HttpMethod.Delete, $"{Api}/friends/{id}", null, ct);

    public Task<ApiResult<List<BlockedPersonDto>>> ListBlocksAsync(CancellationToken ct = default) =>
        SendAsync<List<BlockedPersonDto>>(HttpMethod.Get, $"{Api}/blocks", null, ct);

    public Task<ApiResult<BlockedPersonDto>> AddBlockAsync(int id, CancellationToken ct = default) =>
        SendAsync<BlockedPersonDto>(HttpMethod.Put, $"{Api}/blocks/{id}", null, ct);

    public Task<ApiResult<object>> RemoveBlockAsync(int id, CancellationToken ct = default) =>
        SendAsync<object>(HttpMethod.Delete, $"{Api}/blocks/{id}", null, ct);

    public Task<ApiResult<List<ConversationDto>>> ListChatsAsync(CancellationToken ct = default) =>
        SendAsync<List<ConversationDto>>(HttpMethod.Get, $"{Api}/chats", null, ct);

    public Task<ApiResult<PagedResult<MessageDto>>> ReadChatAsync(int personId, int skip, int take, CancellationToken ct = default) =>
        SendAsync<PagedResult<MessageDto>>(
            HttpMethod.Get, WithQuery($"{Api}/chats/{personId}", ("skip", skip), ("take", take)), null, ct);

    public Task<ApiResult<MessageDto>> SendMessageAsync(int personId, string? text, CancellationToken ct = default) =>
        SendAsync<MessageDto>(HttpMethod.Post, $"{Api}/chats/{personId}", new MessageInput { Text = text }, ct);

    public Task<ApiResult<MarkedAsRead>> MarkChatAsReadAsync(int personId, CancellationToken ct = default) =>
        SendAsync<MarkedAsRead>(HttpMethod.Put, $"{Api}/chats/{personId}/read", null, ct);

    public Task<ApiResult<ReportReceipt>> ReportPersonAsync(int id, ReportInput input, CancellationToken ct = default) =>
        SendAsync<ReportReceipt>(HttpMethod.Post, $"{Api}/people/{id}/report", input, ct);

    public Task<ApiResult<object>> DeleteAccountAsync(CancellationToken ct = default) =>
        SendAsync<object>(HttpMethod.Delete, $"{Api}/account", null, ct);

    public Task<ApiResult<List<ReportDto>>> ListReportsAsync(CancellationToken ct = default) =>
        SendAsync<List<ReportDto>>(HttpMethod.Get, $"{Api}/reports", null, ct);

    public Task<ApiResult<object>> CloseReportAsync(int id, CancellationToken ct = default) =>
        SendAsync<object>(HttpMethod.Delete, $"{Api}/reports/{id}", null, ct);

    public Task<ApiResult<List<SuspendedPersonDto>>> ListSuspendedAsync(CancellationToken ct = default) =>
        SendAsync<List<SuspendedPersonDto>>(HttpMethod.Get, $"{Api}/suspensions", null, ct);

    public Task<ApiResult<SuspendedPersonDto>> SuspendAsync(int id, CancellationToken ct = default) =>
        SendAsync<SuspendedPersonDto>(HttpMethod.Put, $"{Api}/suspensions/{id}", null, ct);

    public Task<ApiResult<object>> ReinstateAsync(int id, CancellationToken ct = default) =>
        SendAsync<object>(HttpMethod.Delete, $"{Api}/suspensions/{id}", null, ct);

    private static bool IsAboutPeople(string url) =>
        new[] { "people", "friends", "blocks", "chats", "suspensions" }.Any(part => url.StartsWith($"{Api}/{part}/", StringComparison.Ordinal));

    private static string WithQuery(string url, params (string Name, object? Value)[] parameters) =>
        QueryHelpers.AddQueryString(url, parameters
            .Where(p => !string.IsNullOrWhiteSpace(p.Value?.ToString()))
            .Select(p => KeyValuePair.Create(p.Name, p.Value?.ToString())));
}
