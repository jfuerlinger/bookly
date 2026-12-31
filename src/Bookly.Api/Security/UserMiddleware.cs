using System.Globalization;
using Bookly.Api.Demo;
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

    private static readonly TimeSpan NewAccountTime = TimeSpan.FromMinutes(10);

    public async Task InvokeAsync(
        HttpContext context, ISignInUseCase signIn, CurrentUser currentUser, DeletedAccounts deleted, DemoVisit demo, TimeProvider time)
    {
        if (!context.Request.Path.StartsWithSegments("/api"))
        {
            await next(context);
            return;
        }

        var email = demo.IsActive ? DemoSamples.Email : context.Request.Headers[UserHeader.Name].FirstOrDefault() is { Length: > 0 } header
            ? UserHeader.Decode(header)
            : environment.IsDevelopment() ? UserHeader.DevelopmentUser : null;

        var normalized = UserEmail.Normalize(email);
        if (deleted.Contains(normalized))
        {
            await RefuseAsync(context, "Dein Konto ist gelöscht. Möchtest du neu beginnen, dann schließ alle Fenster von Bookly "
                + "und warte zwei Minuten.");
            return;
        }

        var signedInAt = context.Request.Headers[UserHeader.SignedInAt].FirstOrDefault();
        var isFresh = signedInAt is null
            || (long.TryParse(signedInAt, CultureInfo.InvariantCulture, out var seconds)
                && seconds > time.GetUtcNow().Subtract(NewAccountTime).ToUnixTimeSeconds());
        if (await signIn.ExecuteAsync(email, isFresh, context.RequestAborted) is not { } user)
        {
            if (normalized is not null)
            {
                await RefuseAsync(context, "Dieses Konto gibt es nicht mehr. Melde dich im Profil ab und dann neu an.");
                return;
            }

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
