using System.Text.RegularExpressions;

namespace Bookly.Client.Verbs;

public enum VerbEffect
{
    Read,
    Add,
    Change,
    Delete,
}

public enum VerbValueKind
{
    Text,
    Integer,
    Number,
    Date,
    Flag,
    Choice,
    /// <summary>Ein ganzes JSON-Dokument; auf der Kommandozeile ein Dateiname.</summary>
    Json,
}

/// <summary>Name as in the API's JSON; the command line shows it in kebab-case.</summary>
public sealed partial record VerbParameter(string Name, string Summary, VerbValueKind Kind = VerbValueKind.Text)
{
    public bool Required { get; init; }
    /// <summary>Written without an option name on the command line.</summary>
    public bool Positional { get; init; }
    public bool Repeatable { get; init; }
    /// <summary>An empty value deletes what is stored.</summary>
    public bool Clearable { get; init; }
    public IReadOnlyList<string> Choices { get; init; } = [];
    public string OptionName { get => field ?? KebabCase(Name); init; }

    private static string KebabCase(string name) => UpperCase().Replace(name, m => "-" + m.Value.ToLowerInvariant());

    [GeneratedRegex("[A-Z]")]
    private static partial Regex UpperCase();
}

/// <summary>
/// One function of the library. The command line and the MCP server are both generated from
/// <see cref="VerbCatalog"/>, so neither can offer something the other does not.
/// </summary>
public sealed record Verb(string Resource, string Action, string Summary)
{
    public required VerbEffect Effect { get; init; }
    /// <summary>Names of the API endpoints that this verb covers.</summary>
    public required IReadOnlyList<string> Endpoints { get; init; }
    public IReadOnlyList<VerbParameter> Parameters { get; init; } = [];
    public required Func<BooklyApi, VerbInput, CancellationToken, Task<object>> ExecuteAsync { get; init; }
    /// <summary>What is about to be deleted, for the confirmation on the command line.</summary>
    public Func<BooklyApi, VerbInput, CancellationToken, Task<string>>? DescribeTargetAsync { get; init; }

    public string CommandName => $"{Resource} {Action}";
    public string ToolName => $"{Resource}_{Action}".Replace('-', '_');
}
