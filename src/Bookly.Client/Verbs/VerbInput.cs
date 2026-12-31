using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Bookly.Client.Verbs;

public sealed class VerbInputException(string message) : Exception(message);

/// <summary>Checked arguments of a verb. Only what the caller stated is present.</summary>
public sealed class VerbInput
{
    private readonly Dictionary<string, JsonNode?> _values = [];

    private VerbInput()
    {
    }

    /// <param name="verb">The verb whose parameters apply.</param>
    /// <param name="texts">Stated values by parameter name.</param>
    /// <param name="label">How the caller knows a parameter, for error messages.</param>
    public static VerbInput FromTexts(
        Verb verb, IReadOnlyDictionary<string, IReadOnlyList<string>> texts, Func<VerbParameter, string> label)
    {
        var input = new VerbInput();
        foreach (var parameter in verb.Parameters)
        {
            if (texts.TryGetValue(parameter.Name, out var values))
                input._values[parameter.Name] = Parse(parameter, values, label(parameter));
            else if (parameter.Required)
                throw new VerbInputException($"{label(parameter)} fehlt.");
        }
        return input;
    }

    public static VerbInput FromJson(Verb verb, IEnumerable<KeyValuePair<string, JsonElement>> arguments)
    {
        var texts = new Dictionary<string, IReadOnlyList<string>>();
        foreach (var (name, value) in arguments)
        {
            var parameter = verb.Parameters.FirstOrDefault(p => p.Name == name)
                ?? throw new VerbInputException($"Unbekannter Parameter: {name}.");
            if (value.ValueKind == JsonValueKind.Null && !parameter.Clearable)
                continue;
            texts[name] = parameter.Kind != VerbValueKind.Json && value.ValueKind == JsonValueKind.Array
                ? [.. value.EnumerateArray().Select(Text)]
                : [Text(value)];
        }
        return FromTexts(verb, texts, p => p.Name);
    }

    public int Id => _values["id"]!.GetValue<int>();

    public JsonNode? this[string name] => _values.GetValueOrDefault(name);

    /// <summary>The stated values as request body, except those that belong in the address.</summary>
    public JsonObject ToBody() => ApplyTo([]);

    /// <summary>Overwrites only the stated values and leaves everything else as the server sent it.</summary>
    public JsonObject ApplyTo(JsonObject target)
    {
        foreach (var (name, value) in _values.Where(v => v.Key != "id"))
            target[name] = value?.DeepClone();
        return target;
    }

    /// <summary>The stated values as query, except those that belong in the path.</summary>
    public string ToQueryString() =>
        _values.Keys.All(k => k == "id")
            ? ""
            : "?" + string.Join("&", _values.Where(v => v.Key != "id")
                .Select(v => $"{v.Key}={Uri.EscapeDataString(v.Value?.ToString() ?? "")}"));

    private static string Text(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Null => "",
        JsonValueKind.String => value.GetString()!,
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",
        _ => value.GetRawText(),
    };

    private static JsonNode? Parse(VerbParameter parameter, IReadOnlyList<string> values, string label)
    {
        if (parameter.Repeatable)
            return new JsonArray([.. values.Where(v => !string.IsNullOrWhiteSpace(v)).Select(v => ParseOne(parameter, v, label))]);
        if (values.Count != 1)
            throw new VerbInputException($"{label} darf nur einmal angegeben werden.");

        var value = values[0];
        if (string.IsNullOrWhiteSpace(value))
        {
            if (parameter.Clearable)
                return null;
            throw new VerbInputException($"{label} darf nicht leer sein.");
        }

        return ParseOne(parameter, value, label);
    }

    private static JsonNode ParseOne(VerbParameter parameter, string value, string label) =>
        parameter.Kind switch
        {
            VerbValueKind.Integer => int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number)
                ? number
                : throw new VerbInputException($"{label} muss eine ganze Zahl sein."),
            VerbValueKind.Number => double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
                && double.IsFinite(number)
                ? number
                : throw new VerbInputException($"{label} muss eine Zahl sein, z. B. 48.23."),
            VerbValueKind.Date => DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _)
                ? value
                : throw new VerbInputException($"{label} muss ein Datum wie 2026-12-24 sein."),
            VerbValueKind.Flag => bool.TryParse(value, out var flag)
                ? flag
                : throw new VerbInputException($"{label} muss true oder false sein."),
            VerbValueKind.Choice => parameter.Choices.FirstOrDefault(c => c.Equals(value, StringComparison.OrdinalIgnoreCase))
                ?? throw new VerbInputException($"{label} muss einer dieser Werte sein: {string.Join(", ", parameter.Choices)}."),
            VerbValueKind.Json => ParseJson(value, label),
            _ => value,
        };

    private static JsonNode ParseJson(string value, string label)
    {
        try
        {
            return JsonNode.Parse(value) as JsonObject
                ?? throw new VerbInputException($"{label} muss ein JSON-Objekt sein.");
        }
        catch (JsonException)
        {
            throw new VerbInputException($"{label} enthält kein gültiges JSON.");
        }
    }
}
