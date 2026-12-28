using System.Net.Mail;
using Bookly.Core.Data;
using Bookly.Core.Entities;
using Bookly.Core.Services;
using Microsoft.EntityFrameworkCore;

namespace Bookly.Core.UseCases;

public sealed class SignInUseCase(BooklyDbContext dbContext, TimeProvider timeProvider) : ISignInUseCase
{
    public async Task<SignedInUser?> ExecuteAsync(
        string? email, bool createIfMissing = true, CancellationToken cancellationToken = default)
    {
        if (UserEmail.Normalize(email) is not { } normalized)
            return null;

        if (await FindAsync(normalized, cancellationToken) is { } known)
            return known;
        if (!createIfMissing)
            return null;

        var user = new User { Email = normalized, CreatedAtUtc = timeProvider.GetUtcNow().UtcDateTime };
        dbContext.Users.Add(user);
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return new SignedInUser(user.Id, IsSuspended: false);
        }
        catch (DbUpdateException)
        {
            // A page starts several requests at once: the unique index lets only one create the user.
            dbContext.ChangeTracker.Clear();
            return await FindAsync(normalized, cancellationToken) ?? throw new InvalidOperationException("The user could not be created.");
        }
    }

    private Task<SignedInUser?> FindAsync(string email, CancellationToken cancellationToken) =>
        dbContext.Users.Where(u => u.Email == email)
            .Select(u => (SignedInUser?)new SignedInUser(u.Id, u.SuspendedAtUtc != null)).FirstOrDefaultAsync(cancellationToken);
}

public sealed class AssignFirstOwnerUseCase(BooklyDbContext dbContext) : IAssignFirstOwnerUseCase
{
    public async Task ExecuteAsync(string? email, CancellationToken cancellationToken = default)
    {
        var withoutOwner = await dbContext.Users.FirstOrDefaultAsync(u => u.Email == null, cancellationToken);
        if (withoutOwner is null)
            return;

        withoutOwner.Email = UserEmail.Normalize(email) ?? throw new InvalidOperationException(
            "Es gibt Bücher aus der Zeit vor den Benutzern. Users:FirstOwner muss die E-Mail-Adresse nennen, der sie gehören.");
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed class DeleteAccountUseCase(BooklyDbContext dbContext, CurrentUser user) : IDeleteAccountUseCase
{
    public async Task<string> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        // Books, covers, chats and everything else go along by foreign key
        var account = await dbContext.Users.SingleAsync(u => u.Id == user.Id, cancellationToken);
        dbContext.Users.Remove(account);
        await dbContext.SaveChangesAsync(cancellationToken);
        return account.Email!;
    }
}

public static class UserEmail
{
    /// <summary>Null if this is no plain address.</summary>
    public static string? Normalize(string? email)
    {
        var text = email?.Trim().ToLowerInvariant();
        return text?.Length <= UserLimits.Email && MailAddress.TryCreate(text, out var address) && address.Address == text
            ? text
            : null;
    }
}
