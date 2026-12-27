using System.Collections.Concurrent;
using Bookly.Core.Models;

namespace Bookly.Core.Services;

/// <summary>
/// Keeps the load on Amazon low: remembers answers, spaces requests and stays away for a while
/// after a block. Shared by all lookups of the process, hence a singleton.
/// </summary>
public sealed class AmazonAccess(TimeProvider time)
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(3);
    // Somebody is waiting for the scan result, so a longer queue is answered by the other catalogs.
    private static readonly TimeSpan LongestWait = TimeSpan.FromSeconds(6);
    private static readonly TimeSpan KeepHits = TimeSpan.FromDays(7);
    private static readonly TimeSpan KeepMisses = TimeSpan.FromDays(1);

    private readonly ConcurrentDictionary<string, (BookMetadata? Metadata, DateTimeOffset Expires)> _answers = new();
    private readonly Lock _lock = new();
    private DateTimeOffset _nextTurn;
    private DateTimeOffset _pausedUntil;

    public bool IsPaused
    {
        get
        {
            lock (_lock)
                return time.GetUtcNow() < _pausedUntil;
        }
    }

    public bool TryGetCached(string isbn, out BookMetadata? metadata)
    {
        var found = _answers.TryGetValue(isbn, out var answer) && time.GetUtcNow() < answer.Expires;
        metadata = found ? answer.Metadata : null;
        return found;
    }

    public void Remember(string isbn, BookMetadata? metadata)
    {
        var now = time.GetUtcNow();
        foreach (var expired in _answers.Where(a => a.Value.Expires <= now))
            _answers.TryRemove(expired);

        _answers[isbn] = (metadata, now + (metadata is null ? KeepMisses : KeepHits));
    }

    public void Pause(TimeSpan duration)
    {
        lock (_lock)
        {
            var until = time.GetUtcNow() + duration;
            if (until > _pausedUntil)
                _pausedUntil = until;
        }
    }

    /// <summary>False if the queue is too long and Amazon should be skipped for this lookup.</summary>
    public async Task<bool> WaitForTurnAsync(CancellationToken cancellationToken)
    {
        TimeSpan wait;
        lock (_lock)
        {
            var now = time.GetUtcNow();
            var turn = _nextTurn > now ? _nextTurn : now;
            wait = turn - now;
            if (wait > LongestWait)
                return false;
            _nextTurn = turn + Interval;
        }

        if (wait > TimeSpan.Zero)
            await Task.Delay(wait, time, cancellationToken);
        return true;
    }
}
