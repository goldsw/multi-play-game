using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace MushroomSurvival.ClientUI
{
    // 캐릭터 버튼과 이름·초상화 표시 참조를 하나의 슬롯으로 묶습니다.
    [Serializable]
    public sealed class ClientMenuCharacterSlot
    {
        public Button button;
        public Text label;
        public Image portrait;
        [Tooltip("캐릭터 아이콘입니다. 연결된 아이콘이 있으면 이름 대신 보여 줍니다.")]
        public Image badge;
        public GameObject selectionRing;
    }

    // 상품 버튼과 이름·아이콘 표시 참조를 하나의 슬롯으로 묶습니다.
    [Serializable]
    public sealed class ClientMenuCosmeticSlot
    {
        public GameObject root;
        public Button button;
        public Text label;
        public Image icon;
        [Tooltip("씬에 미리 만든 아이템 카드 안의 보유/구매 상태 표시입니다.")]
        public Text statusLabel;
        [Tooltip("상품 아이콘입니다. 연결된 아이콘이 있으면 색 견본 대신 보여 줍니다.")]
        public Image badge;
        public GameObject selectionRing;
        [Tooltip("아이콘 아래의 가격 표시입니다. 이 표시가 있는 슬롯은 아이콘일 때 이름과 상태를 숨깁니다.")]
        public Text badgeCaption;
        [Tooltip("아이콘일 때의 슬롯 너비입니다. 0이면 너비를 바꾸지 않습니다.")]
        public float badgeWidth;
        public float textWidth;
    }

    // 코드가 상태에 따라 바꾸는 색과 스프라이트입니다. 기본값은 아트가 없는 씬의 모습이며, 아트를 쓰는 씬이 덮어씁니다.
    [Serializable]
    public sealed class ClientMenuSkin
    {
        [Tooltip("분류 번호(ClientCosmeticKind) 순서의 상점 탭 그림입니다. 비어 있으면 색으로 선택을 표시합니다.")]
        public Sprite[] shopTabSelected = Array.Empty<Sprite>();
        public Sprite[] shopTabNormal = Array.Empty<Sprite>();
        public Color shopCard = new Color(.38f, .38f, .38f, 1f);
        public Color shopCardSelected = new Color(.2f, .36f, .52f, 1f);
        public Color ownedText = new Color(.72f, .95f, .7f, 1f);
        public Color affordableText = new Color(1f, .88f, .4f, 1f);
        public Color expensiveText = new Color(1f, .62f, .6f, 1f);
        public Color purchaseReadyText = Color.white;
        public Color purchaseBlockedText = new Color(.25f, .25f, .25f, 1f);
        [Tooltip("음량 슬라이더와 같은 순서의 스피커 그림입니다.")]
        public Image[] volumeIcons = Array.Empty<Image>();
        public Sprite speakerOn;
        public Sprite speakerOff;
    }

    /// <summary>
    /// 씬에 미리 배치된 UI를 클라이언트 데이터에 연결합니다. Canvas와 컨트롤은 Inspector에서 지정합니다.
    /// 이 클래스는 UI 오브젝트를 생성·복제·삭제하지 않습니다.
    /// </summary>
    public sealed class ClientMenuController : MonoBehaviour
    {
        // 네트워크 브리지가 방 코드 참가 요청과, 자동 방 열기에 실패했을 때의 재시도 요청을 구독합니다.
        public event Action<string> RoomJoinRequested;
        public event Action HostRetryRequested;
        // 네트워크 브리지가 현재 방 나가기 버튼 요청을 구독합니다.
        public event Action RoomLeaveRequested;
        public event Action MatchStartRequested;
        public event Action<ClientCharacterId> CharacterSelectionChanged;
        // 선택한 캐릭터가 입은 스킨이 바뀌면 알립니다. 네트워크 브리지가 방에 스킨 ID를 알리는 데 씁니다.
        public event Action<string> SkinSelectionChanged;
        // 외부 로컬 코드가 메시지 제출 미리보기를 구독하는 이벤트입니다.
        public event Action<string> MessageSubmittedPreview;

        private const int ChatPreviewLength = 15;

        // 데이터 에셋, Presenter 및 씬에 미리 만든 페이지·슬롯 참조입니다.
        [Header("Data and empty page groups")]
        [SerializeField] private ClientMenuCatalog catalog;
        [SerializeField] private ClientCharacterPresenter characterPresenter;
        [Tooltip("The scene-authored lobby Canvas root to hide while another scene is active.")]
        [SerializeField] private GameObject menuCanvasRoot;
        [Tooltip("Button actions activate the selected group and deactivate every other group.")]
        [SerializeField] private GameObject[] pages = new GameObject[8];
        [SerializeField] private ClientMenuCharacterSlot[] characterSlots = Array.Empty<ClientMenuCharacterSlot>();
        [Header("Skin row under the character row")]
        [SerializeField] private Text skinRowTitle;
        [SerializeField] private ClientMenuCosmeticSlot[] skinSlots = Array.Empty<ClientMenuCosmeticSlot>();
        [Tooltip("로비의 3D 캐릭터에 내 장착 스킨을 입힙니다.")]
        [SerializeField] private MushroomSurvival.LobbyPreviewView lobbyPreview;
        [SerializeField] private ClientMenuCosmeticSlot[] victoryPoseSlots = Array.Empty<ClientMenuCosmeticSlot>();
        [SerializeField] private Text victoryPoseStatus;
        [Tooltip("승리 모션 창에 구매할 모션이 하나도 없을 때 켜는 안내입니다.")]
        [SerializeField] private Text victoryEmptyNotice;
        [SerializeField] private ClientMenuCosmeticSlot[] cosmeticSlots = Array.Empty<ClientMenuCosmeticSlot>();
        [Tooltip("상점 구매 버튼에 붙은 기존 Text를 런타임에 갱신합니다.")]
        [SerializeField] private Button purchaseButton;
        [SerializeField] private Text purchaseButtonLabel;
        [SerializeField] private Button equipButton;
        [SerializeField] private Text shopCurrencyLabel;
        [Tooltip("상점 탭에 상품이 아직 없는 분류가 있을 때 켜는 안내입니다.")]
        [SerializeField] private Text shopEmptyNotice;
        [Tooltip("상점 왼쪽 큰 미리보기 위의 이름표입니다.")]
        [SerializeField] private Text shopPreviewTitle;
        [Tooltip("분류 번호(ClientCosmeticKind) 순서의 상점 탭 버튼입니다. 없는 분류는 비워 둡니다.")]
        [SerializeField] private Button[] shopTabButtons = Array.Empty<Button>();
        [Tooltip("Inspector에 지정하지 않으면 상점 페이지 안의 기존 ScrollRect를 찾아 사용합니다.")]
        [SerializeField] private ScrollRect shopScrollRect;

        // 화면에서 갱신할 텍스트와 이미지 참조입니다.
        [Header("Existing scene labels and preview images")]
        [SerializeField] private Text currencyLabel;
        [SerializeField] private Text noticeLabel;
        [SerializeField] private Text characterDetails;
        [SerializeField] private Image characterPortrait;
        [SerializeField] private Text shopDetails;
        [SerializeField] private Image cosmeticPreviewImage;
        [SerializeField] private Text lobbyStatus;
        [SerializeField] private Text roomCodeLabel;
        [Tooltip("방 코드를 담는 오른쪽 위 영역입니다. 방에 있을 때만 표시합니다.")]
        [SerializeField] private GameObject roomInfoRoot;
        [Header("Existing room flow controls")]
        [Tooltip("왼쪽 아래 방 버튼입니다. 내 방에서는 방 찾기, 다른 사람의 방에서는 방 나가기입니다.")]
        [SerializeField] private GameObject roomButtonRoot;
        [SerializeField] private Text roomButtonLabel;
        [SerializeField] private GameObject roomSearchPopup;
        [SerializeField] private Text roomSearchHint;
        [SerializeField] private GameObject chatPreviewRoot;
        [SerializeField] private Text chatPreviewLabel;
        [Tooltip("방장의 경기 시작 버튼입니다. 방 열기에 실패하면 재시도 버튼이 됩니다.")]
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("roomCreateStartButtonRoot")]
        private GameObject startButtonRoot;
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("roomCreateStartButtonLabel")]
        private Text startButtonLabel;
        [SerializeField] private GameObject roomMessageButtonRoot;
        [SerializeField] private Text messageHistory;

        [Header("Art that changes with state")]
        [SerializeField] private ClientMenuSkin skin = new ClientMenuSkin();

        // 입력 필드, 음량 슬라이더와 미리보기 AudioSource입니다.
        [Header("Existing scene inputs, sliders, and audio source")]
        [SerializeField] private InputField roomCodeInput;
        [SerializeField] private InputField messageInput;
        [SerializeField] private Slider[] volumeSliders = Array.Empty<Slider>();
        [SerializeField] private Dropdown languageDropdown;
        [SerializeField] private AudioSource previewAudio;

        private readonly List<ClientCosmeticDefinition> visibleCosmetics = new List<ClientCosmeticDefinition>();
        private readonly List<ClientCosmeticDefinition> visibleVictoryPoses = new List<ClientCosmeticDefinition>();
        private readonly List<ClientCosmeticDefinition> visibleSkins = new List<ClientCosmeticDefinition>();
        private readonly List<ButtonListener> buttonListeners = new List<ButtonListener>();
        private readonly List<SliderListener> sliderListeners = new List<SliderListener>();
        private UnityAction<int> languageListener;
        private readonly List<string> recentMessages = new List<string>();
        private ClientProfileStore profiles;
        private ClientEconomyService economy;
        // 상점은 캐릭터 스킨 탭으로 열리며, 탭 버튼이 고른 분류를 유지합니다.
        private int shopCategoryFilter = (int)ClientCosmeticKind.Skin;
        private ClientCosmeticDefinition selectedCosmetic;
        private ClientCosmeticDefinition previewPose;
        private int currentPage;
        private bool lobbyUiVisible = true;
        private readonly HashSet<ClientCharacterId> takenCharacters = new HashSet<ClientCharacterId>();
        private bool locallyReady;
        // 마지막으로 SkinSelectionChanged로 알린 스킨 ID입니다.
        private string notifiedSkinId;

        // 메뉴가 쓰는 카탈로그입니다. 모델·사운드 조회는 이 카탈로그의 규칙을 따릅니다.
        public ClientMenuCatalog Catalog => catalog;

        public ClientCharacterId SelectedCharacter => profiles != null && profiles.Profile != null
            ? profiles.Profile.selectedCharacter
            : ClientCharacterId.Dog;

        public SkinSoundSet EquippedSkillSoundSet
        {
            get
            {
                if (profiles == null || profiles.Profile == null || catalog == null)
                    return null;
                var character = profiles.Profile.selectedCharacter;
                var loadout = profiles.Profile.LoadoutFor(character);
                var skin = catalog.FindCosmetic(loadout?.equippedSkinId);
                return skin != null ? skin.SoundSetFor(character) : null;
            }
        }

        private sealed class ButtonListener
        {
            public Button button;
            public UnityAction callback;
        }

        private sealed class SliderListener
        {
            public Slider slider;
            public UnityAction<float> callback;
        }

        // 프로필·경제 서비스를 초기화하고 기존 버튼과 슬라이더를 연결합니다.
        private void Awake()
        {
            if (catalog == null)
            {
                Debug.LogError("Assign ClientMenuCatalog in the Inspector.", this);
                enabled = false;
                return;
            }

            profiles = new ClientProfileStore();
            profiles.Initialize(catalog);
            if (!IsSelectableCharacter(catalog.FindCharacter(profiles.Profile.selectedCharacter)) && catalog.characters != null)
            {
                for (var i = 0; i < catalog.characters.Count; i++)
                {
                    var firstAvailable = catalog.characters[i];
                    if (!IsSelectableCharacter(firstAvailable)) continue;
                    profiles.SelectCharacter(firstAvailable.id);
                    break;
                }
            }
            economy = new ClientEconomyService(catalog, profiles);
            AudioListener.volume = profiles.Profile.masterVolume;
            // Volumes saved in the old profile move to the global audio settings once.
            if (!MushroomSurvival.GameAudioSettings.HasSavedValues)
            {
                MushroomSurvival.GameAudioSettings.SetMusicVolume(profiles.Profile.musicVolume);
                MushroomSurvival.GameAudioSettings.SetEffectsVolume(profiles.Profile.effectsVolume);
            }
            profiles.Changed += OnProfileChanged;
            notifiedSkinId = EquippedSkinId;
            MushroomSurvival.PlayerWallet.Changed += OnWalletChanged;
            if (previewAudio != null) previewAudio.playOnAwake = false;
            if (lobbyPreview != null)
            {
                lobbyPreview.LocalSkinModelPrefab = GetLocalSkinModelPrefab;
                lobbyPreview.RemoteSkinModelPrefab = GetRemoteSkinModelPrefab;
            }
            BindExistingButtons();
            BindExistingSliders();
            BindLanguageDropdown();
            ConfigureRoomCodeInput();
            ShowChatPreview(null);
            ShowPage(0);
            RefreshAll();
        }

        // 등록했던 이벤트 리스너를 해제합니다.
        private void OnDestroy()
        {
            if (profiles != null) profiles.Changed -= OnProfileChanged;
            MushroomSurvival.PlayerWallet.Changed -= OnWalletChanged;
            foreach (var binding in buttonListeners)
                if (binding.button != null) binding.button.onClick.RemoveListener(binding.callback);
            foreach (var binding in sliderListeners)
                if (binding.slider != null) binding.slider.onValueChanged.RemoveListener(binding.callback);
            if (languageDropdown != null && languageListener != null)
                languageDropdown.onValueChanged.RemoveListener(languageListener);
        }

        // ClientMenuAction이 붙은 기존 Button을 찾아 클릭 동작을 연결합니다.
        private void BindExistingButtons()
        {
            var actions = GetComponentsInChildren<ClientMenuAction>(true);
            foreach (var action in actions)
            {
                var button = action.GetComponent<Button>();
                if (button == null) continue;
                if (action.action == ClientMenuActionType.PurchaseSelected)
                {
                    purchaseButton = button;
                    if (purchaseButtonLabel == null) purchaseButtonLabel = button.GetComponentInChildren<Text>(true);
                }
                if (action.action == ClientMenuActionType.EquipSelected) equipButton = button;
                var capturedAction = action;
                UnityAction callback = () =>
                {
                    bool isBackAction = capturedAction.action == ClientMenuActionType.CloseRoomSearch ||
                                        capturedAction.action == ClientMenuActionType.LeaveRoomPreview ||
                                        (capturedAction.action == ClientMenuActionType.OpenPage &&
                                         capturedAction.index < currentPage);
                    SoundManager.Instance?.PlayCue(isBackAction ? SoundCue.UiBack : SoundCue.UiConfirm);
                    Dispatch(capturedAction.action, capturedAction.index);
                };
                button.onClick.AddListener(callback);
                buttonListeners.Add(new ButtonListener { button = button, callback = callback });
            }
        }

        // 음량 슬라이더 최대 세 개를 로컬 프로필 값에 연결합니다.
        private void BindExistingSliders()
        {
            if (volumeSliders == null) return;
            for (var i = 0; i < volumeSliders.Length && i < 3; i++)
            {
                var slider = volumeSliders[i];
                if (slider == null) continue;
                var index = i;
                UnityAction<float> callback = value => SetVolume(index, value);
                slider.onValueChanged.AddListener(callback);
                sliderListeners.Add(new SliderListener { slider = slider, callback = callback });
                var saved = i == 0 ? MushroomSurvival.GameAudioSettings.MusicVolume
                    : i == 1 ? MushroomSurvival.GameAudioSettings.EffectsVolume : profiles.Profile.masterVolume;
                slider.SetValueWithoutNotify(saved);
                RefreshVolumeIcon(i, saved);
            }
        }

        // 언어 선택값을 로컬 환경설정으로 저장합니다. 실제 번역 문자열은 별도 현지화 데이터가 필요합니다.
        private void BindLanguageDropdown()
        {
            if (languageDropdown == null) return;
            if (languageDropdown.options == null || languageDropdown.options.Count == 0)
                languageDropdown.AddOptions(new List<string> { "한국어", "English", "日本語" });
            var selected = Mathf.Clamp(profiles.Profile.languageIndex, 0, languageDropdown.options.Count - 1);
            languageDropdown.SetValueWithoutNotify(selected);
            languageListener = value =>
            {
                profiles.SetLanguageIndex(value);
                SetNotice("언어 선택이 저장되었습니다. 번역 데이터는 별도 연결이 필요합니다.");
            };
            languageDropdown.onValueChanged.AddListener(languageListener);
        }

        // 입력 제한과 안내 문구는 RoomCodeInputRule 한 곳에서 정합니다.
        private void ConfigureRoomCodeInput()
        {
            if (roomCodeInput == null) return;
            roomCodeInput.characterLimit = MushroomSurvival.RoomCodeInputRule.MaxLength;
            roomCodeInput.keyboardType = TouchScreenKeyboardType.ASCIICapable;
            roomCodeInput.onValidateInput = (_, __, added) => MushroomSurvival.RoomCodeInputRule.Filter(added);
            if (roomCodeInput.placeholder is Text placeholder)
                placeholder.text = MushroomSurvival.RoomCodeInputRule.Placeholder;
        }

        private void OpenRoomSearch()
        {
            if (roomSearchPopup == null) return;
            if (roomCodeInput != null) roomCodeInput.SetTextWithoutNotify(string.Empty);
            if (roomSearchHint != null) roomSearchHint.text = string.Empty;
            roomSearchPopup.SetActive(true);
        }

        private void CloseRoomSearch() => SetActiveIfAssigned(roomSearchPopup, false);

        // 참가에 실패하면 팝업을 다시 열어 이유를 알려 줍니다. 로비 메인 화면에 있을 때만 엽니다.
        public void PresentRoomJoinFailure(string reason = "")
        {
            if (!lobbyUiVisible || currentPage != 0) return;
            OpenRoomSearch();
            if (roomSearchHint != null)
                roomSearchHint.text = string.IsNullOrEmpty(reason) ? "방에 들어가지 못했습니다. 코드를 확인해 주세요." : reason;
        }

        // 버튼에 지정된 동작 종류에 따라 해당 처리 메서드를 호출합니다.
        private void Dispatch(ClientMenuActionType action, int index)
        {
            switch (action)
            {
                case ClientMenuActionType.OpenPage: ShowPage(index); break;
                case ClientMenuActionType.SelectCharacter: SelectCharacter(index); break;
                case ClientMenuActionType.SelectSkin: SelectSkin(index); break;
                case ClientMenuActionType.SelectVictoryPose: SelectVictoryPose(index); break;
                case ClientMenuActionType.SelectShopCategory: SelectShopCategory(index); break;
                case ClientMenuActionType.SelectCosmeticSlot: SelectCosmetic(index); break;
                case ClientMenuActionType.PurchaseSelected: PurchaseSelected(); break;
                case ClientMenuActionType.EquipSelected: EquipSelected(); break;
                case ClientMenuActionType.PreviewSelectedAudio: PreviewSelectedAudio(); break;
                case ClientMenuActionType.PreviewEquippedVictoryPose: PreviewEquippedVictoryPose(); break;
                case ClientMenuActionType.PlayEquippedCharacterVoice: PlayEquippedCharacterVoice(); break;
                case ClientMenuActionType.RetryHost: HostRetryRequested?.Invoke(); break;
                case ClientMenuActionType.JoinRoomPreview: RequestJoin(); break;
                case ClientMenuActionType.ToggleReadyPreview: ToggleReady(); break;
                case ClientMenuActionType.SubmitMessagePreview: SubmitMessage(); break;
                case ClientMenuActionType.LeaveRoomPreview: LeaveRoom(); break;
                case ClientMenuActionType.StartMatch: RequestMatchStart(); break;
                case ClientMenuActionType.QuitGame: QuitGame(); break;
                case ClientMenuActionType.OpenRoomSearch: OpenRoomSearch(); break;
                case ClientMenuActionType.CloseRoomSearch: CloseRoomSearch(); break;
            }
        }

        // 메뉴 창을 전환할 때 로비를 배경으로 유지하고 전체 화면 흐름에서는 숨깁니다.
        private void ShowPage(int index)
        {
            if (pages == null || index < 0 || index >= pages.Length) return;
            currentPage = index;
            CloseRoomSearch();
            if (index == 1) previewPose = null;
            // 상점은 왼쪽에 큰 미리보기를 두므로 로비를 뒤에 남기지 않습니다.
            var keepLobbyBehindWindow = index == 1 || index == 3 || index == 7;
            for (var i = 0; i < pages.Length; i++)
                if (pages[i] != null)
                    pages[i].SetActive(i == index || (i == 0 && keepLobbyBehindWindow));
            SetNotice(string.Empty);
            if (index == 1) { RefreshCharacter(); RefreshVictoryPoses(); }
            if (index == 2)
            {
                RefreshCosmetics();
                ResetShopScrollPosition();
            }
            RefreshPreview();
        }

        // Catalog의 인덱스로 캐릭터를 선택하고 표시를 갱신합니다.
        private void SelectCharacter(int slotIndex)
        {
            if (catalog.characters == null || slotIndex < 0 || slotIndex >= catalog.characters.Count) return;
            var entry = catalog.characters[slotIndex];
            if (!IsSelectableCharacter(entry) || takenCharacters.Contains(entry.id)) return;
            profiles.SelectCharacter(entry.id);
            CharacterSelectionChanged?.Invoke(entry.id);
            RefreshCharacter();
            RefreshVictoryPoses();
            RefreshCosmetics();
        }

        // 방의 다른 플레이어가 쓰는 캐릭터를 비활성화합니다. assigned는 내 선택이 겹쳐 방에서 배정받은 캐릭터입니다.
        public void PresentTakenCharacters(IReadOnlyCollection<ClientCharacterId> taken, ClientCharacterId? assigned)
        {
            if (profiles == null) return;
            var changed = !takenCharacters.SetEquals(taken);
            takenCharacters.Clear();
            takenCharacters.UnionWith(taken);
            if (assigned.HasValue && assigned.Value != SelectedCharacter)
            {
                profiles.SelectCharacter(assigned.Value);
                RefreshVictoryPoses();
                SetNotice("다른 플레이어가 선택한 캐릭터라 다른 캐릭터로 배정되었습니다.");
            }
            else if (changed)
            {
                // Buttons only: re-presenting the preview model here would show it again while a match loads.
                var character = catalog.FindCharacter(SelectedCharacter);
                if (character != null) RefreshCharacterSlots(character);
            }
        }

        // 아래 줄의 스킨을 선택합니다. 보유한 스킨은 바로 장착하고, 잠긴 스킨은 구매 방법을 알려 줍니다.
        private void SelectSkin(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= visibleSkins.Count) return;
            var skin = visibleSkins[slotIndex];
            if (!economy.Owns(skin.id))
            {
                if (lobbyStatus != null) lobbyStatus.text = $"{skin.DisplayNameFor(SelectedCharacter)}은(는) 잠겨 있습니다. 상점에서 구매하세요.";
                return;
            }
            economy.TryEquip(skin.id, out var message);
            if (lobbyStatus != null) lobbyStatus.text = message;
        }

        // 선택한 캐릭터가 쓸 수 있는 스킨을 보유·잠금·장착 상태와 함께 보여 줍니다.
        private void RefreshSkinRow()
        {
            if (catalog == null || profiles == null || economy == null) return;
            var character = profiles.Profile.selectedCharacter;
            visibleSkins.Clear();
            if (catalog.cosmetics != null)
                foreach (var item in catalog.cosmetics)
                    if (item != null && item.kind == ClientCosmeticKind.Skin &&
                        (item.character == ClientCharacterId.Any || item.character == character))
                        visibleSkins.Add(item);

            if (skinRowTitle != null)
                skinRowTitle.text = $"{catalog.FindCharacter(character)?.displayName} 스킨 선택";
            var equippedId = profiles.Profile.LoadoutFor(character)?.equippedSkinId;
            for (var i = 0; i < skinSlots.Length; i++)
            {
                var slot = skinSlots[i];
                if (slot == null) continue;
                var shown = i < visibleSkins.Count;
                if (slot.root != null) slot.root.SetActive(shown);
                if (!shown) continue;
                var skin = visibleSkins[i];
                var owned = economy.Owns(skin.id);
                var equipped = owned && skin.id == equippedId;
                var badged = PresentBadge(slot.badge, slot.selectionRing, skin.BadgeFor(character), owned, equipped);
                if (slot.label != null)
                {
                    slot.label.text = skin.DisplayNameFor(character);
                    slot.label.gameObject.SetActive(!badged);
                }
                if (slot.statusLabel != null)
                {
                    slot.statusLabel.text = equipped ? "사용 중" : owned ? "보유중" : $"잠김 · {skin.price:N0} 잎";
                    slot.statusLabel.gameObject.SetActive(!badged);
                }
                if (slot.badgeCaption != null)
                {
                    slot.badgeCaption.text = $"잠김 · {skin.price:N0} 잎";
                    slot.badgeCaption.gameObject.SetActive(badged && !owned);
                }
                if (slot.icon != null)
                {
                    slot.icon.color = SwatchColor(owned);
                    slot.icon.gameObject.SetActive(!badged);
                }
                var width = badged ? slot.badgeWidth : slot.textWidth;
                if (width > 0f && slot.root != null && slot.root.transform is RectTransform rect)
                    rect.sizeDelta = new Vector2(width, rect.sizeDelta.y);
                if (slot.button != null && slot.button.image != null)
                    slot.button.image.color = badged ? Color.clear
                        : equipped ? new Color(.72f, .93f, .7f, 1f)
                        : owned ? new Color(.97f, .97f, .95f, 1f) : new Color(.55f, .55f, .56f, 1f);
            }
        }

        // 아이콘이 있으면 상태에 맞는 그림과 선택 테두리를 보여 주고 true를 반환합니다.
        private static bool PresentBadge(Image badge, GameObject ring, ClientSkinBadge art, bool active, bool selected)
        {
            var shown = badge != null && art != null;
            if (badge != null)
            {
                badge.gameObject.SetActive(shown);
                if (shown) badge.sprite = active ? art.active : art.inactive;
            }
            SetActiveIfAssigned(ring, shown && selected);
            return shown;
        }

        private static Color SwatchColor(bool owned)
        {
            var color = new Color(.82f, .78f, .7f, 1f);
            if (!owned) color = Color.Lerp(color, Color.black, .45f);
            return color;
        }

        // 현재 클라이언트의 로비 모델에 장착 스킨 프리팹을 제공합니다.
        private GameObject GetLocalSkinModelPrefab()
        {
            if (profiles == null || catalog == null) return null;
            return catalog.ResolveModelPrefab(EquippedSkinId, profiles.Profile.selectedCharacter);
        }

        // 다른 플레이어의 로비 모델은 방 슬롯에 복제된 캐릭터와 스킨 ID로 고릅니다.
        private GameObject GetRemoteSkinModelPrefab(MushroomSurvival.LobbySlotData slot) =>
            catalog.ResolveModelPrefab(slot.SkinId.ToString(), ClientMenuCatalog.ToClientCharacterId(slot.CharacterId));

        // 선택한 캐릭터가 지금 입고 있는 스킨의 카탈로그 ID입니다. 프로필이 없으면 기본 스킨입니다.
        public string EquippedSkinId
        {
            get
            {
                var loadout = profiles?.Profile?.LoadoutFor(profiles.Profile.selectedCharacter);
                return string.IsNullOrEmpty(loadout?.equippedSkinId) ? ClientMenuCatalog.DefaultSkinId : loadout.equippedSkinId;
            }
        }

        // 보유한 스킨을 선택한 캐릭터에 장착합니다. 스킨 줄에서 스킨을 누르는 것과 같은 규칙입니다.
        public bool TryEquipSkin(string skinId, out string message)
        {
            if (economy == null) { message = string.Empty; return false; }
            return economy.TryEquip(skinId, out message);
        }

        // 승리 모션을 누르면 내 캐릭터가 그 자세를 한 모습을 보여 주고, 보유한 모션이면 장착합니다.
        private void SelectVictoryPose(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= visibleVictoryPoses.Count) return;
            previewPose = visibleVictoryPoses[slotIndex];
            if (economy.Owns(previewPose.id)) economy.TryEquip(previewPose.id, out _);
            RefreshVictoryPoses();
            RefreshPreview();
        }
        // 상점 분류를 바꾸고 해당 상품 목록을 다시 표시합니다.
        private void SelectShopCategory(int categoryIndex)
        {
            if (!Enum.IsDefined(typeof(ClientCosmeticKind), categoryIndex)) return;
            if (pages != null && pages.Length > 2 && pages[2] != null) pages[2].SetActive(true);
            currentPage = 2;
            shopCategoryFilter = categoryIndex;
            selectedCosmetic = null;
            RefreshCosmetics();
            ResetShopScrollPosition();
        }

        // 카테고리별 상품 수가 달라질 때 이전 스크롤 위치 때문에 목록이 빈 것처럼 보이지 않게 합니다.
        private void ResetShopScrollPosition()
        {
            if (shopScrollRect == null && pages != null && pages.Length > 2 && pages[2] != null)
                shopScrollRect = pages[2].GetComponentInChildren<ScrollRect>(true);
            if (shopScrollRect == null) return;

            shopScrollRect.StopMovement();
            if (shopScrollRect.content != null)
            {
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(shopScrollRect.content);
                Canvas.ForceUpdateCanvases();
            }
            shopScrollRect.verticalNormalizedPosition = 1f;
        }

        // 현재 상품 목록에서 선택 상품을 지정합니다.
        private void SelectCosmetic(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= visibleCosmetics.Count) return;
            selectedCosmetic = visibleCosmetics[slotIndex];
            SetNotice(string.Empty);
            RefreshCosmetics();
        }

        // 선택한 상품을 로컬 재화로 구매합니다.
        private void PurchaseSelected()
        {
            if (selectedCosmetic == null) { SetNotice("상품을 먼저 선택하세요."); return; }
            economy.TryPurchase(selectedCosmetic.id, out var message);
            RefreshCosmetics();
            SetNotice(message);
        }

        // 선택한 보유 상품을 현재 캐릭터에 장착합니다.
        private void EquipSelected()
        {
            if (selectedCosmetic == null) { SetNotice("상품을 먼저 선택하세요."); return; }
            economy.TryEquip(selectedCosmetic.id, out var message);
            RefreshCharacter();
            RefreshCosmetics();
            SetNotice(message);
        }

        // 선택 상품에 연결된 오디오 미리보기를 재생합니다.
        private void PreviewSelectedAudio()
        {
            if (selectedCosmetic == null || selectedCosmetic.previewAudio == null ||
                (SoundManager.Instance == null && previewAudio == null))
            {
                SetNotice("연결된 사운드 미리보기 에셋이 없습니다.");
                return;
            }
            if (SoundManager.Instance != null)
            {
                SoundManager.Instance.PlayClip(selectedCosmetic.previewAudio);
            }
            else
            {
                previewAudio.Stop();
                previewAudio.clip = selectedCosmetic.previewAudio;
                previewAudio.volume = MushroomSurvival.GameAudioSettings.EffectsVolume;
                previewAudio.Play();
            }
            SetNotice(selectedCosmetic.DisplayNameFor(SelectedCharacter) + " 미리 듣기");
        }

        // 승리 모션 창을 열어 장착한 모션을 보여 줍니다.
        private void PreviewEquippedVictoryPose() => ShowPage(1);

        // 장착한 캐릭터 음성을 한 번 재생합니다.
        private void PlayEquippedCharacterVoice()
        {
            var loadout = profiles.Profile.LoadoutFor(profiles.Profile.selectedCharacter);
            var voice = catalog.FindCosmetic(loadout?.equippedVoiceId);
            if (voice == null || voice.characterAudio == null ||
                (SoundManager.Instance == null && previewAudio == null))
            {
                SetNotice("장착한 캐릭터 사운드가 연결되지 않았습니다.");
                return;
            }
            if (SoundManager.Instance != null)
                SoundManager.Instance.PlayClip(voice.characterAudio);
            else
                previewAudio.PlayOneShot(voice.characterAudio, MushroomSurvival.GameAudioSettings.EffectsVolume);
            SetNotice("장착한 캐릭터 사운드를 재생합니다.");
        }

        // 입력한 방 코드로 참가를 요청합니다.
        private void RequestJoin()
        {
            var code = MushroomSurvival.RoomCodeInputRule.Normalize(roomCodeInput != null ? roomCodeInput.text : null);
            if (code.Length == 0)
            {
                if (roomSearchHint != null) roomSearchHint.text = "참가할 방 코드를 입력하세요.";
                return;
            }
            CloseRoomSearch();
            if (RoomJoinRequested != null) RoomJoinRequested(code);
            else if (lobbyStatus != null) lobbyStatus.text = $"방 코드 {code} 참가 요청 미리보기";
        }

        // 실제 방 나가기는 네트워크 브리지가 처리하며, 연결되지 않은 미리보기에서는 안내만 표시합니다.
        // 나간 뒤에는 SessionManager가 자기 방을 다시 열고, 그 상태가 화면에 반영됩니다.
        private void LeaveRoom()
        {
            if (RoomLeaveRequested != null) RoomLeaveRequested();
            else if (lobbyStatus != null) lobbyStatus.text = "방 나가기 미리보기 · 네트워크 연결이 필요합니다.";
        }

        private void RequestMatchStart()
        {
            MatchStartRequested?.Invoke();
        }

        public void PresentCharacterSyncMessage(string message)
        {
            if (lobbyStatus != null)
                lobbyStatus.text = message;
        }

        internal static ClientCharacterId ToMenuCharacterId(int characterId) =>
            ClientMenuCatalog.ToClientCharacterId(characterId);

        // SessionManager의 실제 상태와 참가 코드를 현재 씬 UI에 반영합니다.
        public void PresentNetworkState(MushroomSurvival.SessionData state)
        {
            if (state == null) return;

            var inRoom = state.Status == MushroomSurvival.SessionStatus.Lobby && !string.IsNullOrWhiteSpace(state.JoinCode);
            SetActiveIfAssigned(roomInfoRoot, inRoom);
            if (roomCodeLabel != null) roomCodeLabel.text = inRoom ? $"방 코드 : {state.JoinCode}" : string.Empty;

            // 방 안에서는 알릴 내용이 있을 때만 문구를 남기고, 그 밖의 연결 상태는 항상 알려 줍니다.
            var statusText = state.Status switch
            {
                MushroomSurvival.SessionStatus.Offline => "오프라인",
                MushroomSurvival.SessionStatus.Connecting => "방 연결 중...",
                MushroomSurvival.SessionStatus.Leaving => "방에서 나가는 중...",
                MushroomSurvival.SessionStatus.Failed => "연결 실패",
                _ => string.Empty
            };
            if (!string.IsNullOrWhiteSpace(state.Message))
                statusText = statusText.Length == 0 ? state.Message : statusText + "\n" + state.Message;
            if (lobbyStatus != null) lobbyStatus.text = statusText;

            var isOffline = state.Status == MushroomSurvival.SessionStatus.Offline ||
                            state.Status == MushroomSurvival.SessionStatus.Failed;
            var isLobby = state.Status == MushroomSurvival.SessionStatus.Lobby;
            // 내 방(또는 방이 없을 때)에서는 다른 방을 찾고, 다른 사람의 방에서는 나갑니다.
            var inOtherRoom = isLobby && !state.LocalIsHost;
            var canSearch = isOffline || (isLobby && state.LocalIsHost);
            if (!canSearch) CloseRoomSearch();
            SetActiveIfAssigned(roomButtonRoot, isOffline || isLobby);
            SetAction(roomButtonRoot, inOtherRoom
                ? ClientMenuActionType.LeaveRoomPreview : ClientMenuActionType.OpenRoomSearch);
            if (roomButtonLabel != null) roomButtonLabel.text = inOtherRoom ? "방 나가기" : "방 찾기";
            SetActiveIfAssigned(roomMessageButtonRoot, isLobby);
            SetActiveIfAssigned(chatPreviewRoot, isLobby);

            // 방은 앱 실행 시 자동으로 열립니다. 이 버튼은 방장의 시작, 또는 실패했을 때의 재시도입니다.
            // 게스트에게는 인원만 보여 주고 누를 수 없습니다.
            var hasEnoughPlayers = state.PlayerCount >= MushroomSurvival.LobbySettings.MinimumPlayersToStart;
            SetActiveIfAssigned(startButtonRoot, isOffline || isLobby);
            SetAction(startButtonRoot, isOffline ? ClientMenuActionType.RetryHost : ClientMenuActionType.StartMatch);
            if (startButtonRoot != null && startButtonRoot.TryGetComponent<Button>(out var startButton))
                startButton.interactable = isOffline || (isLobby && state.LocalIsHost && hasEnoughPlayers);
            if (startButtonLabel != null)
                startButtonLabel.text = isOffline
                    ? "다시 시도"
                    : $"play ({state.PlayerCount}/{MushroomSurvival.LobbySettings.PlayerCount})";
        }

        private static void SetAction(GameObject target, ClientMenuActionType type)
        {
            if (target != null && target.TryGetComponent<ClientMenuAction>(out var action))
                action.action = type;
        }

        // LobbySceneController decides when the lobby menu is on screen.
        public void SetLobbyUiVisible(bool visible)
        {
            lobbyUiVisible = visible;
            RefreshPreview();

            if (menuCanvasRoot == null && pages != null && pages.Length > 0 && pages[0] != null)
                menuCanvasRoot = pages[0].transform.parent != null ? pages[0].transform.parent.gameObject : null;

            if (menuCanvasRoot != null && menuCanvasRoot.activeSelf != visible)
                menuCanvasRoot.SetActive(visible);
            if (enabled != visible)
                enabled = visible;
        }

        private static void SetActiveIfAssigned(GameObject target, bool active)
        {
            if (target != null && target.activeSelf != active)
                target.SetActive(active);
        }

        // 네트워크와 무관한 로컬 준비 상태 표시를 전환합니다.
        private void ToggleReady()
        {
            locallyReady = !locallyReady;
            if (lobbyStatus != null) lobbyStatus.text = locallyReady ? "로컬 준비 완료" : "로컬 준비 해제";
        }

        // 입력 메시지를 로컬 기록에 추가하고 최근 여섯 줄을 표시합니다.
        private void SubmitMessage()
        {
            var message = messageInput != null ? messageInput.text.Trim() : string.Empty;
            if (string.IsNullOrEmpty(message)) { SetNotice("메시지를 입력하세요."); return; }
            MessageSubmittedPreview?.Invoke(message);
            recentMessages.Add(message);
            if (recentMessages.Count > 6) recentMessages.RemoveAt(0);
            if (messageHistory != null) messageHistory.text = string.Join("\n", recentMessages);
            ShowChatPreview(message);
            if (messageInput != null) messageInput.text = string.Empty;
        }

        // 로비 왼쪽 아래에는 마지막 메시지 한 줄만 보여 줍니다.
        private void ShowChatPreview(string message)
        {
            if (chatPreviewLabel == null) return;
            if (string.IsNullOrEmpty(message))
            {
                chatPreviewLabel.text = "채팅 메시지가 없습니다.";
                return;
            }
            var line = $"{catalog.FindCharacter(SelectedCharacter)?.displayName} : {message.Replace('\n', ' ')}";
            chatPreviewLabel.text = line.Length > ChatPreviewLength
                ? line.Substring(0, ChatPreviewLength) + "..." : line;
        }

        private static void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // 슬라이더 순서에 따라 효과음·배경음·전체 음량을 로컬 프로필에 저장합니다.
        private void SetVolume(int index, float value)
        {
            RefreshVolumeIcon(index, value);
            // Rows: 0 = background music, 1 = sound effects (both in GameAudioSettings), 2 = master.
            if (index == 0) MushroomSurvival.GameAudioSettings.SetMusicVolume(value);
            else if (index == 1) MushroomSurvival.GameAudioSettings.SetEffectsVolume(value);
            else
            {
                var profile = profiles.Profile;
                AudioListener.volume = value;
                profiles.SetVolumes(value, profile.musicVolume, profile.effectsVolume);
            }
        }

        private void RefreshVolumeIcon(int index, float value)
        {
            if (index >= skin.volumeIcons.Length || skin.volumeIcons[index] == null) return;
            skin.volumeIcons[index].sprite = value > 0f ? skin.speakerOn : skin.speakerOff;
        }

        // 주요 메뉴 화면의 표시 데이터를 모두 갱신합니다.
        private void RefreshAll()
        {
            RefreshCurrency();
            RefreshCharacter();
            RefreshVictoryPoses();
            RefreshCosmetics();
        }

        // 현재 로컬 재화 표시를 갱신합니다.
        private void RefreshCurrency()
        {
            // 로비는 코인 아이콘 옆에 숫자만 씁니다.
            if (currencyLabel != null) currencyLabel.text = MushroomSurvival.PlayerWallet.Balance.ToString();
            if (shopCurrencyLabel != null) shopCurrencyLabel.text = $"보유 {MushroomSurvival.PlayerWallet.Balance:N0} 잎";
        }

        // 선택 캐릭터 정보와 슬롯, 초상화 및 모델 미리보기를 갱신합니다.
        private void RefreshCharacter()
        {
            if (catalog == null || profiles == null) return;
            var character = catalog.FindCharacter(profiles.Profile.selectedCharacter);
            if (!IsSelectableCharacter(character)) return;
            if (characterDetails != null)
            {
                var profile = profiles.Profile;
                var loadout = profile.LoadoutFor(character.id);
                characterDetails.text = $"{character.displayName}\n{character.description}\n고유 스킬 보유: {(character.hasAssignedSkill ? "보유" : "미보유")}\n스킨: {CosmeticName(loadout?.equippedSkinId, character.id)} · 사운드: {CosmeticName(loadout?.equippedVoiceId)} · 승리 포즈: {CosmeticName(loadout?.equippedVictoryPoseId)}";
            }
            if (characterPortrait != null && character.portrait != null) characterPortrait.sprite = character.portrait;
            RefreshCharacterSlots(character);
            RefreshSkinRow();
            if (lobbyPreview != null) lobbyPreview.Redress();
            RefreshPreview();
        }

        private void RefreshCharacterSlots(ClientCharacterDefinition character)
        {
            for (var i = 0; i < characterSlots.Length; i++)
            {
                var slot = characterSlots[i];
                if (slot == null) continue;
                var definition = catalog.characters != null && i < catalog.characters.Count ? catalog.characters[i] : null;
                var selectable = IsSelectableCharacter(definition);
                var selected = selectable && definition.id == character.id;
                var taken = selectable && !selected && takenCharacters.Contains(definition.id);
                if (slot.button != null)
                {
                    slot.button.gameObject.SetActive(selectable);
                    slot.button.interactable = selectable && !selected && !taken;
                }
                if (!selectable) continue;
                var art = catalog.FindCosmetic(ClientMenuCatalog.DefaultSkinId)?.BadgeFor(definition.id);
                var badged = PresentBadge(slot.badge, slot.selectionRing, art, !taken, selected);
                if (slot.label != null)
                {
                    slot.label.text = definition.displayName + (selected ? " ✓" : string.Empty);
                    slot.label.gameObject.SetActive(!badged);
                }
                if (slot.portrait != null && definition.portrait != null) slot.portrait.sprite = definition.portrait;
            }
        }

        private static bool IsSelectableCharacter(ClientCharacterDefinition character)
        {
            return character != null && character.id != ClientCharacterId.Any;
        }

        // 선택 캐릭터가 쓸 수 있는 승리 모션을 보유·잠금·장착 상태와 함께 보여 줍니다.
        private void RefreshVictoryPoses()
        {
            visibleVictoryPoses.Clear();
            if (catalog == null || profiles == null || economy == null) return;
            var character = profiles.Profile.selectedCharacter;
            if (catalog.cosmetics != null)
                foreach (var item in catalog.cosmetics)
                    if (item != null && item.kind == ClientCosmeticKind.VictoryPose &&
                        (item.character == ClientCharacterId.Any || item.character == character))
                        visibleVictoryPoses.Add(item);

            PresentEmptyNotice(victoryEmptyNotice,
                HasProduct(ClientCosmeticKind.VictoryPose) ? null : "새 승리 모션 준비 중");
            var equippedId = profiles.Profile.LoadoutFor(character)?.equippedVictoryPoseId;
            for (var i = 0; i < victoryPoseSlots.Length; i++)
            {
                var slot = victoryPoseSlots[i];
                if (slot == null) continue;
                var hasPose = i < visibleVictoryPoses.Count;
                if (slot.root != null) slot.root.SetActive(hasPose);
                if (!hasPose) continue;
                var pose = visibleVictoryPoses[i];
                var owned = economy.Owns(pose.id);
                var equipped = owned && pose.id == equippedId;
                if (slot.label != null) slot.label.text = pose.displayName;
                if (slot.icon != null) slot.icon.color = SwatchColor(owned);
                if (slot.statusLabel != null)
                    slot.statusLabel.text = equipped ? "사용 중" : owned ? "보유중" : $"잠김 · {pose.price:N0} 잎";
                if (slot.button != null && slot.button.image != null)
                    slot.button.image.color = pose == previewPose && !equipped ? new Color(.62f, .76f, .95f, 1f)
                        : equipped ? new Color(.72f, .93f, .7f, 1f)
                        : owned ? new Color(.97f, .97f, .95f, 1f) : new Color(.55f, .55f, .56f, 1f);
            }
        }

        // 상점이나 승리 모션 창이 열려 있을 때만 큰 미리보기를 켭니다. 상점은 선택한 상품을, 승리 모션 창은
        // 선택한(없으면 장착한) 모션을 내 캐릭터에게 적용해 보여 줍니다.
        private void RefreshPreview()
        {
            if (characterPresenter == null || catalog == null || profiles == null) return;
            if (!lobbyUiVisible || (currentPage != 1 && currentPage != 2))
            {
                characterPresenter.Hide();
                return;
            }

            var character = profiles.Profile.selectedCharacter;
            var loadout = profiles.Profile.LoadoutFor(character);
            var skin = catalog.FindCosmetic(loadout?.equippedSkinId);
            ClientCosmeticDefinition pose = null;
            if (currentPage == 1)
                pose = previewPose ?? catalog.FindCosmetic(loadout?.equippedVictoryPoseId);
            else if (selectedCosmetic != null && selectedCosmetic.kind == ClientCosmeticKind.Skin)
                skin = selectedCosmetic;
            else if (selectedCosmetic != null && selectedCosmetic.kind == ClientCosmeticKind.VictoryPose)
                pose = selectedCosmetic;

            var posing = characterPresenter.Show(character, skin, pose);
            var name = catalog.FindCharacter(character)?.displayName;
            var title = $"{name} · {(pose != null ? pose.displayName : skin != null ? skin.DisplayNameFor(character) : "기본")}";
            if (pose != null && pose.victoryPoseIndex >= 0 && !posing)
                title += "\n모션 클립이 아직 없어 기본 자세로 보여 줍니다.";
            if (currentPage == 2)
            {
                if (shopPreviewTitle != null) shopPreviewTitle.text = title;
            }
            else if (victoryPoseStatus != null)
            {
                if (pose != null && !economy.Owns(pose.id))
                    title += $"\n잠긴 모션입니다. 상점에서 {pose.price:N0} 잎에 구매하세요.";
                victoryPoseStatus.text = title;
            }
        }

        // 현재 캐릭터와 상품 분류에 맞는 상점 슬롯을 갱신합니다.
        private void RefreshCosmetics()
        {
            visibleCosmetics.Clear();
            if (catalog.cosmetics != null)
                foreach (var item in catalog.cosmetics)
                    if (item != null && MatchesShopCategory(item.kind) &&
                        (item.character == ClientCharacterId.Any || item.character == profiles.Profile.selectedCharacter))
                        visibleCosmetics.Add(item);

            for (var i = 0; i < cosmeticSlots.Length; i++)
            {
                var slot = cosmeticSlots[i];
                if (slot == null) continue;
                var hasItem = i < visibleCosmetics.Count;
                if (slot.root != null) slot.root.SetActive(hasItem);
                if (!hasItem) continue;
                var item = visibleCosmetics[i];
                if (slot.label != null) slot.label.text = item.DisplayNameFor(profiles.Profile.selectedCharacter);
                var badged = PresentBadge(slot.badge, slot.selectionRing,
                    item.BadgeFor(profiles.Profile.selectedCharacter), economy != null && economy.Owns(item.id), false);
                if (slot.icon != null)
                {
                    slot.icon.gameObject.SetActive(!badged);
                    if (item.icon != null) slot.icon.sprite = item.icon;
                    slot.icon.color = item.icon != null ? Color.white : SwatchColor(true);
                }
                if (slot.statusLabel != null)
                {
                    var owned = economy != null && economy.Owns(item.id);
                    slot.statusLabel.text = owned ? "보유중" : $"{item.price:N0} 잎";
                    slot.statusLabel.color = owned ? skin.ownedText
                        : CanAfford(item) ? skin.affordableText : skin.expensiveText;
                }
            }
            PresentEmptyNotice(shopEmptyNotice, EmptyShopMessage());
            if (selectedCosmetic != null && !visibleCosmetics.Contains(selectedCosmetic)) selectedCosmetic = null;
            RefreshSelectedCosmetic();
            for (var i = 0; i < shopTabButtons.Length; i++)
                if (shopTabButtons[i] != null && shopTabButtons[i].image != null)
                    PresentShopTab(shopTabButtons[i].image, i, i == shopCategoryFilter);
            for (var i = 0; i < cosmeticSlots.Length && i < visibleCosmetics.Count; i++)
                if (cosmeticSlots[i]?.button != null && cosmeticSlots[i].button.image != null)
                    cosmeticSlots[i].button.image.color = visibleCosmetics[i] == selectedCosmetic
                        ? skin.shopCardSelected : skin.shopCard;
        }

        private void PresentShopTab(Image image, int kind, bool selected)
        {
            var sprites = selected ? skin.shopTabSelected : skin.shopTabNormal;
            if (kind < sprites.Length && sprites[kind] != null)
            {
                image.sprite = sprites[kind];
                image.color = Color.white;
                return;
            }
            image.color = selected ? new Color(.2f, .36f, .52f, 1f) : new Color(.13f, .13f, .11f, 1f);
        }

        // UI의 Skin&Sound 분류는 스킨과 음성을 함께 보여주고, Victory Motion은 포즈만 보여줍니다.
        private bool MatchesShopCategory(ClientCosmeticKind kind)
        {
            if (shopCategoryFilter < 0) return true;
            if (shopCategoryFilter == (int)ClientCosmeticKind.Skin)
                return kind == ClientCosmeticKind.Skin || kind == ClientCosmeticKind.Voice;
            return (int)kind == shopCategoryFilter;
        }

        // 열린 탭이 다루는 분류 가운데 살 수 있는 상품이 없는 것을 알려 줍니다. 무료 기본 상품은 세지 않습니다.
        private string EmptyShopMessage()
        {
            if (shopCategoryFilter == (int)ClientCosmeticKind.VictoryPose)
                return HasProduct(ClientCosmeticKind.VictoryPose) ? null : "새 승리 모션 준비 중";
            return HasProduct(ClientCosmeticKind.Voice) ? null : "음성 상품 준비 중";
        }

        // 선택 캐릭터가 쓸 수 있는 유료 상품이 카탈로그에 있는지 확인합니다.
        private bool HasProduct(ClientCosmeticKind kind)
        {
            if (catalog.cosmetics == null || profiles == null) return false;
            var character = profiles.Profile.selectedCharacter;
            return catalog.cosmetics.Exists(item => item != null && item.kind == kind && item.price > 0 &&
                (item.character == ClientCharacterId.Any || item.character == character));
        }

        private static void PresentEmptyNotice(Text label, string message)
        {
            if (label == null) return;
            if (message != null) label.text = message;
            label.gameObject.SetActive(message != null);
        }

        // 선택 상품의 상세 설명과 미리보기 이미지를 갱신합니다.
        private void RefreshSelectedCosmetic()
        {
            if (selectedCosmetic == null)
            {
                if (shopDetails != null) shopDetails.text = catalog.cosmetics == null || catalog.cosmetics.Count == 0 ? "등록된 상품이 없습니다." : "상품을 선택하세요.";
                RefreshPurchaseButton(null);
                RefreshEquipButton(null);
                RefreshPreview();
                return;
            }
            var state = economy.Owns(selectedCosmetic.id) ? "보유 중" : $"가격: {selectedCosmetic.price:N0} 잎";
            if (shopDetails != null) shopDetails.text = $"{selectedCosmetic.DisplayNameFor(SelectedCharacter)}\n{selectedCosmetic.DescriptionFor(SelectedCharacter)}\n{state}";
            if (cosmeticPreviewImage != null && selectedCosmetic.previewSprite != null) cosmeticPreviewImage.sprite = selectedCosmetic.previewSprite;
            RefreshPurchaseButton(selectedCosmetic);
            RefreshEquipButton(selectedCosmetic);
            RefreshPreview();
        }

        private static bool CanAfford(ClientCosmeticDefinition item) => MushroomSurvival.PlayerWallet.Balance >= item.price;

        // 보유한 상품만 장착할 수 있고, 이미 장착한 상품은 다시 누를 필요가 없습니다.
        private void RefreshEquipButton(ClientCosmeticDefinition item)
        {
            if (equipButton == null) return;
            var loadout = profiles?.Profile.LoadoutFor(profiles.Profile.selectedCharacter);
            var equipped = item != null && loadout != null && (item.id == loadout.equippedSkinId ||
                item.id == loadout.equippedVoiceId || item.id == loadout.equippedVictoryPoseId);
            equipButton.interactable = item != null && economy.Owns(item.id) && !equipped;
            var label = equipButton.GetComponentInChildren<Text>(true);
            if (label != null) label.text = equipped ? "장착 중" : "장착";
        }

        // 선택 상품의 가격 또는 보유 상태를 구매 버튼 텍스트에 표시합니다.
        private void RefreshPurchaseButton(ClientCosmeticDefinition item)
        {
            if (purchaseButton == null && purchaseButtonLabel == null) return;
            if (purchaseButton != null && !purchaseButton.gameObject.activeSelf)
                purchaseButton.gameObject.SetActive(true);
            var owned = item != null && economy != null && economy.Owns(item.id);
            var canBuy = item != null && !owned && CanAfford(item);
            if (purchaseButtonLabel != null)
            {
                purchaseButtonLabel.text = item == null ? "상품 선택" : owned ? "보유중"
                    : canBuy ? $"{item.price:N0} 잎 구매" : "코인 부족";
                purchaseButtonLabel.color = canBuy ? skin.purchaseReadyText : skin.purchaseBlockedText;
            }
            if (purchaseButton != null) purchaseButton.interactable = canBuy;
        }

        // 코스메틱 ID를 이름으로 변환하며 찾지 못하면 기본값을 표시합니다.
        private string CosmeticName(string id, ClientCharacterId character = ClientCharacterId.Any)
        {
            var item = catalog.FindCosmetic(id);
            return item != null ? item.DisplayNameFor(character) : "기본";
        }

        // 프로필이 바뀌면 관련 메뉴 표시를 다시 갱신합니다.
        private void OnProfileChanged(ClientProfile _)
        {
            RefreshCurrency();
            RefreshCharacter();
            RefreshCosmetics();
            var skinId = EquippedSkinId;
            if (skinId != notifiedSkinId)
            {
                notifiedSkinId = skinId;
                SkinSelectionChanged?.Invoke(skinId);
            }
        }

        // 재화나 보유 목록이 바뀌면 모델 미리보기는 건드리지 않고 표시만 갱신합니다.
        private void OnWalletChanged()
        {
            RefreshCurrency();
            RefreshSkinRow();
            RefreshVictoryPoses();
            RefreshCosmetics();
        }

        // 연결된 안내 텍스트에 메시지를 표시합니다.
        private void SetNotice(string message)
        {
            if (noticeLabel != null) noticeLabel.text = message;
        }
    }
}









