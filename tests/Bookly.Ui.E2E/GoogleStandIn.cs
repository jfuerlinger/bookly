using System.Buffers.Text;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Web;

namespace Bookly.Ui.E2E;

/// <summary>Confirms every login as Anna, so that a browser gets behind the login without a Google account.</summary>
internal sealed class GoogleStandIn : IDisposable
{
    /// <summary>The UI needs this address as Login:GoogleAuthority.</summary>
    public const string Address = "http://localhost:5046";

    private readonly HttpListener _listener = new();
    private readonly RSA _key = RSA.Create(2048);
    private string? _nonce;
    private string? _client;

    public GoogleStandIn()
    {
        _listener.Prefixes.Add(Address + "/");
        _listener.Start();
        _ = AnswerAsync();
    }

    public void Dispose()
    {
        _listener.Close();
        _key.Dispose();
    }

    private async Task AnswerAsync()
    {
        try
        {
            while (true)
                await AnswerAsync(await _listener.GetContextAsync());
        }
        catch (Exception e) when (e is HttpListenerException or ObjectDisposedException)
        {
            // Closed at the end of the test
        }
    }

    private async Task AnswerAsync(HttpListenerContext context)
    {
        var query = HttpUtility.ParseQueryString(context.Request.Url!.Query);
        switch (context.Request.Url.AbsolutePath)
        {
            case "/auth":
                (_nonce, _client) = (query["nonce"], query["client_id"]);
                context.Response.Redirect($"{query["redirect_uri"]}?code=abc&state={Uri.EscapeDataString(query["state"]!)}");
                context.Response.Close();
                return;
            case "/token":
                await SendAsync(context, new { access_token = "x", token_type = "Bearer", id_token = IdToken() });
                return;
            case "/keys":
                var key = _key.ExportParameters(includePrivateParameters: false);
                await SendAsync(context, new
                {
                    keys = new[] { new { kty = "RSA", kid = "1", use = "sig", alg = "RS256", n = Base64Url.EncodeToString(key.Modulus), e = Base64Url.EncodeToString(key.Exponent) } },
                });
                return;
            default:
                await SendAsync(context, new
                {
                    issuer = Address, authorization_endpoint = Address + "/auth", token_endpoint = Address + "/token", jwks_uri = Address + "/keys",
                });
                return;
        }
    }

    private string IdToken()
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var content = Encode(new { alg = "RS256", kid = "1", typ = "JWT" }) + "." + Encode(new
        {
            iss = Address, aud = _client, sub = "1", iat = now, exp = now + 300, nonce = _nonce, email = "anna@example.com", email_verified = true,
        });
        return content + "." + Base64Url.EncodeToString(
            _key.SignData(Encoding.ASCII.GetBytes(content), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
    }

    private static string Encode<T>(T value) => Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(value));

    private static async Task SendAsync<T>(HttpListenerContext context, T value)
    {
        context.Response.ContentType = "application/json";
        await context.Response.OutputStream.WriteAsync(JsonSerializer.SerializeToUtf8Bytes(value));
        context.Response.Close();
    }
}
