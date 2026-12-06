using System;
using System.Collections.Generic;
using UnityEngine;

namespace MushroomSurvival.ClientUI
{
    // 메뉴 데이터에서 사용하는 캐릭터, 코스메틱, 아이템 분류입니다.
    public enum ClientCharacterId { Dog, Cat, Rabbit, Duck, Any }
    public enum ClientCosmeticKind { Skin, Voice, VictoryPose }
    public enum ClientItemKind { TrapItem, Throwable, Consumable }

    // 캐릭터 선택 화면에 표시할 기본 정보입니다.
    [Serializable]
    public sealed class ClientCharacterDefinition
    {
        // 카탈로그에서 캐릭터를 구분하는 ID입니다.
        public ClientCharacterId id;
        // 화면에 표시할 이름입니다.
        public string displayName;
        [TextArea] public string description;
        // 캐릭터 선택 화면에서 표시할 초상화입니다.
        public Sprite portrait;
        [Tooltip("스킬 매니저가 스킬을 할당하는 캐릭터인지 여부만 표시합니다. 스킬 정의는 여기에 두지 않습니다.")]
        public bool hasAssignedSkill;
    }

    // 한 캐릭터가 스킨을 입은 모습의 동그란 아이콘입니다. 비활성 그림은 어둡게 처리된 버전입니다.
    [Serializable]
    public sealed class ClientSkinBadge
    {
        public ClientCharacterId character;
        public Sprite active;
        public Sprite inactive;
    }

    // 하나의 공용 스킨이 캐릭터마다 다른 모델을 사용할 때 지정합니다.
    [Serializable]
    public sealed class ClientSkinModelBinding
    {
        public ClientCharacterId character;
        public GameObject modelPrefab;
        [Tooltip("이 캐릭터에서만 쓰는 스킨 이름입니다. 비우면 상품 이름을 사용합니다.")]
        public string displayName;
        [Tooltip("이 캐릭터가 이 스킨을 입었을 때의 사운드 묶음입니다. 비우면 상품의 기본 사운드 묶음을 사용합니다.")]
        public SkinSoundSet soundSet;
    }

    // 스킨, 음성, 승리 포즈의 상품 정보와 미리보기 에셋입니다.
    [Serializable]
    public sealed class ClientCosmeticDefinition
    {
        // 상품을 저장하고 조회할 때 사용하는 고유 ID입니다.
        public string id;
        // 상품 종류와 사용할 수 있는 캐릭터입니다. Any는 공용 상품입니다.
        public ClientCosmeticKind kind;
        public ClientCharacterId character;
        // 화면에 표시할 상품 이름입니다.
        public string displayName;
        [TextArea] public string description;
        // 구매 가격과 목록 아이콘입니다.
        [Min(0)] public int price;
        public Sprite icon;
        // 상세 화면에 표시할 이미지와 오디오입니다.
        public Sprite previewSprite;
        public AudioClip previewAudio;
        public AudioClip characterAudio;
        [Tooltip("승리 모션 상품이 쓰는 VictoryPoseCatalog의 클립 번호입니다. 음수면 클립 없는 기본 자세입니다.")]
        public int victoryPoseIndex = -1;
        [Tooltip("이 스킨에 사용할 공용 3D 모델 프리팹입니다. 비워두면 캐릭터 기본 모델을 사용합니다.")]
        public GameObject modelPrefab;
        [Tooltip("캐릭터별 스킨 모델이 다르면 여기에 캐릭터와 모델 프리팹을 연결합니다.")]
        public ClientSkinModelBinding[] characterModels = Array.Empty<ClientSkinModelBinding>();
        [Tooltip("스킨의 캐릭터별 아이콘입니다. 없는 상품은 기본 견본과 이름으로 표시합니다.")]
        public ClientSkinBadge[] badges = Array.Empty<ClientSkinBadge>();
        [Tooltip("스킬 사용 등 스킨별 소리 묶음입니다. 비워두면 소리가 나지 않습니다.")]
        public SkinSoundSet soundSet;

        // 캐릭터별 이름이 있으면 그 이름을, 없으면 상품 이름을 반환합니다.
        public string DisplayNameFor(ClientCharacterId characterId)
        {
            var entry = BindingFor(characterId);
            return entry != null && !string.IsNullOrWhiteSpace(entry.displayName) ? entry.displayName : displayName;
        }

        // 설명 안의 상품 이름을 캐릭터별 이름으로 바꿔 반환합니다.
        public string DescriptionFor(ClientCharacterId characterId)
        {
            var name = DisplayNameFor(characterId);
            return string.IsNullOrEmpty(description) || string.IsNullOrEmpty(displayName) || name == displayName
                ? description
                : description.Replace(displayName, name);
        }

        // 캐릭터별 사운드 묶음이 있으면 그것을, 없으면 상품의 기본 묶음을 반환합니다. 둘 다 없으면 null입니다.
        public SkinSoundSet SoundSetFor(ClientCharacterId characterId)
        {
            var entry = BindingFor(characterId);
            return entry != null && entry.soundSet != null ? entry.soundSet : soundSet;
        }

        private ClientSkinModelBinding BindingFor(ClientCharacterId characterId)
        {
            return characterModels == null ? null : Array.Find(characterModels, entry => entry != null && entry.character == characterId);
        }

        public GameObject ModelPrefabFor(ClientCharacterId characterId)
        {
            if (characterModels != null)
                foreach (var entry in characterModels)
                    if (entry != null && entry.character == characterId && entry.modelPrefab != null)
                        return entry.modelPrefab;
            return modelPrefab;
        }

