using Bookly.Client.Verbs;

namespace Bookly.Cli;

/// <summary>Arguments of one verb, split into its own values and the options every verb has.</summary>
internal sealed record CommandLine
{
    public Dictionary<string, IReadOnlyList<string>> Values { get; } = [];
    public OutputFormat Format { get; private set; } = OutputFormat.Table;
    public string? File { get; private set; }
    public bool Force { get; private set; }

    public static CommandLine Parse(Verb verb, IReadOnlyList<string> args)
    {
        var line = new CommandLine();
        var positional = new Queue<VerbParameter>(verb.Parameters.Where(p => p.Positional));
        var optionsEnded = false;

        for (var i = 0; i < args.Count; i++)
        {
            var arg = args[i];
            if (arg == "--" && !optionsEnded)
            {
                optionsEnded = true;
            }
            else if (optionsEnded || !arg.StartsWith("--", StringComparison.Ordinal))
            {
                if (!positional.TryDequeue(out var parameter))
                    throw new CliException($"Unerwartete Angabe: {arg}. Texte mit Leerzeichen gehören in Anführungszeichen.");
                line.Add(parameter, arg);
            }
            else
            {
                var separator = arg.IndexOf('=');
                var name = separator < 0 ? arg[2..] : arg[2..separator];
                line.ReadOption(verb, name, separator < 0 ? null : arg[(separator + 1)..], args, ref i);
            }
        }

        return line;
    }

    private void ReadOption(Verb verb, string name, string? inlineValue, IReadOnlyList<string> args, ref int index)
    {
        var parameter = verb.Parameters.FirstOrDefault(p => !p.Positional && p.OptionName == name);
        if (parameter?.Kind == VerbValueKind.Flag)
        {
            Add(parameter, inlineValue ?? "true");
            return;
        }
        if (name == "force" && verb.Effect == VerbEffect.Delete)
        {
            Force = true;
            return;
        }
        if (parameter is null && name is not ("output" or "file"))
            throw new CliException($"Unbekannte Option: --{name}. Hilfe: bookly {verb.CommandName} --help");

        var value = inlineValue
            ?? (++index < args.Count ? args[index] : throw new CliException($"Nach --{name} fehlt der Wert."));

        if (parameter is not null)
            Add(parameter, value);
        else if (name == "file")
            File = value;
        else
            Format = ParseFormat(value);
    }

    private void Add(VerbParameter parameter, string value) =>
        Values[parameter.Name] = [.. Values.GetValueOrDefault(parameter.Name, []), value];

    private static OutputFormat ParseFormat(string value) => value.ToLowerInvariant() switch
    {
        "table" => OutputFormat.Table,
        "json" => OutputFormat.Json,
        "csv" => OutputFormat.Csv,
        _ => throw new CliException("--output muss table, json oder csv sein."),
    };
}
