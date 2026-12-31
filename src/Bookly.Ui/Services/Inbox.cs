namespace Bookly.Ui.Services;

/// <summary>What waits for the user, shown in the navigation of every page.</summary>
public sealed class Inbox(LibraryClient library)
{
    public event Action? Changed;

    public int UnreadMessages { get; private set; }
    public int FriendRequests { get; private set; }
    public int OpenReports { get; private set; }

    private bool? _showWelcomeTour;

    /// <summary>Asks the API only once per open page, so the library does not wait for it again.</summary>
    public async Task<bool> ShouldShowWelcomeTourAsync() =>
        _showWelcomeTour ??= (await library.GetProfileAsync()).Value?.ShowWelcomeTour ?? false;

    /// <summary>From now on the library opens directly, even if saving fails.</summary>
    public async Task FinishWelcomeTourAsync()
    {
        _showWelcomeTour = false;
        await library.SetWelcomeTourAsync(show: false);
    }

    public async Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        // On failure the last known numbers stay
        if ((await library.GetProfileAsync(cancellationToken)).Value is not { } profile
            || (profile.UnreadMessages, profile.FriendRequests, profile.OpenReports) == (UnreadMessages, FriendRequests, OpenReports))
            return;

        (UnreadMessages, FriendRequests, OpenReports) = (profile.UnreadMessages, profile.FriendRequests, profile.OpenReports);
        Changed?.Invoke();
    }
}
