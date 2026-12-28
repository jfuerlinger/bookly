namespace Bookly.Ui.Security;

/// <summary>How people sign in here. Without a login (development) there is nothing to sign out of.</summary>
public sealed record LoginMode(string? SignOutUrl)
{
    /// <summary>Exactly one way is active. Without any, the library would be open to everybody.</summary>
    internal static void Add(WebApplicationBuilder builder)
    {
        var access = builder.Configuration.GetSection(CloudflareAccessOptions.SectionName).Get<CloudflareAccessOptions>()
            ?? new CloudflareAccessOptions();
        var own = builder.Configuration.GetSection(OwnLogin.OwnLoginOptions.SectionName).Get<OwnLogin.OwnLoginOptions>()
            ?? new OwnLogin.OwnLoginOptions();

        // Access in front would ask first anyway, so the own login takes over only when Access is gone
        if (access.IsConfigured)
        {
            CloudflareAccess.Add(builder, access);
            builder.Services.AddSingleton(new LoginMode("cdn-cgi/access/logout"));
        }
        else if (own.IsConfigured)
        {
            OwnLogin.OwnLogin.Add(builder, own);
            builder.Services.AddSingleton(new LoginMode(OwnLogin.LoginPages.SignOutPath.TrimStart('/')));
        }
        else if (builder.Environment.IsDevelopment())
        {
            builder.Services.AddAuthentication();
            builder.Services.AddAuthorization();
            builder.Services.AddSingleton(new LoginMode(SignOutUrl: null));
        }
        else
        {
            throw new InvalidOperationException(
                $"Es fehlt eine Anmeldung: entweder {OwnLogin.OwnLoginOptions.SectionName}:PublicUrl, :GoogleClientId und "
                + $":GoogleClientSecret oder {CloudflareAccessOptions.SectionName}:TeamDomain und :Audience müssen gesetzt sein. "
                + "Ohne sie wäre die Bibliothek für jeden offen.");
        }
    }
}
