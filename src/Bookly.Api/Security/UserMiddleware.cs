using Bookly.Contracts;
using Bookly.Core.Services;
using Bookly.Core.UseCases;

namespace Bookly.Api.Security;

/// <summary>
/// Every call belongs to a user. The caller has verified the login and proven itself with the
/// internal key, see <see cref="ApiKeyMiddleware"/>, which has to run first.
/// </summary>
internal sealed class UserMiddleware(RequestDelegate next, IConfiguration configuration, IHostEnvironment environment)
{
    private readonly string? _operator = OperatorAccount.GetEmail(configuration, environment);

    public async Task InvokeAsync(HttpContext context, ISignInUseCase signIn, CurrentUser currentUser, DeletedAccounts deleted)
    {
        if (!context.Request.Path.StartsWithSegments("/api"))
        {
            await next(context);
            return;
        }

        var email = context.Request.Headers[UserHeader.Name].FirstOrDefault() is { Length: > 0 } header
            ? UserHeader.Decode(header)
            : environment.IsDevelopment() ? UserHeader.DevelopmentUser : null;

        var normalized = UserEmail.Normalize(email);
        if (deleted.Contains(normalized))
        {
            await RefuseAsync(context, "Dein Konto ist gelöscht. Möchtest du neu beginnen, dann schließ alle Fenster von Bookly "
                + "und warte zwei Minuten.");
            return;
        }

        if (await signIn.ExecuteAsync(email, context.RequestAborted) is not { } user)
        {
            await Results.Problem(
                    detail: $"Der Benutzer fehlt oder ist ungültig ({UserHeader.Name}).",
                    statusCode: StatusCodes.Status400BadRequest)
                .ExecuteAsync(context);
            return;
        }

        if (user.IsSuspended)
        {
            await RefuseAsync(context, "Dein Konto ist gesperrt. Wende dich bitte an den Betreiber.");
            return;
        }

        currentUser.SignIn(user.Id, isOperator: _operator is not null && normalized == _operator);
        await next(context);
    }

    private static Task RefuseAsync(HttpContext context, string detail) =>
        Results.Problem(detail: detail, statusCode: StatusCodes.Status403Forbidden).ExecuteAsync(context);
}
