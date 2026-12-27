using Bookly.Core.UseCases;

namespace Bookly.Api.Endpoints;

internal static class UseCaseResults
{
    public static IResult ToResult<T>(UseCaseResult<T> result) => result.Outcome switch
    {
        UseCaseOutcome.Success => Results.Ok(result.Value),
        UseCaseOutcome.NotFound => Results.NotFound(),
        UseCaseOutcome.Conflict => Results.ValidationProblem(
            new Dictionary<string, string[]>(result.Errors), statusCode: StatusCodes.Status409Conflict),
        _ => Results.ValidationProblem(new Dictionary<string, string[]>(result.Errors)),
    };

    public static IResult OkOrNotFound<T>(T? value) where T : class =>
        value is null ? Results.NotFound() : Results.Ok(value);

    public static IResult NoContentOrNotFound(bool done) => done ? Results.NoContent() : Results.NotFound();
}
