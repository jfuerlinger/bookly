using System.Text.Encodings.Web;
using System.Text.Json;

namespace Bookly.Client;

public static class BooklyJson
{
    /// <summary>Same names as the API. Never embedded in HTML, so umlauts stay readable.</summary>
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        WriteIndented = true,
    };
}
