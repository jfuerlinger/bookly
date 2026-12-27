using Bookly.Contracts;
using Bookly.Core.Data;
using Bookly.Core.Entities;
using Bookly.Core.Services;
using Microsoft.EntityFrameworkCore;

namespace Bookly.Core.UseCases;

public sealed class ReportPersonUseCase(
    BooklyDbContext dbContext, CurrentUser user, Community community, TimeProvider timeProvider) : IReportPersonUseCase
{
    public async Task<UseCaseResult<ReportReceipt>> ExecuteAsync(
        int personId, ReportInput input, CancellationToken cancellationToken = default)
    {
        var errors = new Dictionary<string, string[]>();
        var text = BookMapper.Clean(input.Text);
        if (input.Reason is not { } reason || !Enum.IsDefined(reason))
            errors["reason"] = ["Bitte einen Grund auswählen."];
        if (text?.Length > UserLimits.ReportText)
            errors["text"] = [$"Höchstens {UserLimits.ReportText} Zeichen."];
        if (errors.Count > 0)
            return UseCaseResult.Invalid<ReportReceipt>(errors);

        var me = user.Id;
        // Whoever blocked someone first can still report them
        if (!await community.IsVisibleAsync(personId, cancellationToken)
            && !await dbContext.Blocks.AnyAsync(b => b.BlockerId == me && b.BlockedId == personId, cancellationToken))
            return UseCaseResult.NotFound<ReportReceipt>();

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var yesterday = now.AddDays(-1);
        if (await dbContext.Reports.CountAsync(r => r.ReporterId == me && r.CreatedAtUtc > yesterday, cancellationToken)
            >= UserLimits.ReportsPerDay)
            return UseCaseResult.Conflict<ReportReceipt>("text", "Du hast heute schon sehr viele Meldungen geschickt.");

        var messages = await dbContext.Messages
            .Where(m => m.SenderId == personId && m.RecipientId == me)
            .OrderByDescending(m => m.Id)
            .Take(UserLimits.MessagesInReport)
            .Select(m => new { m.SentAtUtc, m.Text })
            .ToListAsync(cancellationToken);
        var report = new Report
        {
            PersonId = personId,
            ReporterId = me,
            Reason = input.Reason!.Value,
            Text = text,
            Messages = messages.Count == 0
                ? null
                : string.Join('\n', Enumerable.Reverse(messages).Select(m => $"{m.SentAtUtc:yyyy-MM-dd HH:mm} UTC: {m.Text}")),
            CreatedAtUtc = now,
        };
        dbContext.Reports.Add(report);
        await dbContext.SaveChangesAsync(cancellationToken);
        return UseCaseResult.Success(new ReportReceipt(report.Id));
    }
}

public sealed class ModerationUseCase(BooklyDbContext dbContext, CurrentUser user, TimeProvider timeProvider) : IModerationUseCase
{
    private const string NoName = "Ohne Namen";

    public async Task<IReadOnlyList<ReportDto>?> ListReportsAsync(CancellationToken cancellationToken = default) =>
        !user.IsOperator
            ? null
            : await dbContext.Reports
                .Where(r => r.ClosedAtUtc == null)
                .OrderBy(r => r.Id)
                .Select(r => new ReportDto
                {
                    Id = r.Id,
                    PersonId = r.PersonId,
                    PersonName = r.Person.Name ?? NoName,
                    IsSuspended = r.Person.SuspendedAtUtc != null,
                    ReportedBy = r.Reporter == null ? null : r.Reporter.Name ?? NoName,
                    Reason = r.Reason,
                    Text = r.Text,
                    Messages = r.Messages,
                    CreatedAtUtc = r.CreatedAtUtc,
                })
                .ToListAsync(cancellationToken);

    public async Task<bool> CloseReportAsync(int reportId, CancellationToken cancellationToken = default)
    {
        if (!user.IsOperator
            || await dbContext.Reports.FirstOrDefaultAsync(r => r.Id == reportId, cancellationToken) is not { } report)
            return false;

        report.ClosedAtUtc ??= timeProvider.GetUtcNow().UtcDateTime;
        // The chat is only needed to decide
        report.Messages = null;
        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<IReadOnlyList<SuspendedPersonDto>?> ListSuspendedAsync(CancellationToken cancellationToken = default) =>
        !user.IsOperator
            ? null
            : await dbContext.Users
                .Where(u => u.SuspendedAtUtc != null)
                .OrderBy(u => u.Name)
                .Select(u => new SuspendedPersonDto(u.Id, u.Name ?? NoName, u.SuspendedAtUtc!.Value))
                .ToListAsync(cancellationToken);

    public async Task<SuspendedPersonDto?> SuspendAsync(int personId, CancellationToken cancellationToken = default)
    {
        // The operator would lock themselves out
        if (await FindAsync(personId, cancellationToken) is not { } person || person.Id == user.Id)
            return null;

        person.SuspendedAtUtc ??= timeProvider.GetUtcNow().UtcDateTime;
        await dbContext.SaveChangesAsync(cancellationToken);
        return new SuspendedPersonDto(person.Id, person.Name ?? NoName, person.SuspendedAtUtc.Value);
    }

    public async Task<bool> ReinstateAsync(int personId, CancellationToken cancellationToken = default)
    {
        if (await FindAsync(personId, cancellationToken) is not { SuspendedAtUtc: not null } person)
            return false;

        person.SuspendedAtUtc = null;
        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    private async Task<User?> FindAsync(int personId, CancellationToken cancellationToken) =>
        user.IsOperator ? await dbContext.Users.FirstOrDefaultAsync(u => u.Id == personId, cancellationToken) : null;
}
