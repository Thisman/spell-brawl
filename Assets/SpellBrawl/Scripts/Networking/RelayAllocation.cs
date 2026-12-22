using System;
using System.Threading;
using System.Threading.Tasks;
using Unity.Networking.Transport.Relay;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;

namespace SpellBrawl
{
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    internal static partial class RelayAllocation
    {
        const int Guests = 9;
        static object pending;

        // Called on the Unity thread only when the player selects Relay. Each
        // allocation belongs to a single driver, including during reconnect.
        internal static async Task<(string code, RelayServerData data)> OpenAsync(string joinCode)
        {
            var request = new object();
            if (Interlocked.CompareExchange(ref pending, request, null) != null)
                throw new InvalidOperationException("A Relay request is already in progress.");

            try
            {
                bool host = string.IsNullOrEmpty(joinCode);
                if (!host && string.IsNullOrWhiteSpace(joinCode))
                    throw new ArgumentException("Expected a Relay join code.", nameof(joinCode));

                var exit = Application.exitCancellationToken;
                exit.ThrowIfCancellationRequested();
                if (UnityServices.State != ServicesInitializationState.Initialized)
                {
                    if (string.IsNullOrEmpty(Application.cloudProjectId))
                        throw new InvalidOperationException("Link the project to Unity Cloud to use Relay.");
                    await UnityServices.InitializeAsync();
                    exit.ThrowIfCancellationRequested();
                }

                // IsSignedIn also covers expired credentials. The SDK can
                // renew an expired session with its cached anonymous token.
                var auth = AuthenticationService.Instance;
                if (!auth.IsAuthorized)
                {
                    await auth.SignInAnonymouslyAsync();
                    exit.ThrowIfCancellationRequested();
                }

                var relay = RelayService.Instance;
                if (host)
                {
                    var allocation = await relay.CreateAllocationAsync(Guests);
                    exit.ThrowIfCancellationRequested();
                    string code = await relay.GetJoinCodeAsync(allocation.AllocationId);
                    exit.ThrowIfCancellationRequested();
                    return (code, allocation.ToRelayServerData("wss"));
                }

                string invitation = joinCode.Trim().ToUpperInvariant();
                var joined = await relay.JoinAllocationAsync(invitation);
                exit.ThrowIfCancellationRequested();
                return (invitation, joined.ToRelayServerData("wss"));
            }
            finally
            {
                // A completion from an earlier Play session cannot unlock a
                // newer request when domain reload is disabled.
                Interlocked.CompareExchange(ref pending, null, request);
            }
        }
    }
}
