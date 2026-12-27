using System.Security.Cryptography;
using System.Text;

namespace Bookly.Contracts;

public interface IHasCover
{
    int Id { get; }
    string Title { get; }

    /// <summary>
    /// Adresse des gespeicherten Covers in Bookly selbst, null ohne Cover. Die Version ändert sich mit
    /// dem Bild, daher darf ein Browser es unbegrenzt behalten.
    /// </summary>
    string? CoverPath { get; }

    static string? PathFor(int bookId, string? sourceUrl) =>
        sourceUrl is null
            ? null
            : $"/covers/{bookId}?v={Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(sourceUrl)))[..12]}";
}
