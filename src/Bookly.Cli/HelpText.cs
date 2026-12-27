using System.Text;
using Bookly.Client.Verbs;

namespace Bookly.Cli;

internal static class HelpText
{
    public static string Overview()
    {
        var help = new StringBuilder("""
            Bookly auf der Kommandozeile

            Aufruf: bookly <bereich> <befehl> [Angaben] [Optionen]

            """);

        foreach (var resource in VerbCatalog.All.GroupBy(v => v.Resource))
            help.Append('\n').Append(Rows(resource.Select(v => (v.CommandName, v.Summary))));

        help.Append('\n').Append(Rows(
        [
            ("login <adresse>", "Bei einem Bookly-Server anmelden, die Adresse wird gemerkt"),
            ("logout", "Anmeldung auf diesem Gerät vergessen"),
            ("mcp", "MCP-Server für KI-Assistenten starten (stdio)"),
        ]));

        return help.Append("""

            Hilfe zu einem Befehl: bookly <bereich> <befehl> --help
            Umgebungsvariablen: BOOKLY_SERVER (Adresse), BOOKLY_API_KEY und BOOKLY_USER (Schlüssel und
            E-Mail-Adresse des Benutzers für direkten API-Zugriff)
            """).ToString();
    }

    public static string For(Verb verb)
    {
        var positional = verb.Parameters.Where(p => p.Positional).ToList();
        var options = verb.Parameters.Where(p => !p.Positional)
            .Select(p => ($"--{p.OptionName}{ValueHint(p)}", Describe(p)))
            .Append(("--output <format>", "table (Standard), json oder csv"))
            .Append(("--file <datei>", "Ergebnis in eine Datei schreiben"));
        if (verb.Effect == VerbEffect.Delete)
            options = options.Append(("--force", "Ohne Rückfrage löschen"));

        var help = new StringBuilder(verb.Summary).Append("\n\n")
            .Append("Aufruf: bookly ").Append(verb.CommandName)
            .Append(string.Concat(positional.Select(p => $" <{p.OptionName}>")))
            .Append(string.Concat(verb.Parameters.Where(p => p is { Positional: false, Required: true })
                .Select(p => $" --{p.OptionName}{ValueHint(p)}")))
            .Append(" [Optionen]\n");
        if (positional.Count > 0)
            help.Append('\n').Append(Rows(positional.Select(p => ($"<{p.OptionName}>", Describe(p)))));
        return help.Append('\n').Append(Rows(options)).ToString().TrimEnd();
    }

    private static string Describe(VerbParameter parameter)
    {
        var summary = parameter.Kind == VerbValueKind.Json
            ? parameter.Summary + ", als Datei oder - für die Standardeingabe"
            : parameter.Summary;
        return parameter.Choices.Count > 0 ? $"{summary} ({string.Join(", ", parameter.Choices)})" : summary;
    }

    private static string ValueHint(VerbParameter parameter) => parameter.Kind switch
    {
        VerbValueKind.Flag => "",
        VerbValueKind.Integer or VerbValueKind.Number => " <zahl>",
        VerbValueKind.Date => " <jjjj-mm-tt>",
        VerbValueKind.Choice => " <wert>",
        _ => " <text>",
    };

    private static string Rows(IEnumerable<(string Left, string Right)> rows)
    {
        var list = rows.ToList();
        var width = list.Max(r => r.Left.Length);
        return string.Concat(list.Select(r => $"  {r.Left.PadRight(width)}  {r.Right}\n"));
    }
}