        // The model a character shows while wearing this product, or null when it is not a skin or has no model.
        // Lobby preview, shop preview, in-game players and the result podium all pick models through this rule.
        public GameObject SkinModelFor(ClientCharacterId characterId)
        {
            return kind == ClientCosmeticKind.Skin ? ModelPrefabFor(characterId) : null;
        }

        // 두 그림이 모두 연결된 아이콘만 반환합니다.
        public ClientSkinBadge BadgeFor(ClientCharacterId id)
        {
            if (badges == null) return null;
            return Array.Find(badges, entry => entry != null && entry.character == id &&
                                               entry.active != null && entry.inactive != null);
        }
    }

    // 아이템 안내 화면의 메타데이터입니다. 실제 효과 실행은 담당하지 않습니다.
    [Serializable]
    public sealed class ClientItemDefinition
    {
        // 아이템 ID, 표시 이름, 메뉴 분류 및 아이콘입니다.
        public string itemId;
        public string displayName;
        public ClientItemKind itemType;
        public Sprite iconSprite;
        public Sprite tileSprite;
        // 지속 시간, 범위, 대상 태그와 배치 제한 등 표시·설정용 값입니다.
        [Min(-1)] public float activeDurationSeconds = -1f;
        [TextArea] public string effectDescription;
        [Min(0)] public int throwRange;
        [Min(0)] public int skillTileRange;
        public string targetTag;
        [Min(0)] public int objectLimit;
        public bool isDestroyOnCollision;
    }

    /// <summary>Inspector에서 입력하는 메뉴 데이터 에셋입니다. 스킬 실행 정의는 포함하지 않습니다.</summary>
    [CreateAssetMenu(fileName = "ClientMenuCatalog", menuName = "Mushroom Survival/Client Menu Catalog")]
    public sealed class ClientMenuCatalog : ScriptableObject
    {
        // 캐릭터 선택 줄은 이 스킨의 아이콘으로 캐릭터를 보여 줍니다.
        public const string DefaultSkinId = "skin_default";
        // 기본 음성은 상품이 따로 없고, 기본 승리 포즈는 클립 없는 무료 상품입니다.
        public const string DefaultVoiceId = "voice_default";
        public const string DefaultVictoryPoseId = "pose_default";

        // 처음 실행할 때 지갑에 들어가는 잎입니다. 경기 보상량은 Result 씬이 정합니다.
        [Header("Economy defaults (also configured in ClientMenuCatalog.asset)")]
        [Min(0)] public int startingCurrency = 1000;
        // 화면에서 사용할 캐릭터·코스메틱·아이템 데이터 목록입니다.
        [Header("Catalogs")]
        public List<ClientCharacterDefinition> characters = new List<ClientCharacterDefinition>();
        public List<ClientCosmeticDefinition> cosmetics = new List<ClientCosmeticDefinition>();
        public List<ClientItemDefinition> items = new List<ClientItemDefinition>();

        // ID가 일치하는 캐릭터 정의를 반환합니다.
        public ClientCharacterDefinition FindCharacter(ClientCharacterId id)
        {
            return characters != null ? characters.Find(entry => entry != null && entry.id == id) : null;
        }

        // 스킨 ID와 캐릭터에 맞는 사운드 묶음을 반환합니다. 인게임에서 플레이어의 스킨 ID를 알게 되면 여기서 찾습니다.
        public SkinSoundSet FindSkinSoundSet(string skinId, ClientCharacterId characterId)
        {
            return FindCosmetic(skinId)?.SoundSetFor(characterId);
        }

        // 스킨 ID와 캐릭터에 맞는 3D 모델 프리팹을 반환합니다. 스킨이 없거나 그 캐릭터의 모델이 없으면 기본 스킨의 모델이며,
        // 그것도 없으면 null입니다. 로비·상점 미리보기, 인게임 플레이어, 결과 단상이 모두 이 규칙으로 모델을 고릅니다.
        public GameObject ResolveModelPrefab(string skinId, ClientCharacterId characterId)
        {
            var model = FindCosmetic(skinId)?.SkinModelFor(characterId);
            return model != null ? model : FindCosmetic(DefaultSkinId)?.SkinModelFor(characterId);
        }

        // 네트워크로 주고받는 RunnerCharacter ID와 메뉴의 캐릭터 ID를 서로 바꿉니다.
        public static ClientCharacterId ToClientCharacterId(int runnerCharacterId) =>
            ((MushroomSurvival.RunnerCharacter)runnerCharacterId) switch
            {
                MushroomSurvival.RunnerCharacter.Cat => ClientCharacterId.Cat,
                MushroomSurvival.RunnerCharacter.Duck => ClientCharacterId.Duck,
                MushroomSurvival.RunnerCharacter.Dog => ClientCharacterId.Dog,
                MushroomSurvival.RunnerCharacter.Rabbit => ClientCharacterId.Rabbit,
                _ => ClientCharacterId.Any
            };

        public static int ToRunnerCharacterId(ClientCharacterId character) => character switch
        {
            ClientCharacterId.Cat => (int)MushroomSurvival.RunnerCharacter.Cat,
            ClientCharacterId.Duck => (int)MushroomSurvival.RunnerCharacter.Duck,
            ClientCharacterId.Dog => (int)MushroomSurvival.RunnerCharacter.Dog,
            ClientCharacterId.Rabbit => (int)MushroomSurvival.RunnerCharacter.Rabbit,
            _ => (int)MushroomSurvival.RunnerCharacter.Cat
        };

        // ID가 일치하는 코스메틱 정의를 반환합니다.
        public ClientCosmeticDefinition FindCosmetic(string id)
        {
            return cosmetics != null ? cosmetics.Find(entry => entry != null && entry.id == id) : null;
        }
    }
}
