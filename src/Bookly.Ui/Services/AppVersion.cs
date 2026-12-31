using System.Reflection;

namespace Bookly.Ui.Services;

/// <summary>Tells which commit is running, so that a deployment can be checked from outside.</summary>
public static class AppVersion
{
    /// <summary>Null for builds that do not know their commit.</summary>
    public static string? Revision { get; } = Short(
        typeof(AppVersion).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);

    internal static string? Short(string? version) =>
        version?.Split('+') is [_, { Length: >= 7 } commit] ? commit[..7] : null;
}
