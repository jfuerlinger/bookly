using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace Bookly.Ui.Security.OwnLogin;

/// <summary>
/// Programs that people have allowed in, next to the other keys of the UI. Losing it only means that
/// programs have to sign in again, so there are no migrations: a new schema gets a new file name.
/// </summary>
internal sealed class OAuthStore(DbContextOptions<OAuthStore> options) : DbContext(options)
{
    public const string FileName = "oauth-1.db";
}

internal static class OAuthKeys
{
    /// <summary>Created at the first start and readable only by the application.</summary>
    public static SecurityKey LoadOrCreate(string directory, string name)
    {
        var path = Path.Combine(directory, $"{name}.pem");
        var rsa = RSA.Create(3072);
        if (File.Exists(path))
        {
            rsa.ImportFromPem(File.ReadAllText(path));
        }
        else
        {
            var file = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
            if (!OperatingSystem.IsWindows())
                file.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            using var writer = new StreamWriter(path, file);
            writer.Write(rsa.ExportPkcs8PrivateKeyPem());
        }
        return new RsaSecurityKey(rsa);
    }
}
