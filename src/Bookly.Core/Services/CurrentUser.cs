namespace Bookly.Core.Services;

/// <summary>The user on whose behalf the current request runs.</summary>
public sealed class CurrentUser
{
    private int? _id;

    /// <summary>Fails without a user, so that a forgotten check never opens foreign libraries.</summary>
    public int Id => _id ?? throw new InvalidOperationException("No user is signed in.");

    public void SignIn(int id) => _id = id;
}
