using System.Text.Json.Nodes;
using Bookly.Contracts;

namespace Bookly.Client.Verbs;

public static partial class VerbCatalog
{
    private static VerbParameter PersonId => Id with { Summary = "Nummer des Benutzers" };

    // A property, because static fields of a partial class have no defined order between files
    private static IEnumerable<Verb> CommunityVerbs =>
    [
        new("library", "set-visibility", "Alle eigenen Bücher veröffentlichen oder auf privat setzen")
        {
            Effect = VerbEffect.Change,
            Endpoints = ["SetVisibility"],
            Parameters =
            [
                new("isPublished", "true veröffentlicht alle, false macht alle privat", VerbValueKind.Flag)
                {
                    OptionName = "published", Required = true,
                },
            ],
            ExecuteAsync = async (api, input, ct) =>
                await api.PutAsync<VisibilityResult>("books/visibility", input.ToBody(), ct),
        },
        new("profile", "get", "Eigenes Profil mit ungelesenen Nachrichten und offenen Anfragen")
        {
            Effect = VerbEffect.Read,
            Endpoints = ["GetProfile"],
            ExecuteAsync = async (api, _, ct) => await api.GetAsync<ProfileDto>("profile", ct),
        },
        new("profile", "update", "Namen festlegen, unter dem andere dich finden; leer macht dich unsichtbar")
        {
            Effect = VerbEffect.Change,
            Endpoints = ["UpdateProfile"],
            Parameters = [new("name", "Dein Name für andere Benutzer") { Required = true, Clearable = true }],
            ExecuteAsync = async (api, input, ct) => await api.PutAsync<ProfileDto>("profile", input.ToBody(), ct),
        },
        new("profile", "set-location", "Eigenen Standort festlegen, Koordinaten liefert „place find“")
        {
            Effect = VerbEffect.Change,
            Endpoints = ["SetLocation"],
            Parameters =
            [
                new("latitude", "Breitengrad, z. B. 48.23", VerbValueKind.Number) { Required = true },
                new("longitude", "Längengrad, z. B. 14.11", VerbValueKind.Number) { Required = true },
                new("place", "Name des Orts, nur für dich sichtbar"),
            ],
            ExecuteAsync = async (api, input, ct) =>
                await api.PutAsync<ProfileDto>("profile/location", input.ToBody(), ct),
        },
        new("profile", "clear-location", "Eigenen Standort löschen")
        {
            Effect = VerbEffect.Delete,
            Endpoints = ["ClearLocation"],
            DescribeTargetAsync = (_, _, _) => Task.FromResult("Deinen Standort"),
            ExecuteAsync = async (api, _, ct) =>
            {
                await api.DeleteAsync("profile/location", ct);
                return await api.GetAsync<ProfileDto>("profile", ct);
            },
        },
        new("profile", "set-welcome-tour", "Willkommenstour der Website beim nächsten Öffnen zeigen oder nicht")
        {
            Effect = VerbEffect.Change,
            Endpoints = ["SetWelcomeTour"],
            Parameters =
            [
                new("show", "true zeigt sie noch einmal, false überspringt sie", VerbValueKind.Flag) { Required = true },
            ],
            ExecuteAsync = async (api, input, ct) =>
                await api.PutAsync<ProfileDto>("profile/welcome-tour", input.ToBody(), ct),
        },
        new("place", "find", "Orte und ihre Koordinaten suchen")
        {
            Effect = VerbEffect.Read,
            Endpoints = ["FindPlaces"],
            Parameters = [new("search", "Name des Orts") { Required = true, Positional = true }],
            ExecuteAsync = async (api, input, ct) =>
                await api.GetAsync<List<PlaceDto>>("places" + input.ToQueryString(), ct),
        },
        new("shared", "nearby", "Veröffentlichte Bücher anderer Benutzer in der Nähe suchen")
        {
            Effect = VerbEffect.Read,
            Endpoints = ["FindNearbyBooks"],
            Parameters =
            [
                new("search", "Suchtext für Titel, Autor oder ISBN (10- oder 13-stellig, auch mit Bindestrichen)"),
                new("radiusKm", $"Umkreis in Kilometern, bis {NearbyQuery.MaxRadiusKm}", VerbValueKind.Integer),
                Skip,
                Take,
            ],
            ExecuteAsync = async (api, input, ct) =>
                await api.GetAsync<PagedResult<SharedBookDto>>("nearby" + input.ToQueryString(), ct),
        },
        new("shared", "recommend", "Bücher in der Nähe empfehlen, die zu den eigenen Bewertungen passen")
        {
            Effect = VerbEffect.Read,
            Endpoints = ["RecommendBooks"],
            Parameters =
            [
                new("radiusKm", $"Umkreis in Kilometern, bis {NearbyQuery.MaxRadiusKm}", VerbValueKind.Integer),
                Skip,
                Take,
            ],
            ExecuteAsync = async (api, input, ct) =>
                await api.GetAsync<PagedResult<RecommendationDto>>("recommendations" + input.ToQueryString(), ct),
        },
        new("shared", "get", "Ein veröffentlichtes Buch eines anderen Benutzers anzeigen")
        {
            Effect = VerbEffect.Read,
            Endpoints = ["GetSharedBook"],
            Parameters = [Id],
            ExecuteAsync = async (api, input, ct) => await api.GetAsync<SharedBookDto>($"shared/{input.Id}", ct),
        },
        new("person", "find", "Andere Benutzer nach Namen suchen")
        {
            Effect = VerbEffect.Read,
            Endpoints = ["FindPeople"],
            Parameters = [new("search", "Teil des Namens") { Required = true, Positional = true }, Skip, Take],
            ExecuteAsync = async (api, input, ct) =>
                await api.GetAsync<PagedResult<PersonDto>>("people" + input.ToQueryString(), ct),
        },
        new("person", "get", "Einen anderen Benutzer anzeigen")
        {
            Effect = VerbEffect.Read,
            Endpoints = ["GetPerson"],
            Parameters = [PersonId],
            ExecuteAsync = async (api, input, ct) => await api.GetAsync<PersonDto>($"people/{input.Id}", ct),
        },
        new("person", "books", "Veröffentlichte Bücher eines Benutzers anzeigen")
        {
            Effect = VerbEffect.Read,
            Endpoints = ["ListBooksOfPerson"],
            Parameters = [PersonId, new("search", "Suchtext für Titel, Autor oder ISBN (10- oder 13-stellig, auch mit Bindestrichen)"), Skip, Take],
            ExecuteAsync = async (api, input, ct) =>
                await api.GetAsync<PagedResult<SharedBookDto>>($"people/{input.Id}/books{input.ToQueryString()}", ct),
        },
        new("friend", "list", "Freunde und offene Anfragen anzeigen")
        {
            Effect = VerbEffect.Read,
            Endpoints = ["ListFriends"],
            ExecuteAsync = async (api, _, ct) => await api.GetAsync<List<PersonDto>>("friends", ct),
        },
        new("friend", "add", "Freundschaft anfragen oder eine Anfrage annehmen")
        {
            Effect = VerbEffect.Add,
            Endpoints = ["AddFriend"],
            Parameters = [PersonId],
            ExecuteAsync = async (api, input, ct) =>
                await api.PutAsync<PersonDto>($"friends/{input.Id}", new JsonObject(), ct),
        },
        new("friend", "remove", "Freundschaft beenden, Anfrage ablehnen oder zurückziehen")
        {
            Effect = VerbEffect.Delete,
            Endpoints = ["RemoveFriend"],
            Parameters = [PersonId],
            DescribeTargetAsync = async (api, input, ct) =>
                $"Freundschaft oder Anfrage von „{(await api.GetAsync<PersonDto>($"people/{input.Id}", ct)).Name}“",
            ExecuteAsync = (api, input, ct) => DeleteAsync(api, "friends", input.Id, ct),
        },
        new("block", "list", "Persönliche Sperrliste anzeigen")
        {
            Effect = VerbEffect.Read,
            Endpoints = ["ListBlocks"],
            ExecuteAsync = async (api, _, ct) => await api.GetAsync<List<BlockedPersonDto>>("blocks", ct),
        },
        new("block", "add", "Benutzer sperren: kein Chat, keine Bücher, keine Freundschaft, in beide Richtungen")
        {
            Effect = VerbEffect.Change,
            Endpoints = ["AddBlock"],
            Parameters = [PersonId],
            ExecuteAsync = async (api, input, ct) =>
                await api.PutAsync<BlockedPersonDto>($"blocks/{input.Id}", new JsonObject(), ct),
        },
        new("block", "remove", "Sperre aufheben")
        {
            Effect = VerbEffect.Delete,
            Endpoints = ["RemoveBlock"],
            Parameters = [PersonId],
            DescribeTargetAsync = async (api, input, ct) =>
            {
                var blocked = await api.GetAsync<List<BlockedPersonDto>>("blocks", ct);
                return $"Sperre von „{blocked.FirstOrDefault(b => b.Id == input.Id)?.Name ?? $"Benutzer {input.Id}"}“";
            },
            ExecuteAsync = (api, input, ct) => DeleteAsync(api, "blocks", input.Id, ct),
        },
        new("chat", "list", "Alle Chats mit der letzten Nachricht anzeigen")
        {
            Effect = VerbEffect.Read,
            Endpoints = ["ListChats"],
            ExecuteAsync = async (api, _, ct) => await api.GetAsync<List<ConversationDto>>("chats", ct),
        },
        new("chat", "read", "Nachrichten mit einem Benutzer anzeigen, neueste zuerst")
        {
            Effect = VerbEffect.Read,
            Endpoints = ["ReadChat"],
            Parameters = [PersonId, Skip, Take],
            ExecuteAsync = async (api, input, ct) =>
                await api.GetAsync<PagedResult<MessageDto>>($"chats/{input.Id}{input.ToQueryString()}", ct),
        },
        new("chat", "send", "Einem Benutzer eine Nachricht schicken")
        {
            Effect = VerbEffect.Add,
            Endpoints = ["SendMessage"],
            Parameters = [PersonId, new("text", "Text der Nachricht") { Required = true, Positional = true }],
            ExecuteAsync = async (api, input, ct) =>
                await api.PostAsync<MessageDto>($"chats/{input.Id}", input.ToBody(), ct),
        },
        new("chat", "mark-read", "Nachrichten eines Benutzers als gelesen markieren")
        {
            Effect = VerbEffect.Change,
            Endpoints = ["MarkChatAsRead"],
            Parameters = [PersonId],
            ExecuteAsync = async (api, input, ct) =>
                await api.PutAsync<MarkedAsRead>($"chats/{input.Id}/read", new JsonObject(), ct),
        },
    ];
}
