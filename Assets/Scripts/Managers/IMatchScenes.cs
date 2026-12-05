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
        // Local clean up after the connection is gone.
        Task UnloadAsync();
        // Host only: unloads the scene on every peer. False if that was not possible.
        Task<bool> UnloadForAllAsync();
    }

    public interface IResultSceneLoader : IDisposable
    {
        bool TryLoad(out string error);
        Task UnloadAsync();
        Task<bool> UnloadForAllAsync();
    }

    public interface IMatchArena
    {
        MatchPlayerStateManager MatchState { get; }
        void SpawnPlayers(NetworkManager manager, SessionNetworkState state, IReadOnlyList<ulong> participants);
        bool AllPlayersReady(NetworkManager manager, IReadOnlyList<ulong> participants);
    }
}
