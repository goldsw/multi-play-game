using System.Threading.Tasks;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MushroomSurvival
{
    // Host only. Unloads an additively loaded network scene and waits until every peer has done so.
    internal static class NetworkSceneUnload
    {
        // Netcode gives up on a silent peer after its own scene timeout (120 seconds), before this does.
        private const float TimeoutSeconds = 150f;

        public static async Task<bool> ForAllAsync(NetworkManager network, string sceneName)
        {
            var scenes = network != null ? network.SceneManager : null;
            if (scenes == null || !network.IsHost)
                return false;

            bool completed = false;
            void OnSceneEvent(SceneEvent sceneEvent)
            {
                if (sceneEvent.SceneName == sceneName &&
                    sceneEvent.SceneEventType == SceneEventType.UnloadEventCompleted)
                    completed = true;
            }

            scenes.OnSceneEvent += OnSceneEvent;
            try
            {
                bool started = false;
                float deadline = Time.realtimeSinceStartup + TimeoutSeconds;
                while (!completed)
                {
                    if (network == null || !network.IsListening || network.ShutdownInProgress ||
                        Time.realtimeSinceStartup > deadline)
                        return false;
                    if (!started)
                    {
                        var scene = SceneManager.GetSceneByName(sceneName);
                        if (!scene.IsValid() || !scene.isLoaded)
                            return true;
                        var status = scenes.UnloadScene(scene);
                        // Netcode runs one scene event at a time, so wait for the current one.
                        if (status == SceneEventProgressStatus.Started)
                            started = true;
                        else if (status != SceneEventProgressStatus.SceneEventInProgress)
                            return false;
                    }
                    await Task.Yield();
                }
                return true;
            }
            finally
            {
                scenes.OnSceneEvent -= OnSceneEvent;
            }
        }
    }
}
