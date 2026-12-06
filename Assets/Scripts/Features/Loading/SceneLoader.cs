using Unity.Netcode;
using UnityEngine.SceneManagement;

namespace MushroomSurvival.Loading
{
    /// <summary>
    /// The one entry point to load a scene behind the loading screen. Not to be confused with
    /// <see cref="InGameSceneLoader"/> and <see cref="ResultSceneLoader"/>, which know the match flow and
    /// call this to start their host-driven network load.
    /// <list type="bullet">
    /// <item>No network session: the scene is loaded locally and the loading screen covers it until it is ready.</item>
    /// <item>A network session (host only): the load goes through the Netcode scene manager so every peer follows.
    /// The screen itself is raised by <see cref="LoadingScreen"/>, which watches the Netcode scene events on every
    /// peer, so guests are covered too without ever calling this.</item>
    /// </list>
    /// Never load the lobby scene or use <see cref="LoadSceneMode.Single"/> with a scene that must stay; the loading
    /// screen never becomes the active scene.
    /// </summary>
    public static class SceneLoader
    {
        /// <summary>Loads <paramref name="sceneName"/> behind the loading screen. Returns false when the load was refused.</summary>
        public static bool LoadScene(string sceneName, LoadSceneMode mode = LoadSceneMode.Additive) =>
            LoadScene(sceneName, mode, out _);

        /// <inheritdoc cref="LoadScene(string, LoadSceneMode)"/>
        public static bool LoadScene(string sceneName, LoadSceneMode mode, out string error)
        {
            LoadingScreen.Ensure();
            var network = NetworkManager.Singleton;
            if (network != null && network.IsListening && network.NetworkConfig.EnableSceneManagement)
                return LoadNetworkScene(network, sceneName, mode, out error);
            return LoadLocalScene(sceneName, mode, out error);
        }

        private static bool LoadNetworkScene(NetworkManager network, string sceneName, LoadSceneMode mode, out string error)
        {
            if (!network.IsServer || network.SceneManager == null)
            {
                error = $"Only the host can load the network scene {sceneName}.";
                return false;
            }

            var status = network.SceneManager.LoadScene(sceneName, mode);
            error = status == SceneEventProgressStatus.Started ? null : $"{sceneName} load failed ({status}).";
            return error == null;
        }

        private static bool LoadLocalScene(string sceneName, LoadSceneMode mode, out string error)
        {
            var operation = SceneManager.LoadSceneAsync(sceneName, mode);
            if (operation == null)
            {
                error = $"{sceneName} could not be loaded.";
                return false;
            }

            var hold = LoadingScreen.Hold();
            operation.completed += _ => hold.Dispose();
            error = null;
            return true;
        }
    }
}
