using Bookly.Api.Security;
using Bookly.Contracts;
using Bookly.Core.UseCases;
using static Bookly.Api.Endpoints.UseCaseResults;

namespace Bookly.Api.Endpoints;

/// <summary>
/// Everything between users. Calls without a body that change something are PUT or DELETE, never POST:
/// a foreign website could make a browser send a POST along with the login.
/// </summary>
public static class CommunityEndpoints
{
    public static void MapCommunityEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/library").WithTags("Community");
        MapProfile(group);
        MapSharedBooks(group);
        MapPeople(group);
        MapChat(group);
    }

    private static void MapProfile(RouteGroupBuilder group)
    {
        group.MapGet("/profile", (IProfileUseCase profile, CancellationToken ct) => profile.GetAsync(ct))
            .WithName("GetProfile")
            .WithSummary("Eigenes Profil mit Anzahl ungelesener Nachrichten und offener Anfragen");

        group.MapPut("/profile", async (ProfileInput input, IProfileUseCase profile, CancellationToken ct) =>
                ToResult(await profile.UpdateAsync(input, ct)))
            .WithName("UpdateProfile")
            .Produces<ProfileDto>()
            .WithSummary("Name ändern, ohne Namen ist man für andere unsichtbar");

        group.MapPut("/profile/location", async (LocationInput input, IProfileUseCase profile, CancellationToken ct) =>
                ToResult(await profile.SetLocationAsync(input, ct)))
            .WithName("SetLocation")
            .Produces<ProfileDto>()
            .WithSummary("Eigenen Standort festlegen, gespeichert wird er auf etwa einen Kilometer gerundet");

        group.MapDelete("/profile/location", async (IProfileUseCase profile, CancellationToken ct) =>
            {
                await profile.ClearLocationAsync(ct);
                return TypedResults.NoContent();
            })
            .WithName("ClearLocation")
            .WithSummary("Eigenen Standort löschen");

        group.MapPut("/profile/welcome-tour", async (WelcomeTourInput input, IProfileUseCase profile, CancellationToken ct) =>
                input.Show is { } show
                    ? Results.Ok(await profile.SetWelcomeTourAsync(show, ct))
                    : Results.ValidationProblem(new Dictionary<string, string[]>
                    {
                        ["show"] = ["Bitte angeben, ob die Willkommenstour gezeigt werden soll."],
                    }))
            .WithName("SetWelcomeTour")
            .Produces<ProfileDto>()
            .ProducesValidationProblem()
            .WithSummary("Festlegen, ob die Website beim nächsten Öffnen die Willkommenstour zeigt");

        group.MapGet("/places", async (string? search, IProfileUseCase profile, CancellationToken ct) =>
                ToResult(await profile.FindPlacesAsync(search, ct)))
            .WithName("FindPlaces")
            .RequireRateLimiting(UserLimiter.Lookup)
            .Produces<IReadOnlyList<PlaceDto>>()
            .WithSummary("Orte nach Namen suchen");
    }

    private static void MapSharedBooks(RouteGroupBuilder group)
    {
        group.MapPut("/books/visibility", async (VisibilityInput input, ISharedBooksUseCase books, CancellationToken ct) =>
                input.IsPublished is { } isPublished
                    ? Results.Ok(await books.PublishAllAsync(isPublished, ct))
                    : Results.ValidationProblem(new Dictionary<string, string[]>
                    {
                        ["isPublished"] = ["Bitte angeben, ob die Bücher veröffentlicht werden sollen."],
                    }))
            .WithName("SetVisibility")
            .Produces<VisibilityResult>()
            .WithSummary("Alle eigenen Bücher veröffentlichen oder auf privat setzen");

        group.MapGet("/nearby", async (
                ISharedBooksUseCase books, CancellationToken ct, string? search = null,
                int radiusKm = NearbyQuery.DefaultRadiusKm, int skip = 0, int take = 24) =>
                ToResult(await books.FindNearbyAsync(
                    new NearbyQuery { Search = search, RadiusKm = radiusKm, Skip = skip, Take = take }, ct)))
            .WithName("FindNearbyBooks")
            .Produces<PagedResult<SharedBookDto>>()
            .WithSummary("Veröffentlichte Bücher anderer Benutzer im Umkreis, die nächsten zuerst");

        group.MapGet("/recommendations", async (
                IRecommendBooksUseCase recommend, CancellationToken ct,
                int radiusKm = NearbyQuery.DefaultRadiusKm, int skip = 0, int take = 24) =>
                ToResult(await recommend.ExecuteAsync(
                    new RecommendationQuery { RadiusKm = radiusKm, Skip = skip, Take = take }, ct)))
            .WithName("RecommendBooks")
            .RequireRateLimiting(UserLimiter.Lookup)
            .Produces<PagedResult<RecommendationDto>>()
            .WithSummary("Veröffentlichte Bücher im Umkreis, die zu den eigenen Bewertungen passen, mit Begründung");

        group.MapGet("/shared/{id:int}", async (int id, ISharedBooksUseCase books, CancellationToken ct) =>
                OkOrNotFound(await books.GetAsync(id, ct)))
            .WithName("GetSharedBook")
            .Produces<SharedBookDto>()
            .WithSummary("Ein veröffentlichtes Buch eines anderen Benutzers");
    }

    private static void MapPeople(RouteGroupBuilder group)
    {
        group.MapGet("/people", async (
                IPeopleUseCase people, CancellationToken ct, string? search = null, int skip = 0, int take = 24) =>
                ToResult(await people.FindAsync(search, skip, take, ct)))
            .WithName("FindPeople")
            .Produces<PagedResult<PersonDto>>()
            .WithSummary("Andere Benutzer nach Namen suchen");

        group.MapGet("/people/{id:int}", async (int id, IPeopleUseCase people, CancellationToken ct) =>
                OkOrNotFound(await people.GetAsync(id, ct)))
            .WithName("GetPerson")
            .Produces<PersonDto>()
            .WithSummary("Einen anderen Benutzer abrufen");

        group.MapGet("/people/{id:int}/books", async (
                int id, ISharedBooksUseCase books, CancellationToken ct, string? search = null, int skip = 0, int take = 24) =>
                ToResult(await books.ListOfPersonAsync(id, new SharedBookQuery { Search = search, Skip = skip, Take = take }, ct)))
            .WithName("ListBooksOfPerson")
            .Produces<PagedResult<SharedBookDto>>()
            .WithSummary("Veröffentlichte Bücher eines Benutzers");

        group.MapGet("/friends", (IFriendsUseCase friends, CancellationToken ct) => friends.ListAsync(ct))
            .WithName("ListFriends")
            .WithSummary("Freunde und offene Anfragen");

        group.MapPut("/friends/{id:int}", async (int id, IFriendsUseCase friends, CancellationToken ct) =>
                ToResult(await friends.AddAsync(id, ct)))
            .WithName("AddFriend")
            .Produces<PersonDto>()
            .WithSummary("Freundschaft anfragen oder eine Anfrage annehmen");

        group.MapDelete("/friends/{id:int}", async (int id, IFriendsUseCase friends, CancellationToken ct) =>
                NoContentOrNotFound(await friends.RemoveAsync(id, ct)))
            .WithName("RemoveFriend")
            .WithSummary("Freundschaft beenden, Anfrage ablehnen oder zurückziehen");

        group.MapGet("/blocks", (IBlocksUseCase blocks, CancellationToken ct) => blocks.ListAsync(ct))
            .WithName("ListBlocks")
            .WithSummary("Persönliche Sperrliste");

        group.MapPut("/blocks/{id:int}", async (int id, IBlocksUseCase blocks, CancellationToken ct) =>
                OkOrNotFound(await blocks.AddAsync(id, ct)))
            .WithName("AddBlock")
            .Produces<BlockedPersonDto>()
            .WithSummary("Benutzer sperren: kein Chat, keine Bücher, keine Freundschaft, in beide Richtungen");

        group.MapDelete("/blocks/{id:int}", async (int id, IBlocksUseCase blocks, CancellationToken ct) =>
                NoContentOrNotFound(await blocks.RemoveAsync(id, ct)))
            .WithName("RemoveBlock")
            .WithSummary("Sperre aufheben");
    }

    private static void MapChat(RouteGroupBuilder group)
    {
        group.MapGet("/chats", (IChatUseCase chat, CancellationToken ct) => chat.ListAsync(ct))
            .WithName("ListChats")
            .WithSummary("Alle Chats mit letzter Nachricht");

        group.MapGet("/chats/{id:int}", async (
                int id, IChatUseCase chat, CancellationToken ct, int skip = 0, int take = 24) =>
                OkOrNotFound(await chat.ReadAsync(id, skip, take, ct)))
            .WithName("ReadChat")
            .Produces<PagedResult<MessageDto>>()
            .WithSummary("Nachrichten mit einem Benutzer, neueste zuerst");

        group.MapPost("/chats/{id:int}", async (int id, MessageInput input, IChatUseCase chat, CancellationToken ct) =>
                ToResult(await chat.SendAsync(id, input, ct)))
            .WithName("SendMessage")
            .Produces<MessageDto>()
            .WithSummary("Nachricht schicken");

        group.MapPut("/chats/{id:int}/read", async (int id, IChatUseCase chat, CancellationToken ct) =>
                OkOrNotFound(await chat.MarkAsReadAsync(id, ct)))
            .WithName("MarkChatAsRead")
            .Produces<MarkedAsRead>()
            .WithSummary("Nachrichten eines Benutzers als gelesen markieren");
    }
}
