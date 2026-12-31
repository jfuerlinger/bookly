using Bookly.Api.Demo;
using Bookly.Api.Security;
using Bookly.Contracts;
using Bookly.Core.UseCases;
using static Bookly.Api.Endpoints.UseCaseResults;

namespace Bookly.Api.Endpoints;

/// <summary>Reporting, handling reports and deleting the own account.</summary>
public static class ModerationEndpoints
{
    public static void MapModerationEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/library").WithTags("Moderation");

        group.MapPost("/people/{id:int}/report", async (
                int id, ReportInput input, IReportPersonUseCase report, CancellationToken ct) =>
                ToResult(await report.ExecuteAsync(id, input, ct)))
            .WithName("ReportPerson")
            .Produces<ReportReceipt>()
            .WithSummary("Benutzer dem Betreiber melden, die letzten Nachrichten dieser Person gehen mit");

        group.MapDelete("/account", async (
                IDeleteAccountUseCase account, DeletedAccounts deleted, DemoVisit demo, CancellationToken ct) =>
            {
                var email = await account.ExecuteAsync(ct);
                // All demos share one address, so one visitor would lock out the others
                if (!demo.IsActive)
                    deleted.Add(email);
                return TypedResults.NoContent();
            })
            .WithName("DeleteAccount")
            .WithSummary("Eigenes Konto mit allen Büchern, Freundschaften und Nachrichten löschen");

        group.MapGet("/reports", async (IModerationUseCase moderation, CancellationToken ct) =>
                OkOrNotFound(await moderation.ListReportsAsync(ct)))
            .WithName("ListReports")
            .Produces<IReadOnlyList<ReportDto>>()
            .WithSummary("Offene Meldungen, nur für den Betreiber");

        group.MapDelete("/reports/{id:int}", async (int id, IModerationUseCase moderation, CancellationToken ct) =>
                NoContentOrNotFound(await moderation.CloseReportAsync(id, ct)))
            .WithName("CloseReport")
            .WithSummary("Meldung als erledigt ablegen, nur für den Betreiber");

        group.MapGet("/suspensions", async (IModerationUseCase moderation, CancellationToken ct) =>
                OkOrNotFound(await moderation.ListSuspendedAsync(ct)))
            .WithName("ListSuspensions")
            .Produces<IReadOnlyList<SuspendedPersonDto>>()
            .WithSummary("Gesperrte Konten, nur für den Betreiber");

        group.MapPut("/suspensions/{id:int}", async (int id, IModerationUseCase moderation, CancellationToken ct) =>
                OkOrNotFound(await moderation.SuspendAsync(id, ct)))
            .WithName("SuspendPerson")
            .Produces<SuspendedPersonDto>()
            .WithSummary("Konto für ganz Bookly sperren, nur für den Betreiber");

        group.MapDelete("/suspensions/{id:int}", async (int id, IModerationUseCase moderation, CancellationToken ct) =>
                NoContentOrNotFound(await moderation.ReinstateAsync(id, ct)))
            .WithName("ReinstatePerson")
            .WithSummary("Kontosperre aufheben, nur für den Betreiber");
    }
}
