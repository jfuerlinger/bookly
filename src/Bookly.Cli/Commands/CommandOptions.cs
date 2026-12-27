namespace Bookly.Cli.Commands;

/// <summary>Reads "--name value" pairs; a name may occur more than once.</summary>
public sealed class CommandOptions(IReadOnlyList<string> args)
{
    public string? Get(string name) => GetAll(name).LastOrDefault();

    public IEnumerable<string> GetAll(string name)
    {
        for (var i = 0; i < args.Count - 1; i++)
            if (args[i] == name)
                yield return args[++i];
    }

    public int GetInt(string name, int fallback) =>
        int.TryParse(Get(name), out var value) ? value : fallback;

    /// <summary>False when the option is present but not a valid value.</summary>
    public bool TryGetEnum<TEnum>(string name, out TEnum? value) where TEnum : struct, Enum
    {
        value = null;
        if (Get(name) is not { } text)
            return true;
        if (int.TryParse(text, out _) || !Enum.TryParse<TEnum>(text, ignoreCase: true, out var parsed))
            return false;
        value = parsed;
        return true;
    }
}
