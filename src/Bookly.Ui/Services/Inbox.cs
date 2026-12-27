namespace Bookly.Ui.Services;

/// <summary>What waits for the user, shown in the navigation of every page.</summary>
public sealed class Inbox(LibraryClient library)
{
    public event Action? Changed;

    public int UnreadMessages { get; private set; }
    public int FriendRequests { get; private set; }

    public async Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        // On failure the last known numbers stay
        if ((await library.GetProfileAsync(cancellationToken)).Value is not { } profile
            || (profile.UnreadMessages, profile.FriendRequests) == (UnreadMessages, FriendRequests))
            return;

        (UnreadMessages, FriendRequests) = (profile.UnreadMessages, profile.FriendRequests);
        Changed?.Invoke();
    }
}
