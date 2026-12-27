namespace Bookly.Core.UseCases;

public enum UseCaseOutcome
{
    Success,
    Invalid,
    NotFound,
    Conflict,
}

public sealed record UseCaseResult<T>
{
    public required UseCaseOutcome Outcome { get; init; }
    public T? Value { get; init; }
    public IReadOnlyDictionary<string, string[]> Errors { get; init; } = new Dictionary<string, string[]>();
}

internal static class UseCaseResult
{
    public static UseCaseResult<T> Success<T>(T value) =>
        new() { Outcome = UseCaseOutcome.Success, Value = value };

    public static UseCaseResult<T> Invalid<T>(IReadOnlyDictionary<string, string[]> errors) =>
        new() { Outcome = UseCaseOutcome.Invalid, Errors = errors };

    public static UseCaseResult<T> NotFound<T>() => new() { Outcome = UseCaseOutcome.NotFound };

    public static UseCaseResult<T> Conflict<T>(string field, string message) =>
        new() { Outcome = UseCaseOutcome.Conflict, Errors = new Dictionary<string, string[]> { [field] = [message] } };
}
