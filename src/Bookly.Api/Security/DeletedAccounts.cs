using Microsoft.Extensions.Caching.Memory;

namespace Bookly.Api.Security;

/// <summary>
/// The first call of an address creates its account. Pages that are still open somewhere keep calling, and
/// would bring a deleted account back at once. So an address stays locked until it has been quiet for a while.
/// </summary>
internal sealed class DeletedAccounts(IMemoryCache cache)
{
    private static readonly TimeSpan QuietTime = TimeSpan.FromMinutes(2);

    public void Add(string email) =>
        cache.Set(Key(email), true, new MemoryCacheEntryOptions { SlidingExpiration = QuietTime });

    public bool Contains(string? email) => email is not null && cache.TryGetValue(Key(email), out _);

    private static string Key(string email) => $"deleted:{email}";
}
