namespace Bookly.Contracts;

/// <summary>
/// Header, mit dem ein Client der API sagt, für welchen Benutzer er anfragt.
/// Die API glaubt ihm nur zusammen mit dem internen Schlüssel.
/// </summary>
public static class UserHeader
{
    public const string Name = "X-Bookly-User";

    /// <summary>
    /// Wann sich der Benutzer angemeldet hat, in Sekunden seit 1970. Nur kurz danach darf ein Konto entstehen,
    /// sonst brächte eine alte Anmeldung ein gelöschtes Konto zurück. Fehlt bei Anmeldungen ohne diese Angabe.
    /// </summary>
    public const string SignedInAt = "X-Bookly-Signed-In-At";

    /// <summary>
    /// Statt <see cref="Name"/>: Kennung eines Besuchers ohne Anmeldung. Er arbeitet in einer eigenen
    /// Beispielbibliothek im Arbeitsspeicher und kommt mit den Daten der Benutzer nie in Berührung.
    /// </summary>
    public const string Demo = "X-Bookly-Demo";

    /// <summary>In der Entwicklungsumgebung gibt es keine Anmeldung, dort gehört alles diesem Benutzer.</summary>
    public const string DevelopmentUser = "entwicklung@bookly.local";

    /// <summary>Header dürfen nur ASCII enthalten, E-Mail-Adressen auch Umlaute.</summary>
    public static string Encode(string email) => Uri.EscapeDataString(email);

    public static string Decode(string value) => Uri.UnescapeDataString(value);
}
