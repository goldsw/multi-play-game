using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MushroomSurvival.ClientUI
{
    // 캐릭터 하나의 미리보기 모델 원본을 묶습니다.
    [Serializable]
    public sealed class ClientCharacterSceneBinding
    {
        // 이 바인딩이 표시할 캐릭터 ID입니다.
        public ClientCharacterId character;
        [Tooltip("씬에 미리 배치한 비활성 모델입니다. 미리보기는 이 모델의 복사본을 보여 줍니다.")]
        public GameObject sceneRoot;
    }

    /// <summary>
    /// 전용 카메라와 RenderTexture로 캐릭터 한 명을 크게 보여 줍니다. 매번 원본에서 새 복사본을 만들어
    /// 이전 스킨이나 모션의 자세가 남지 않습니다.
    /// </summary>
    public sealed class ClientCharacterPresenter : MonoBehaviour
    {
        // 씬에 미리 배치된 캐릭터 모델 참조입니다.
        [SerializeField] private List<ClientCharacterSceneBinding> sceneCharacters = new List<ClientCharacterSceneBinding>();
        [Tooltip("승리 모션 클립 목록입니다. 상품의 victoryPoseIndex로 찾습니다.")]
        [SerializeField] private VictoryPoseCatalog victoryPoses;
        [Header("Scene-authored 3D preview viewport")]
        [SerializeField] private Camera previewCamera;
        [SerializeField] private RawImage previewImage;
        [SerializeField] private RawImage victoryPreviewImage;
        [SerializeField] private RenderTexture previewTexture;
        [SerializeField, Range(0, 31)] private int previewLayer = 8;

        private GameObject shown;
        private ClientCharacterId shownCharacter;
        private string shownSkin;
        private string shownPose;

        // 지금 보여 주는 모델입니다. 미리보기가 꺼져 있으면 null입니다.
        public GameObject ShownModel => shown;
        // 마지막으로 요청한 승리 모션의 클립이 재생되고 있는지 알려 줍니다.
        public bool IsPosing { get; private set; }

        // 캐릭터를 지정한 스킨으로 보여 주고, pose가 있으면 그 승리 모션을 재생합니다.
        // 모션 클립이 없으면 기본 자세로 두고 false를 반환합니다.
        public bool Show(ClientCharacterId character, ClientCosmeticDefinition skin, ClientCosmeticDefinition pose)
        {
            BindPreviewOutput();
            var skinId = skin != null ? skin.id : string.Empty;
            var poseId = pose != null ? pose.id : string.Empty;
            if (shown != null && shownCharacter == character && shownSkin == skinId && shownPose == poseId)
                return IsPosing;

            Hide();
            var binding = sceneCharacters.Find(entry => entry != null && entry.character == character);
            if (binding?.sceneRoot == null)
            {
                Debug.LogWarning($"No preview model is bound to {character}.", this);
                return false;
            }

            var skinModel = skin != null && skin.kind == ClientCosmeticKind.Skin
                ? skin.ModelPrefabFor(character)
                : null;
            var modelPrefab = skinModel != null ? skinModel : binding.sceneRoot;
            shown = Instantiate(modelPrefab, transform);
            shown.name = modelPrefab.name + "_Preview";
            shown.transform.SetPositionAndRotation(transform.position, modelPrefab.transform.rotation);
            shown.transform.localScale = modelPrefab.transform.localScale;
            SetLayerRecursively(shown.transform, previewLayer);
            shown.SetActive(true);
            // 모델마다 원점 위치가 다르므로 발을 같은 바닥선에 놓습니다.
            ModelFootAlignment.StandOn(shown.transform, transform.position.y);
            if (previewCamera != null) previewCamera.enabled = true;

            shownCharacter = character;
            shownSkin = skinId;
            shownPose = poseId;
            IsPosing = PlayPose(pose);
            return IsPosing;
        }

        // 미리보기 모델을 지우고 전용 카메라를 끕니다.
        public void Hide()
        {
            if (shown != null)
            {
                shown.SetActive(false);
                Destroy(shown);
            }
            shown = null;
            IsPosing = false;
            if (previewCamera != null) previewCamera.enabled = false;
        }

        // 기본 포즈(index가 음수)는 모델의 컨트롤러에 있는 캐릭터·스킨 고유의 Victory 클립(Dancing)을 춥니다.
        // 클립이 없으면 기본 자세로 둡니다. 인덱스가 있는 포즈는 VictoryPoseCatalog의 클립이 우선입니다.
        private bool PlayPose(ClientCosmeticDefinition pose)
        {
            if (pose == null) return false;
            if (pose.victoryPoseIndex < 0)
            {
                var animator = shown.GetComponentInChildren<Animator>(true);
                return animator != null &&
                    CharacterAnimator.TryGetVictoryClip(animator.runtimeAnimatorController, out var victory) &&
                    shown.AddComponent<ResultMotionPlayer>().Play(victory);
            }
            if (victoryPoses == null || !victoryPoses.TryGetVictoryPose(pose.victoryPoseIndex, out var clip))
            {
                Debug.LogWarning($"Victory pose '{pose.id}' has no clip at index {pose.victoryPoseIndex}; showing the default pose.", this);
                return false;
            }
            return shown.AddComponent<ResultMotionPlayer>().Play(clip);
        }

        // 씬에서 미리 만든 RawImage와 카메라를 공유 RenderTexture에 연결합니다.
        private void BindPreviewOutput()
        {
            if (previewTexture == null) return;
            if (previewImage != null) previewImage.texture = previewTexture;
            if (victoryPreviewImage != null) victoryPreviewImage.texture = previewTexture;
            if (previewCamera != null) previewCamera.targetTexture = previewTexture;
        }

        // 모델 루트와 자식 모델을 전용 카메라 레이어에 넣습니다.
        private static void SetLayerRecursively(Transform root, int layer)
        {
            root.gameObject.layer = layer;
            for (var i = 0; i < root.childCount; i++)
                SetLayerRecursively(root.GetChild(i), layer);
        }
    }
}
