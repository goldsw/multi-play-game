using System;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace MushroomSurvival
{
    // Screen-space name tag that follows one lobby slot's character.
    [Serializable]
    public sealed class LobbySlotTag
    {
        public RectTransform root;
        public Text characterName;
        public GameObject hostMark;
        public GameObject localMark;
        [Tooltip("The slot's place on the floor and the question mark shown over it while nobody stands there.")]
        public Transform spot;
        public RectTransform emptyMark;
        public float emptyMarkHeight = 0.65f;
    }

    /// <summary>
    /// Displays replicated players directly in the scene-authored Lobby Slot objects, and marks on every peer which
    /// character is the room host's and which is the local player's.
    /// </summary>
    public sealed class LobbyPreviewView : MonoBehaviour
    {
        private static readonly string[] CharacterNames = { "고양이", "오리", "강아지", "토끼" };

        [SerializeField] private GameObject[] lobbySlots;
        [Tooltip("Index this array by RunnerCharacter. Missing models use the slot placeholder.")]
        [SerializeField] private GameObject[] characterModelPrefabs = Array.Empty<GameObject>();
        [SerializeField] private Vector3 modelLocalPosition = new Vector3(0f, -0.55f, 0f);
        [SerializeField] private Vector3 modelLocalScale = Vector3.one;
        [Tooltip("World height every character and placeholder stands on.")]
        [SerializeField] private float floorHeight;
        [Header("Marks above the characters")]
        [SerializeField] private Camera viewCamera;
        [SerializeField] private LobbySlotTag[] tags = Array.Empty<LobbySlotTag>();

        private GameObject[,] slotModels;
        private GameObject[,] slotModelPrefabs;
        private GameObject[] shownObjects;
        private SessionData shownState;

        // Set by the menu to select the local player's equipped skin model prefab.
        public Func<GameObject> LocalSkinModelPrefab { get; set; }
        // Set by the menu to select another player's model from the skin their replicated slot carries.
        public Func<LobbySlotData, GameObject> RemoteSkinModelPrefab { get; set; }

        public void Redress()
        {
            if (shownState != null)
                Show(shownState);
        }

        public void Configure(GameObject[] slotObjects)
        {
            lobbySlots = slotObjects;
            Show(null);
        }

        public void ConfigureTags(Camera camera, LobbySlotTag[] slotTags)
        {
            viewCamera = camera;
            tags = slotTags;
        }

        public void Show(SessionData state)
        {
            shownState = state;
            EnsureSlotModelStorage();
            ShowEmptyMarks(state);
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
                StandPlaceholderOnFloor(slotObject);

                int characterId = occupied ? slots[index].CharacterId : -1;
                bool local = occupied && IsLocal(slots[index]);
                GameObject selectedModel = null;
                if (occupied && characterId >= 0 && characterId < slotModels.GetLength(1))
                {
                    var skinPrefab = local ? LocalSkinModelPrefab?.Invoke() : RemoteSkinModelPrefab?.Invoke(slots[index]);
                    var modelPrefab = skinPrefab != null ? skinPrefab : CharacterModelPrefab(characterId);
                    if (modelPrefab != null)
                        selectedModel = GetOrCreateModel(index, characterId, modelPrefab, slotObject.transform);
                }

                for (int characterIndex = 0; characterIndex < slotModels.GetLength(1); characterIndex++)
                {
                    var model = slotModels[index, characterIndex];
                    if (model != null)
                        model.SetActive(occupied && characterIndex == characterId && model == selectedModel);
                }

                var placeholderRenderer = slotObject.GetComponent<Renderer>();
                if (placeholderRenderer != null)
                    placeholderRenderer.enabled = selectedModel == null;

                shownObjects[index] = !occupied ? null : selectedModel != null ? selectedModel : slotObject;
                ShowTag(index, occupied, occupied ? slots[index] : default);
            }
        }

        private void ShowEmptyMarks(SessionData state)
        {
            var slots = state?.Status == SessionStatus.Lobby ? state.Slots : null;
            for (int index = 0; index < tags.Length; index++)
            {
                if (tags[index]?.emptyMark == null)
                    continue;
                tags[index].emptyMark.gameObject.SetActive(
                    slots == null || index >= slots.Count || !slots[index].Occupied);
                PlaceEmptyMark(index);
            }
        }

        private void PlaceEmptyMark(int index)
        {
            var tag = tags[index];
            if (viewCamera == null || tag?.spot == null || tag.emptyMark == null)
                return;
            var screen = viewCamera.WorldToScreenPoint(tag.spot.position + Vector3.up * tag.emptyMarkHeight);
            tag.emptyMark.position = new Vector3(screen.x, screen.y, 0f);
        }

        private void ShowTag(int index, bool occupied, LobbySlotData slot)
        {
            if (index >= tags.Length || tags[index]?.root == null)
                return;
            var tag = tags[index];
            tag.root.gameObject.SetActive(occupied);
            if (!occupied)
                return;

            bool local = IsLocal(slot);
            if (tag.characterName != null)
                tag.characterName.text = slot.CharacterId >= 0 && slot.CharacterId < CharacterNames.Length
                    ? CharacterNames[slot.CharacterId] : string.Empty;
            if (tag.hostMark != null)
                tag.hostMark.SetActive(slot.ClientId == NetworkManager.ServerClientId);
            if (tag.localMark != null)
                tag.localMark.SetActive(local);
            PlaceTag(index);
        }

        private void LateUpdate()
        {
            for (int index = 0; index < tags.Length; index++)
            {
                PlaceTag(index);
                PlaceEmptyMark(index);
            }
        }

        private static bool IsLocal(LobbySlotData slot)
        {
            var network = NetworkManager.Singleton;
            return network != null && slot.ClientId == network.LocalClientId;
        }

        // The menu canvas is a screen space overlay, so a screen point is also the tag's world position.
        private void PlaceTag(int index)
        {
            if (viewCamera == null || shownObjects == null || index >= shownObjects.Length || index >= tags.Length ||
                shownObjects[index] == null || tags[index]?.root == null)
                return;
            var renderer = shownObjects[index].GetComponentInChildren<Renderer>();
            if (renderer == null)
                return;
            var bounds = renderer.bounds;
            var screen = viewCamera.WorldToScreenPoint(new Vector3(bounds.center.x, bounds.max.y, bounds.center.z));
            // The camera looks down, so the far top edge of a wide model reaches higher on screen than its centre.
            var farTop = viewCamera.WorldToScreenPoint(new Vector3(bounds.center.x, bounds.max.y, bounds.max.z));
            tags[index].root.position = new Vector3(screen.x, Mathf.Max(screen.y, farTop.y), 0f);
        }

        // The slot's own mesh only: models hanging under the slot are aligned by themselves.
        private void StandPlaceholderOnFloor(GameObject slotObject)
        {
            var filter = slotObject.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null)
                return;
            var slot = slotObject.transform;
            var bottom = slot.TransformPoint(filter.sharedMesh.bounds.min).y;
            var position = slot.position;
            position.y += floorHeight - bottom;
            slot.position = position;
        }

        private GameObject CharacterModelPrefab(int characterId) =>
            characterModelPrefabs != null && characterId >= 0 && characterId < characterModelPrefabs.Length
                ? characterModelPrefabs[characterId]
                : null;

        private GameObject GetOrCreateModel(int slotIndex, int characterId, GameObject prefab, Transform slotAnchor)
        {
            var model = slotModels[slotIndex, characterId];
            if (model != null && slotModelPrefabs[slotIndex, characterId] == prefab)
                return model;

            if (model != null)
            {
                model.SetActive(false);
                Destroy(model);
            }

            model = Instantiate(prefab, slotAnchor, false);
            model.name = prefab.name + "_LobbySlot_" + slotIndex;
            model.transform.localPosition = modelLocalPosition;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = modelLocalScale;
            SetLayerRecursively(model.transform, slotAnchor.gameObject.layer);
            FaceMainCamera(model.transform);
            // Pivots differ between models; their feet must not.
            ModelFootAlignment.StandOn(model.transform, floorHeight);
            model.SetActive(false);
            slotModels[slotIndex, characterId] = model;
            slotModelPrefabs[slotIndex, characterId] = prefab;
            return model;
        }

        private void EnsureSlotModelStorage()
        {
            if (lobbySlots == null)
                return;

            int characterCount = Math.Max(CharacterNames.Length, characterModelPrefabs != null ? characterModelPrefabs.Length : 0);
            if (slotModels != null && slotModels.GetLength(0) == lobbySlots.Length &&
                slotModels.GetLength(1) == characterCount)
                return;

            slotModels = new GameObject[lobbySlots.Length, characterCount];
            slotModelPrefabs = new GameObject[lobbySlots.Length, characterCount];
            shownObjects = new GameObject[lobbySlots.Length];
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
