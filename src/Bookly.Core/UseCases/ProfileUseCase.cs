using System.Text;
using Bookly.Contracts;
using Bookly.Core.Data;
using Bookly.Core.Entities;
using Bookly.Core.Services;
using Microsoft.EntityFrameworkCore;

namespace Bookly.Core.UseCases;

public sealed class ProfileUseCase(
    BooklyDbContext dbContext, CurrentUser user, Community community, IPlaceFinder places) : IProfileUseCase
{
    private const string NameTaken = "Diesen Namen verwendet schon jemand.";

    public async Task<ProfileDto> GetAsync(CancellationToken cancellationToken = default)
    {
        var me = user.Id;
        var people = community.People;
        var isOperator = user.IsOperator;
        return await dbContext.Users.AsNoTracking()
            .Where(u => u.Id == me)
            .Select(u => new ProfileDto
            {
                Id = u.Id,
                Name = u.Name,
                Location = u.Latitude != null && u.Longitude != null
                    ? new LocationDto(u.Place, u.Latitude.Value, u.Longitude.Value)
                    : null,
                UnreadMessages = dbContext.Messages.Count(m =>
                    m.RecipientId == me && m.ReadAtUtc == null && people.Any(p => p.Id == m.SenderId)),
                FriendRequests = dbContext.Friendships.Count(f =>
                    (f.LowerId == me || f.HigherId == me) && f.RequestedById != me && f.AcceptedAtUtc == null
                    && people.Any(p => p.Id == f.RequestedById)),
                IsOperator = isOperator,
                OpenReports = isOperator ? dbContext.Reports.Count(r => r.ClosedAtUtc == null) : 0,
                ShowWelcomeTour = u.ShowWelcomeTour,
            })
            .SingleAsync(cancellationToken);
    }

    public async Task<UseCaseResult<ProfileDto>> UpdateAsync(ProfileInput input, CancellationToken cancellationToken = default)
    {
        var name = BookMapper.Clean(input.Name);
        if (name is not null && Check(name) is { } error)
            return Invalid<ProfileDto>("name", error);

        var key = name is null ? null : Key(name);
        var me = user.Id;
        if (key is not null && await dbContext.Users.AnyAsync(u => u.NameKey == key && u.Id != me, cancellationToken))
            return UseCaseResult.Conflict<ProfileDto>("name", NameTaken);

        var account = await dbContext.Users.SingleAsync(u => u.Id == me, cancellationToken);
        (account.Name, account.NameKey) = (name, key);
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Two users chose the same name at once
            dbContext.ChangeTracker.Clear();
            return UseCaseResult.Conflict<ProfileDto>("name", NameTaken);
        }
        return UseCaseResult.Success(await GetAsync(cancellationToken));
    }

    public async Task<UseCaseResult<ProfileDto>> SetLocationAsync(
        LocationInput input, CancellationToken cancellationToken = default)
    {
        if (input is not { Latitude: >= -90 and <= 90, Longitude: >= -180 and <= 180 })
            return Invalid<ProfileDto>("location", "Bitte einen gültigen Standort angeben.");

        var me = user.Id;
        var account = await dbContext.Users.SingleAsync(u => u.Id == me, cancellationToken);
        account.Place = BookMapper.Clean(input.Place, UserLimits.Place);
        account.Latitude = Geo.Round(input.Latitude.Value);
        account.Longitude = Geo.Round(input.Longitude.Value);
        await dbContext.SaveChangesAsync(cancellationToken);
        return UseCaseResult.Success(await GetAsync(cancellationToken));
    }

    public async Task ClearLocationAsync(CancellationToken cancellationToken = default)
    {
        var me = user.Id;
        var account = await dbContext.Users.SingleAsync(u => u.Id == me, cancellationToken);
        (account.Place, account.Latitude, account.Longitude) = (null, null, null);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<ProfileDto> SetWelcomeTourAsync(bool show, CancellationToken cancellationToken = default)
    {
        var me = user.Id;
        await dbContext.Users.Where(u => u.Id == me)
            .ExecuteUpdateAsync(u => u.SetProperty(x => x.ShowWelcomeTour, show), cancellationToken);
        return await GetAsync(cancellationToken);
    }

    public async Task<UseCaseResult<IReadOnlyList<PlaceDto>>> FindPlacesAsync(
        string? search, CancellationToken cancellationToken = default)
    {
        if (BookMapper.Clean(search) is not { Length: >= 2 and <= 100 } text)
            return Invalid<IReadOnlyList<PlaceDto>>("search", "Bitte einen Ort eingeben.");
        try
        {
            return UseCaseResult.Success(await places.FindAsync(text, cancellationToken));
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            return Invalid<IReadOnlyList<PlaceDto>>("search", "Die Ortssuche antwortet gerade nicht. Bitte später noch einmal versuchen.");
        }
    }

    private static string? Check(string name) =>
        name.Length is < UserLimits.NameMin or > UserLimits.Name
            ? $"Der Name braucht {UserLimits.NameMin} bis {UserLimits.Name} Zeichen."
        : name.Contains('@') ? "Bitte keine E-Mail-Adresse, der Name ist für andere sichtbar."
        : !name.Any(char.IsLetterOrDigit) || !name.All(c => char.IsLetterOrDigit(c) || " .-_'’".Contains(c))
            ? "Erlaubt sind Buchstaben, Ziffern, Leerzeichen, Punkt, Binde- und Unterstrich."
        : WordFilter.Rejects(name) ? "Dieser Name ist in Bookly nicht erlaubt."
        : null;

    /// <summary>"Anna  Berg" and "ANNA BERG" count as the same name.</summary>
    private static string Key(string name) =>
        string.Join(' ', name.Normalize(NormalizationForm.FormKC).ToUpperInvariant()
            .Split(' ', StringSplitOptions.RemoveEmptyEntries));

    private static UseCaseResult<T> Invalid<T>(string field, string message) =>
        UseCaseResult.Invalid<T>(new Dictionary<string, string[]> { [field] = [message] });
}
