using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MushroomSurvival
{
    /// <summary>
    /// Displays replicated players directly in the scene-authored Lobby Slot objects.
    /// </summary>
    public sealed class LobbyPreviewView : MonoBehaviour
    {
        [SerializeField] private GameObject[] lobbySlots;
        [SerializeField] private GameObject lobbyPresentation;
        [Tooltip("Index this array by RunnerCharacter. Missing models use the slot placeholder.")]
        [SerializeField] private GameObject[] characterModelPrefabs = Array.Empty<GameObject>();
        [SerializeField] private Vector3 modelLocalPosition = new Vector3(0f, -0.55f, 0f);
        [SerializeField] private Vector3 modelLocalScale = Vector3.one;

        private GameObject[,] slotModels;

        public void ConfigurePresentation(GameObject presentation) => lobbyPresentation = presentation;

        private void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (IsMatchScene(scene) && lobbyPresentation != null)
                lobbyPresentation.SetActive(false);
        }

        private void OnSceneUnloaded(Scene scene)
        {
            // InGame -> Result unloads InGame while Result is loaded: keep the lobby camera off until both are gone.
            if (IsMatchScene(scene) && lobbyPresentation != null && !IsLoaded(InGameSceneLoader.SceneName, scene) &&
                !IsLoaded(ResultSceneLoader.SceneName, scene))
                lobbyPresentation.SetActive(true);
        }

        private static bool IsMatchScene(Scene scene) =>
            scene.name == InGameSceneLoader.SceneName || scene.name == ResultSceneLoader.SceneName;

        private static bool IsLoaded(string name, Scene ignored)
        {
            var scene = SceneManager.GetSceneByName(name);
            return scene.IsValid() && scene.isLoaded && scene != ignored;
        }

        public void Configure(GameObject[] slotObjects)
        {
            lobbySlots = slotObjects;
            Show(null);
        }

        public void Show(SessionData state)
        {
            EnsureSlotModelStorage();
            if (lobbySlots == null)
                return;

            var slots = state?.Slots;
            bool showLobbySlots = state?.Status == SessionStatus.Lobby && slots != null;
            for (int index = 0; index < lobbySlots.Length; index++)
            {
                var slotObject = lobbySlots[index];
                if (slotObject == null)
                    continue;

                bool occupied = showLobbySlots && index < slots.Count && slots[index].Occupied;
                slotObject.SetActive(occupied);

                int characterId = occupied ? slots[index].CharacterId : -1;
                GameObject selectedModel = null;
                if (occupied && IsModelConfigured(characterId))
                    selectedModel = GetOrCreateModel(index, characterId, slotObject.transform);

                for (int characterIndex = 0; characterIndex < slotModels.GetLength(1); characterIndex++)
                {
                    var model = slotModels[index, characterIndex];
                    if (model != null)
                        model.SetActive(occupied && characterIndex == characterId && model == selectedModel);
                }

                var placeholderRenderer = slotObject.GetComponent<Renderer>();
                if (placeholderRenderer != null)
                    placeholderRenderer.enabled = selectedModel == null;
            }
        }

        private bool IsModelConfigured(int characterId) =>
            characterModelPrefabs != null && characterId >= 0 && characterId < characterModelPrefabs.Length &&
            characterModelPrefabs[characterId] != null;

        private GameObject GetOrCreateModel(int slotIndex, int characterId, Transform slotAnchor)
        {
            var model = slotModels[slotIndex, characterId];
            if (model != null)
                return model;

            var prefab = characterModelPrefabs[characterId];
            model = Instantiate(prefab, slotAnchor, false);
            model.name = prefab.name + "_LobbySlot_" + slotIndex;
            model.transform.localPosition = modelLocalPosition;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = modelLocalScale;
            SetLayerRecursively(model.transform, slotAnchor.gameObject.layer);
            FaceMainCamera(model.transform);
            model.SetActive(false);
            slotModels[slotIndex, characterId] = model;
            return model;
        }

        private void EnsureSlotModelStorage()
        {
            if (lobbySlots == null)
                return;

            int characterCount = characterModelPrefabs != null ? characterModelPrefabs.Length : 0;
            if (slotModels != null && slotModels.GetLength(0) == lobbySlots.Length &&
                slotModels.GetLength(1) == characterCount)
                return;

            slotModels = new GameObject[lobbySlots.Length, characterCount];
        }

        private static void SetLayerRecursively(Transform root, int layer)
        {
            root.gameObject.layer = layer;
            for (int index = 0; index < root.childCount; index++)
                SetLayerRecursively(root.GetChild(index), layer);
        }

        private static void FaceMainCamera(Transform model)
        {
            var camera = Camera.main;
            if (camera == null)
                return;

            var direction = camera.transform.position - model.position;
            direction.y = 0f;
            if (direction.sqrMagnitude > 0.0001f)
                model.rotation = Quaternion.LookRotation(direction);
        }
    }
}
