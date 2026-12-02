using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Netcode;

namespace MushroomSurvival
{
    // What the session needs from the match and result scenes. Features implement these, so the session
    // never depends on how a scene is loaded or composed.
    public interface IMatchSceneLoader : IDisposable
    {
        event Action<SceneEvent> LoadCompleted;
        void Observe();
        bool TryLoad(out string error);
        IMatchArena FindArena();
        Task UnloadAsync();
    }

    public interface IResultSceneLoader : IDisposable
    {
        bool TryLoad(out string error);
        Task UnloadAsync();
    }

    public interface IMatchArena
    {
        MatchPlayerStateManager MatchState { get; }
        void SpawnPlayers(NetworkManager manager, SessionNetworkState state, IReadOnlyList<ulong> participants);
        bool AllPlayersReady(NetworkManager manager, IReadOnlyList<ulong> participants);
    }
}
