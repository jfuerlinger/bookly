using System.Security.Claims;
using Bookly.Contracts;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server.Circuits;

namespace Bookly.Ui.Security;

/// <summary>
/// The signed-in person, for whom the UI calls the API. An open page lives in a circuit without a
/// reliable HttpContext, so the circuit remembers who opened it.
/// </summary>
public sealed class Visitor(IHttpContextAccessor http, IHostEnvironment environment)
{
    private ClaimsPrincipal? _openedCircuit;

    private ClaimsPrincipal? User => _openedCircuit ?? http.HttpContext?.User;

    /// <summary>Looks around without an account, in a sample library of their own.</summary>
    public bool IsDemo => User?.HasClaim(c => c.Type == OwnLogin.OwnLogin.DemoClaim) == true;

    private string Email =>
        User?.FindFirstValue(CloudflareAccess.EmailClaim)
        ?? (environment.IsDevelopment()
            ? UserHeader.DevelopmentUser
            : throw new InvalidOperationException("Nobody is signed in."));

    public void AddTo(HttpClient client)
    {
        if (User?.FindFirstValue(OwnLogin.OwnLogin.DemoClaim) is { } demo)
        {
            client.DefaultRequestHeaders.Add(UserHeader.Demo, demo);
            return;
        }

        client.DefaultRequestHeaders.Add(UserHeader.Name, UserHeader.Encode(Email));
        if (User?.FindFirstValue(OwnLogin.OwnLogin.SignedInAtClaim) is { } signedInAt)
            client.DefaultRequestHeaders.Add(UserHeader.SignedInAt, signedInAt);
    }

    internal sealed class CircuitWatcher(Visitor visitor, AuthenticationStateProvider authentication) : CircuitHandler
    {
        public override async Task OnCircuitOpenedAsync(Circuit circuit, CancellationToken cancellationToken)
        {
            authentication.AuthenticationStateChanged += OnChanged;
            await RememberAsync(authentication.GetAuthenticationStateAsync());
        }

        public override Task OnCircuitClosedAsync(Circuit circuit, CancellationToken cancellationToken)
        {
            authentication.AuthenticationStateChanged -= OnChanged;
            return Task.CompletedTask;
        }

        private async void OnChanged(Task<AuthenticationState> state) => await RememberAsync(state);

        private async Task RememberAsync(Task<AuthenticationState> state) => visitor._openedCircuit = (await state).User;
    }
}
