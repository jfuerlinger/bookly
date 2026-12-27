using Bookly.Contracts;
using Bookly.Core.Data;
using Bookly.Core.Entities;
using Bookly.Core.Services;
using Microsoft.EntityFrameworkCore;

namespace Bookly.Core.UseCases;

public sealed class PeopleUseCase(Community community) : IPeopleUseCase
{
    public async Task<UseCaseResult<PagedResult<PersonDto>>> FindAsync(
        string? search, int skip, int take, CancellationToken cancellationToken = default)
    {
        // Without a search text this would be a list of all users
        if (BookMapper.Clean(search)?.ToLower() is not { Length: >= UserLimits.NameMin } text)
        {
            return UseCaseResult.Invalid<PagedResult<PersonDto>>(new Dictionary<string, string[]>
            {
                ["search"] = [$"Bitte mindestens {UserLimits.NameMin} Zeichen des Namens eingeben."],
            });
        }

        var people = community.People.Where(p => p.Name!.ToLower().Contains(text));
        var totalCount = await people.CountAsync(cancellationToken);
        var page = people.OrderBy(p => p.Name).ThenBy(p => p.Id)
            .Skip(Math.Max(0, skip))
            .Take(Math.Clamp(take, 1, BookQuery.MaxPageSize));
        return UseCaseResult.Success(
            new PagedResult<PersonDto>(await community.ToDtosAsync(page, cancellationToken), totalCount));
    }

    public async Task<PersonDto?> GetAsync(int id, CancellationToken cancellationToken = default) =>
        (await community.ToDtosAsync(community.People.Where(p => p.Id == id), cancellationToken)).FirstOrDefault();
}

public sealed class FriendsUseCase(
    BooklyDbContext dbContext, CurrentUser user, Community community, TimeProvider timeProvider) : IFriendsUseCase
{
    public async Task<IReadOnlyList<PersonDto>> ListAsync(CancellationToken cancellationToken = default)
    {
        var me = user.Id;
        var people = community.People
            .Where(p => dbContext.Friendships.Any(f =>
                (f.LowerId == me && f.HigherId == p.Id) || (f.LowerId == p.Id && f.HigherId == me)))
            .OrderBy(p => p.Name).ThenBy(p => p.Id);
        return await community.ToDtosAsync(people, cancellationToken);
    }

    public async Task<UseCaseResult<PersonDto>> AddAsync(int personId, CancellationToken cancellationToken = default)
    {
        var me = user.Id;
        if (!await community.IsVisibleAsync(personId, cancellationToken))
            return UseCaseResult.NotFound<PersonDto>();
        if (await NameNeeded.CheckAsync<PersonDto>(dbContext, me, cancellationToken) is { } nameless)
            return nameless;

        var existing = await FindAsync(personId, cancellationToken);
        if (existing is null)
        {
            var open = await dbContext.Friendships.CountAsync(
                f => f.RequestedById == me && f.AcceptedAtUtc == null, cancellationToken);
            if (open >= UserLimits.OpenFriendRequests)
                return UseCaseResult.Conflict<PersonDto>("friend", "Du hast schon sehr viele offene Anfragen. Warte bitte auf Antworten.");

            dbContext.Friendships.Add(new Friendship
            {
                LowerId = Math.Min(me, personId),
                HigherId = Math.Max(me, personId),
                RequestedById = me,
                RequestedAtUtc = timeProvider.GetUtcNow().UtcDateTime,
            });
        }
        else if (existing.RequestedById != me)
        {
            existing.AcceptedAtUtc ??= timeProvider.GetUtcNow().UtcDateTime;
        }

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException) when (existing is null)
        {
            // Both asked each other at the same moment, which is an agreement
            dbContext.ChangeTracker.Clear();
            if (await FindAsync(personId, cancellationToken) is { } other && other.RequestedById != me)
            {
                other.AcceptedAtUtc ??= timeProvider.GetUtcNow().UtcDateTime;
                await dbContext.SaveChangesAsync(cancellationToken);
            }
        }
        return (await community.ToDtosAsync(community.People.Where(p => p.Id == personId), cancellationToken)) is [var person]
            ? UseCaseResult.Success(person)
            : UseCaseResult.NotFound<PersonDto>();
    }

    public async Task<bool> RemoveAsync(int personId, CancellationToken cancellationToken = default)
    {
        if (!await community.IsVisibleAsync(personId, cancellationToken)
            || await FindAsync(personId, cancellationToken) is not { } friendship)
            return false;

        dbContext.Friendships.Remove(friendship);
        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    private Task<Friendship?> FindAsync(int personId, CancellationToken cancellationToken)
    {
        var (lower, higher) = (Math.Min(user.Id, personId), Math.Max(user.Id, personId));
        return dbContext.Friendships.FirstOrDefaultAsync(f => f.LowerId == lower && f.HigherId == higher, cancellationToken);
    }
}

public sealed class BlocksUseCase(
    BooklyDbContext dbContext, CurrentUser user, Community community, TimeProvider timeProvider) : IBlocksUseCase
{
    public async Task<IReadOnlyList<BlockedPersonDto>> ListAsync(CancellationToken cancellationToken = default)
    {
        var me = user.Id;
        return await dbContext.Blocks
            .Where(b => b.BlockerId == me)
            .OrderBy(b => b.Blocked.Name)
            .Select(b => new BlockedPersonDto(b.BlockedId, b.Blocked.Name ?? "Ohne Namen", b.CreatedAtUtc))
            .ToListAsync(cancellationToken);
    }

    public async Task<BlockedPersonDto?> AddAsync(int personId, CancellationToken cancellationToken = default)
    {
        var me = user.Id;
        if (await community.IsVisibleAsync(personId, cancellationToken))
        {
            var (lower, higher) = (Math.Min(me, personId), Math.Max(me, personId));
            dbContext.Friendships.RemoveRange(await dbContext.Friendships
                .Where(f => f.LowerId == lower && f.HigherId == higher)
                .ToListAsync(cancellationToken));
            dbContext.Blocks.Add(new Block
            {
                BlockerId = me, BlockedId = personId, CreatedAtUtc = timeProvider.GetUtcNow().UtcDateTime,
            });
            try
            {
                await dbContext.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                // A second click was faster; the list below tells whether the block exists
                dbContext.ChangeTracker.Clear();
            }
        }
        return (await ListAsync(cancellationToken)).FirstOrDefault(b => b.Id == personId);
    }

    public async Task<bool> RemoveAsync(int personId, CancellationToken cancellationToken = default)
    {
        var me = user.Id;
        var block = await dbContext.Blocks.FirstOrDefaultAsync(b => b.BlockerId == me && b.BlockedId == personId, cancellationToken);
        if (block is null)
            return false;

        dbContext.Blocks.Remove(block);
        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }
}

internal static class NameNeeded
{
    /// <summary>Nobody should be contacted by someone without a name.</summary>
    public static async Task<UseCaseResult<T>?> CheckAsync<T>(BooklyDbContext dbContext, int userId, CancellationToken cancellationToken) =>
        await dbContext.Users.AnyAsync(u => u.Id == userId && u.Name != null, cancellationToken)
            ? null
            : UseCaseResult.Conflict<T>("name", "Bitte zuerst im Profil einen Namen wählen, damit andere wissen, wer du bist.");
}
