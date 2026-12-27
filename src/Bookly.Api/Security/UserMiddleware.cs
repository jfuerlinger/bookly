using Bookly.Contracts;
using Bookly.Core.Services;
using Bookly.Core.UseCases;

namespace Bookly.Api.Security;

/// <summary>
/// Every call belongs to a user. The caller has verified the login and proven itself with the
/// internal key, see <see cref="ApiKeyMiddleware"/>, which has to run first.
/// </summary>
internal sealed class UserMiddleware(RequestDelegate next, IHostEnvironment environment)
{
    public async Task InvokeAsync(HttpContext context, ISignInUseCase signIn, CurrentUser currentUser)
    {
        if (!context.Request.Path.StartsWithSegments("/api"))
        {
            await next(context);
            return;
        }

        var email = context.Request.Headers[UserHeader.Name].FirstOrDefault() is { Length: > 0 } header
            ? UserHeader.Decode(header)
            : environment.IsDevelopment() ? UserHeader.DevelopmentUser : null;

        if (await signIn.ExecuteAsync(email, context.RequestAborted) is not { } id)
        {
            await Results.Problem(
                    detail: $"Der Benutzer fehlt oder ist ungültig ({UserHeader.Name}).",
                    statusCode: StatusCodes.Status400BadRequest)
                .ExecuteAsync(context);
            return;
        }

        currentUser.SignIn(id);
        await next(context);
    }
}
