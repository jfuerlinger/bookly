namespace Bookly.Contracts;

/// <summary>
/// Header, mit dem ein Client der API sagt, für welchen Benutzer er anfragt.
/// Die API glaubt ihm nur zusammen mit dem internen Schlüssel.
/// </summary>
public static class UserHeader
{
    public const string Name = "X-Bookly-User";

    /// <summary>In der Entwicklungsumgebung gibt es keine Anmeldung, dort gehört alles diesem Benutzer.</summary>
    public const string DevelopmentUser = "entwicklung@bookly.local";

    /// <summary>Header dürfen nur ASCII enthalten, E-Mail-Adressen auch Umlaute.</summary>
    public static string Encode(string email) => Uri.EscapeDataString(email);

    public static string Decode(string value) => Uri.UnescapeDataString(value);
}
