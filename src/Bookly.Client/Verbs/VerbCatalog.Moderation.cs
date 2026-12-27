using System.Text.Json.Nodes;
using Bookly.Contracts;

namespace Bookly.Client.Verbs;

public static partial class VerbCatalog
{
    private static IEnumerable<Verb> ModerationVerbs =>
    [
        new("person", "report", "Benutzer dem Betreiber melden; dessen letzte Nachrichten an dich gehen mit")
        {
            Effect = VerbEffect.Add,
            Endpoints = ["ReportPerson"],
            Parameters =
            [
                PersonId,
                Choice<ReportReason>("reason", "Grund: Belästigung, Werbung, unzulässige Inhalte oder anderes") with { Required = true },
                new("text", "Was vorgefallen ist"),
            ],
            ExecuteAsync = async (api, input, ct) =>
                await api.PostAsync<ReportReceipt>($"people/{input.Id}/report", input.ToBody(), ct),
        },
        new("account", "delete", "Eigenes Konto mit allen Büchern, Freundschaften und Nachrichten endgültig löschen")
        {
            Effect = VerbEffect.Delete,
            Endpoints = ["DeleteAccount"],
            DescribeTargetAsync = (_, _, _) =>
                Task.FromResult("Dein Konto mit allen Büchern, Freundschaften und Nachrichten"),
            ExecuteAsync = async (api, _, ct) =>
            {
                var profile = await api.GetAsync<ProfileDto>("profile", ct);
                await api.DeleteAsync("account", ct);
                return new DeletedEntry(profile.Id);
            },
        },
        new("report", "list", "Offene Meldungen anzeigen, nur für den Betreiber")
        {
            Effect = VerbEffect.Read,
            Endpoints = ["ListReports"],
            ExecuteAsync = async (api, _, ct) => await api.GetAsync<List<ReportDto>>("reports", ct),
        },
        new("report", "close", "Meldung als erledigt ablegen, nur für den Betreiber")
        {
            Effect = VerbEffect.Delete,
            Endpoints = ["CloseReport"],
            Parameters = [Id with { Summary = "Nummer der Meldung" }],
            DescribeTargetAsync = (_, input, _) => Task.FromResult($"Meldung {input.Id}"),
            ExecuteAsync = (api, input, ct) => DeleteAsync(api, "reports", input.Id, ct),
        },
        new("suspension", "list", "Gesperrte Konten anzeigen, nur für den Betreiber")
        {
            Effect = VerbEffect.Read,
            Endpoints = ["ListSuspensions"],
            ExecuteAsync = async (api, _, ct) => await api.GetAsync<List<SuspendedPersonDto>>("suspensions", ct),
        },
        new("suspension", "add", "Konto für ganz Bookly sperren, nur für den Betreiber")
        {
            Effect = VerbEffect.Change,
            Endpoints = ["SuspendPerson"],
            Parameters = [PersonId],
            ExecuteAsync = async (api, input, ct) =>
                await api.PutAsync<SuspendedPersonDto>($"suspensions/{input.Id}", new JsonObject(), ct),
        },
        new("suspension", "remove", "Kontosperre aufheben, nur für den Betreiber")
        {
            Effect = VerbEffect.Delete,
            Endpoints = ["ReinstatePerson"],
            Parameters = [PersonId],
            DescribeTargetAsync = (_, input, _) => Task.FromResult($"Kontosperre von Benutzer {input.Id}"),
            ExecuteAsync = (api, input, ct) => DeleteAsync(api, "suspensions", input.Id, ct),
        },
    ];
}
