using Bookly.Contracts;
using Bookly.Core.Data;
using Bookly.Core.Entities;
using Bookly.Core.Services;
using Microsoft.EntityFrameworkCore;

namespace Bookly.Core.UseCases;

public sealed class ChatUseCase(
    BooklyDbContext dbContext, CurrentUser user, Community community, TimeProvider timeProvider) : IChatUseCase
{
    public async Task<IReadOnlyList<ConversationDto>> ListAsync(CancellationToken cancellationToken = default)
    {
        var me = user.Id;
        var conversations = await dbContext.Messages
            .Where(m => m.SenderId == me || m.RecipientId == me)
            .Select(m => new
            {
                m.Id,
                PersonId = m.SenderId == me ? m.RecipientId : m.SenderId,
                Unread = m.RecipientId == me && m.ReadAtUtc == null ? 1 : 0,
            })
            .GroupBy(m => m.PersonId)
            .Select(g => new { PersonId = g.Key, LastId = g.Max(m => m.Id), Unread = g.Sum(m => m.Unread) })
            .ToDictionaryAsync(c => c.PersonId, cancellationToken);

        var personIds = conversations.Keys.ToList();
        var names = await community.People
            .Where(p => personIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, p => p.Name!, cancellationToken);
        var lastIds = conversations.Values.Select(c => c.LastId).ToList();
        var last = await dbContext.Messages.AsNoTracking()
            .Where(m => lastIds.Contains(m.Id))
            .ToDictionaryAsync(m => m.Id, cancellationToken);

        return
        [
            .. conversations.Values
                .Where(c => names.ContainsKey(c.PersonId))
                .OrderByDescending(c => c.LastId)
                .Select(c => new ConversationDto(c.PersonId, names[c.PersonId], ToDto(last[c.LastId], me), c.Unread)),
        ];
    }

    public async Task<PagedResult<MessageDto>?> ReadAsync(
        int personId, int skip, int take, CancellationToken cancellationToken = default)
    {
        if (!await community.IsVisibleAsync(personId, cancellationToken))
            return null;

        var me = user.Id;
        var messages = dbContext.Messages.AsNoTracking().Where(m =>
            (m.SenderId == me && m.RecipientId == personId) || (m.SenderId == personId && m.RecipientId == me));
        var totalCount = await messages.CountAsync(cancellationToken);
        var page = await messages.OrderByDescending(m => m.Id)
            .Skip(Math.Max(0, skip))
            .Take(Math.Clamp(take, 1, BookQuery.MaxPageSize))
            .ToListAsync(cancellationToken);
        return new PagedResult<MessageDto>([.. page.Select(m => ToDto(m, me))], totalCount);
    }

    public async Task<UseCaseResult<MessageDto>> SendAsync(
        int personId, MessageInput input, CancellationToken cancellationToken = default)
    {
        var text = BookMapper.Clean(input.Text);
        var error = text is null ? "Bitte eine Nachricht eingeben."
            : text.Length > UserLimits.Message ? $"Höchstens {UserLimits.Message} Zeichen."
            : WordFilter.Rejects(text) ? WordFilter.Message
            : null;
        if (error is not null)
            return UseCaseResult.Invalid<MessageDto>(new Dictionary<string, string[]> { ["text"] = [error] });

        var me = user.Id;
        if (!await community.IsVisibleAsync(personId, cancellationToken))
            return UseCaseResult.NotFound<MessageDto>();
        if (await NameNeeded.CheckAsync<MessageDto>(dbContext, me, cancellationToken) is { } nameless)
            return nameless;

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var minuteAgo = now.AddMinutes(-1);
        if (await dbContext.Messages.CountAsync(m => m.SenderId == me && m.SentAtUtc > minuteAgo, cancellationToken)
            >= UserLimits.MessagesPerMinute)
            return UseCaseResult.Conflict<MessageDto>("text", "Das waren sehr viele Nachrichten. Bitte warte eine Minute.");

        var message = new Message { SenderId = me, RecipientId = personId, Text = text!, SentAtUtc = now };
        dbContext.Messages.Add(message);
        await dbContext.SaveChangesAsync(cancellationToken);
        return UseCaseResult.Success(ToDto(message, me));
    }

    public async Task<MarkedAsRead?> MarkAsReadAsync(int personId, CancellationToken cancellationToken = default)
    {
        if (!await community.IsVisibleAsync(personId, cancellationToken))
            return null;

        var me = user.Id;
        var unread = await dbContext.Messages
            .Where(m => m.SenderId == personId && m.RecipientId == me && m.ReadAtUtc == null)
            .ToListAsync(cancellationToken);
        foreach (var message in unread)
            message.ReadAtUtc = timeProvider.GetUtcNow().UtcDateTime;
        await dbContext.SaveChangesAsync(cancellationToken);
        return new MarkedAsRead(unread.Count);
    }

    private static MessageDto ToDto(Message message, int me) =>
        new(message.Id, message.SenderId == me, message.Text, message.SentAtUtc, message.ReadAtUtc);
}
