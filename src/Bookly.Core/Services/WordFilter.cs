using System.Globalization;
using System.Text;

namespace Bookly.Core.Services;

/// <summary>
/// Rejects unmistakably abusive words where others would read them. It only stops the obvious;
/// everything that depends on the context is up to reports and the operator.
/// </summary>
public static class WordFilter
{
    public const string Message = "Der Text enthält ein Wort, das in Bookly nicht erlaubt ist.";

    // Whole words. Harmless words that merely contain one of them ("Scunthorpe") must pass.
    private static readonly HashSet<string> Words = new(StringComparer.Ordinal)
    {
        "arschficker", "arschloch", "dreckskanake", "drecksau", "fickdich", "ficker", "fotze", "fotzen", "hurenkind",
        "hurensohn", "hurensöhne", "kanake", "kanaken", "kinderficker", "missgeburt", "neger", "nigger", "niggers", "nigga",
        "nutte", "nutten", "schlampe", "schlampen", "schwuchtel", "schwuchteln", "spasti", "tschusch", "tschuschen", "untermensch",
        "untermenschen", "wichser", "judensau", "siegheil", "heilhitler", "asshole", "cunt", "cunts", "faggot", "faggots",
        "kike", "motherfucker", "retard", "slut", "sluts", "whore", "whores", "kinderporno", "kinderpornos", "childporn",
    };

    private static readonly string[] Phrases =
        ["fick dich", "sieg heil", "heil hitler", "child porn", "kill yourself", "bring dich um", "vergas dich"];

    public static bool Rejects(params IEnumerable<string?> texts) => texts.Any(Rejects);

    private static bool Rejects(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return false;

        var words = Split(text);
        return words.Any(Words.Contains)
            || Phrases.Any(phrase => $" {string.Join(' ', words)} ".Contains($" {phrase} ", StringComparison.Ordinal))
            // "f o t z e": single letters in a row count as one word
            || SpelledOut(words).Any(Words.Contains);
    }

    private static List<string> Split(string text)
    {
        var words = new List<string>();
        var word = new StringBuilder();
        foreach (var c in text.Normalize(NormalizationForm.FormKC).ToLower(CultureInfo.InvariantCulture))
        {
            var letter = c switch { '0' => 'o', '1' => 'i', '3' => 'e', '4' or '@' => 'a', '5' or '$' => 's', _ => c };
            if (char.IsLetter(letter))
            {
                word.Append(letter);
            }
            else if (word.Length > 0 && CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.Format)
            {
                words.Add(word.ToString());
                word.Clear();
            }
        }
        if (word.Length > 0)
            words.Add(word.ToString());
        return words;
    }

    private static IEnumerable<string> SpelledOut(List<string> words)
    {
        var letters = new StringBuilder();
        foreach (var word in words.Append("  "))
        {
            if (word.Length == 1)
            {
                letters.Append(word);
                continue;
            }
            if (letters.Length > 0)
                yield return letters.ToString();
            letters.Clear();
        }
    }
}
