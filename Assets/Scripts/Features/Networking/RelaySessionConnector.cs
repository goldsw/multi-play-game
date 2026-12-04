using System;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;

namespace MushroomSurvival
{
    public sealed class RelaySessionConnector : ISessionConnector
    {
        private ISession session;
        private readonly string profile;

        public RelaySessionConnector(string authenticationProfile = "default")
        {
            profile = authenticationProfile;
        }

        public async Task<string> CreateAsync()
        {
            await AuthenticateAsync();
            session = await MultiplayerService.Instance.CreateSessionAsync(
                new SessionOptions { MaxPlayers = LobbySettings.PlayerCount }
                    .WithRelayNetwork());
            return session.Code;
        }

        public async Task JoinAsync(string code)
        {
            await AuthenticateAsync();
            try
            {
                session = await MultiplayerService.Instance.JoinSessionByCodeAsync(code);
            }
            catch (SessionException exception) when (Refusal(exception).Length > 0)
            {
                throw new JoinRejectedException(Refusal(exception), exception);
            }
        }

        // A closed room is refused by the service before any connection to the host is made. The service has no
        // error code of its own for this, only its message.
        private static string Refusal(SessionException exception)
        {
            var message = exception.Message ?? "";
            if (message.IndexOf("locked", StringComparison.OrdinalIgnoreCase) >= 0)
                return ConnectionRejection.MatchInProgress;
            return message.IndexOf("is full", StringComparison.OrdinalIgnoreCase) >= 0
                ? ConnectionRejection.RoomFull : "";
        }

        // Without this a player joining a running match would be refused by the host only after the SDK had started
        // the network, which the SDK then reports as an exception of its own that nobody can catch.
        public async Task SetJoinableAsync(bool joinable)
        {
            if (session == null || !session.IsHost)
                return;
            var host = session.AsHost();
            host.IsLocked = !joinable;
            await host.SavePropertiesAsync();
        }

        public async Task LeaveAsync()
        {
            var previousSession = session;
            session = null;
            if (previousSession != null)
            {
                if (previousSession.IsHost)
                    await previousSession.AsHost().DeleteAsync();
                else
                    await previousSession.LeaveAsync();
            }
        }

        private async Task AuthenticateAsync()
        {
            await UnityServices.InitializeAsync(new InitializationOptions().SetProfile(profile));
            if (!AuthenticationService.Instance.IsSignedIn)
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }
    }
}
