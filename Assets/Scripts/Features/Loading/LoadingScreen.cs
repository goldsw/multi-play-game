using System;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace MushroomSurvival.Loading
{
    /// <summary>
    /// The loading screen: a full screen overlay Canvas on top of everything, with a random tip and a "Loading..."
    /// label whose dots grow. It lives in the DontDestroyOnLoad scene (created from Resources/LoadingScreen before the
    /// first scene's Start), so it is never the active scene, never part of the lobby session scene and is never
    /// unloaded together with a match scene.
    /// <para>It is raised by two sources: <see cref="SceneLoader"/> for local loads (<see cref="Hold"/>), and the
    /// Netcode scene events of this peer for the host-driven InGame and Result scenes. Netcode events cover every
    /// peer, guests included, from the moment their load or unload starts to LoadEventCompleted /
    /// UnloadEventCompleted (or a timeout, or the end of the session). The screen stays at least
    /// <see cref="minimumSeconds"/> so that a fast load does not flash it.</para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LoadingScreen : MonoBehaviour
    {
        public const string ResourceName = "LoadingScreen";

        private enum Phase { Hidden, Visible, Hiding }

        private static LoadingScreen instance;

        [SerializeField] private Canvas canvas;
        [SerializeField] private CanvasGroup group;
        [SerializeField] private Text loadingLabel;
        [SerializeField] private LoadingTip tip;
        [SerializeField, Min(0f), Tooltip("Shortest time the screen stays up once shown, in seconds.")]
        private float minimumSeconds = 1f;
        [SerializeField, Min(0.01f)] private float fadeInSeconds = 0.25f;
        [SerializeField, Min(0.01f)] private float fadeOutSeconds = 0.3f;
        [SerializeField, Min(0.05f), Tooltip("Seconds between one more dot.")]
        private float dotSeconds = 0.4f;
        [SerializeField, Min(1f), Tooltip("A network load that never completes lifts the screen after this long.")]
        private float networkTimeoutSeconds = 150f;

        private Phase phase = Phase.Hidden;
        private int holds;
        private bool networkHold;
        private float networkDeadline;
        private float shownAt;
        private bool reachedFull;
        private NetworkSceneManager observed;

        /// <summary>Times the screen came up from hidden.</summary>
        public static int ShownCount { get; private set; }

        /// <summary>Times the screen faded out completely.</summary>
        public static int HiddenCount { get; private set; }

        /// <summary>Times the screen was fully opaque before it went away again.</summary>
        public static int FullyShownCount { get; private set; }

        /// <summary>True while the screen is up or fading, that is, the scene underneath is not yet visible.</summary>
        public static bool IsCovering => instance != null && instance.phase != Phase.Hidden;

        public static string CurrentTip => instance != null && instance.tip != null ? instance.tip.Current : "";

        /// <summary>The seconds a shown screen stays at least.</summary>
        public float MinimumSeconds => minimumSeconds;

        // Entering play mode without a domain reload keeps statics.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            instance = null;
            ShownCount = HiddenCount = FullyShownCount = 0;
        }

        // Every peer needs it from the start: guests are covered by the network events without calling SceneLoader.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap() => Ensure();

        public static LoadingScreen Ensure()
        {
            if (instance != null)
                return instance;
            var prefab = Resources.Load<GameObject>(ResourceName);
            if (prefab == null)
            {
                Debug.LogError("Resources/LoadingScreen is missing. Run Tools/Mushroom Survival/Setup Loading Screen.");
                return null;
            }

            var created = Instantiate(prefab);
            created.name = ResourceName;
            DontDestroyOnLoad(created);
            return instance = created.GetComponent<LoadingScreen>();
        }

        /// <summary>Keeps the screen up until the returned object is disposed. Used by local loads.</summary>
        public static IDisposable Hold()
        {
            var screen = Ensure();
            if (screen == null)
                return NoHold.Instance;
            screen.holds++;
            return new LocalHold(screen);
        }

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }

            instance = this;
            canvas.enabled = false;
            group.alpha = 0f;
        }

        private void OnDestroy()
        {
            Observe(null);
            if (instance == this)
                instance = null;
        }

        private void Update()
        {
            ObserveNetwork();
            float now = Time.unscaledTime;
            float step = Time.unscaledDeltaTime;
            bool wanted = holds > 0 || networkHold;

            switch (phase)
            {
                case Phase.Hidden:
                    if (wanted)
                        Show(now);
                    break;
                case Phase.Visible:
                    group.alpha = Mathf.MoveTowards(group.alpha, 1f, step / fadeInSeconds);
                    if (!reachedFull && group.alpha >= 1f)
                    {
                        reachedFull = true;
                        FullyShownCount++;
                    }
                    UpdateDots(now);
                    if (!wanted && now >= shownAt + minimumSeconds)
                        phase = Phase.Hiding;
                    break;
                case Phase.Hiding:
                    group.alpha = Mathf.MoveTowards(group.alpha, 0f, step / fadeOutSeconds);
                    UpdateDots(now);
                    if (wanted)
                        phase = Phase.Visible; // another load follows at once, e.g. the unload after a load
                    else if (group.alpha <= 0f)
                        Hide();
                    break;
            }
        }

        private void Show(float now)
        {
            if (tip != null)
                tip.Roll();
            canvas.enabled = true;
            group.alpha = 0f;
            group.blocksRaycasts = true;
            shownAt = now;
            reachedFull = false;
            phase = Phase.Visible;
            ShownCount++;
            Debug.Log($"MUSHROOM_LOADING_SHOWN #{ShownCount} tip=\"{CurrentTip}\"");
        }

        private void Hide()
        {
            phase = Phase.Hidden;
            canvas.enabled = false;
            group.blocksRaycasts = false;
            HiddenCount++;
            Debug.Log($"MUSHROOM_LOADING_HIDDEN #{HiddenCount} fullyShown={reachedFull}");
        }

        // One more dot every dotSeconds, from one to three.
        private void UpdateDots(float now)
        {
            int dots = 1 + (int)((now - shownAt) / dotSeconds) % 3;
            loadingLabel.text = "Loading" + new string('.', dots);
        }

        private void ObserveNetwork()
        {
            var network = NetworkManager.Singleton;
            Observe(network != null ? network.SceneManager : null);
            if (!networkHold)
                return;
            // The session ended or the peers never finished: do not keep the game covered for good.
            if (network == null || !network.IsListening || Time.unscaledTime >= networkDeadline)
            {
                networkHold = false;
                Debug.LogWarning("MUSHROOM_LOADING_NETWORK_LOAD_ABANDONED");
            }
        }

        private void Observe(NetworkSceneManager sceneManager)
        {
            if (observed == sceneManager)
                return;
            if (observed != null)
                observed.OnSceneEvent -= OnSceneEvent;
            observed = sceneManager;
            networkHold = false;
            if (observed != null)
                observed.OnSceneEvent += OnSceneEvent;
        }

        // Host and guests alike: this peer starts to load or unload a scene, until every peer is done.
        private void OnSceneEvent(SceneEvent sceneEvent)
        {
            var network = NetworkManager.Singleton;
            if (network == null)
                return;
            switch (sceneEvent.SceneEventType)
            {
                case SceneEventType.Load:
                case SceneEventType.Unload:
                    if (sceneEvent.ClientId == network.LocalClientId)
                    {
                        networkHold = true;
                        networkDeadline = Time.unscaledTime + networkTimeoutSeconds;
                    }
                    break;
                case SceneEventType.LoadEventCompleted:
                case SceneEventType.UnloadEventCompleted:
                case SceneEventType.SynchronizeComplete:
                    networkHold = false;
                    break;
            }
        }

        private sealed class LocalHold : IDisposable
        {
            private LoadingScreen screen;

            public LocalHold(LoadingScreen owner) => screen = owner;

            public void Dispose()
            {
                if (screen == null)
                    return;
                screen.holds--;
                screen = null;
            }
        }

        private sealed class NoHold : IDisposable
        {
            public static readonly NoHold Instance = new();

            public void Dispose()
            {
            }
        }
    }
}
