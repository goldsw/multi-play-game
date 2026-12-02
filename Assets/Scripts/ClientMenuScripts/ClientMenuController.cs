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
    }

    /// <summary>
    /// 씬에 미리 배치된 UI를 클라이언트 데이터에 연결합니다. Canvas와 컨트롤은 Inspector에서 지정합니다.
    /// 이 클래스는 UI 오브젝트를 생성·복제·삭제하지 않습니다.
    /// </summary>
    public sealed class ClientMenuController : MonoBehaviour
    {
        // 외부 로컬 코드가 방 생성/참가 미리보기 요청을 구독하는 이벤트입니다.
        public event Action<string, bool> RoomRequestPreview;
        // 네트워크 브리지가 현재 방 나가기 버튼 요청을 구독합니다.
        public event Action RoomLeaveRequested;
        public event Action MatchStartRequested;
        public event Action<ClientCharacterId> CharacterSelectionChanged;
        // 외부 로컬 코드가 메시지 제출 미리보기를 구독하는 이벤트입니다.
        public event Action<string> MessageSubmittedPreview;

        // 데이터 에셋, Presenter 및 씬에 미리 만든 페이지·슬롯 참조입니다.
        [Header("Data and empty page groups")]
        [SerializeField] private ClientMenuCatalog catalog;
        [SerializeField] private ClientCharacterPresenter characterPresenter;
        [Tooltip("The scene-authored lobby Canvas root to hide while another scene is active.")]
        [SerializeField] private GameObject menuCanvasRoot;
        [Tooltip("Button actions activate the selected group and deactivate every other group.")]
        [SerializeField] private GameObject[] pages = new GameObject[8];
        [SerializeField] private ClientMenuCharacterSlot[] characterSlots = Array.Empty<ClientMenuCharacterSlot>();
        [SerializeField] private ClientMenuCosmeticSlot[] victoryPoseSlots = Array.Empty<ClientMenuCosmeticSlot>();
        [SerializeField] private Text victoryPoseStatus;
        [SerializeField] private ClientMenuCosmeticSlot[] cosmeticSlots = Array.Empty<ClientMenuCosmeticSlot>();
        [SerializeField] private Text[] itemRows = Array.Empty<Text>();
        [Tooltip("상점 구매 버튼에 붙은 기존 Text를 런타임에 갱신합니다.")]
        [SerializeField] private Button purchaseButton;
        [SerializeField] private Text purchaseButtonLabel;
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
        [Header("Existing room flow controls")]
        [SerializeField] private GameObject roomCodeEntryRoot;
        [SerializeField] private GameObject roomJoinButtonRoot;
        [SerializeField] private GameObject roomCreateStartButtonRoot;
        [SerializeField] private Text roomCreateStartButtonLabel;
        [SerializeField] private GameObject roomLeaveButtonRoot;
        [SerializeField] private GameObject roomMessageButtonRoot;
        [SerializeField] private Text roomHostIndicatorLabel;
        [SerializeField] private Text rewardDetails;
        [Header("Existing match result labels")]
        [SerializeField] private Text matchResultTitle;
        [SerializeField] private Text[] matchResultRows = Array.Empty<Text>();
        [SerializeField] private Text messageHistory;

        // 입력 필드, 음량 슬라이더와 미리보기 AudioSource입니다.
        [Header("Existing scene inputs, sliders, and audio source")]
        [SerializeField] private InputField roomCodeInput;
        [SerializeField] private InputField messageInput;
        [SerializeField] private Slider[] volumeSliders = Array.Empty<Slider>();
        [SerializeField] private Dropdown languageDropdown;
        [SerializeField] private AudioSource previewAudio;

        private readonly List<ClientCosmeticDefinition> visibleCosmetics = new List<ClientCosmeticDefinition>();
        private readonly List<ClientCosmeticDefinition> visibleVictoryPoses = new List<ClientCosmeticDefinition>();
        private readonly List<ButtonListener> buttonListeners = new List<ButtonListener>();
        private readonly List<SliderListener> sliderListeners = new List<SliderListener>();
        private UnityAction<int> languageListener;
        private readonly List<string> recentMessages = new List<string>();
        private ClientProfileStore profiles;
        private ClientEconomyService economy;
        // -1 shows every catalog item. Shop category buttons keep their selected filter active.
        private int shopCategoryFilter = -1;
        private ClientCosmeticDefinition selectedCosmetic;
        private readonly HashSet<ClientCharacterId> takenCharacters = new HashSet<ClientCharacterId>();
        private int selectedRewardRank = 1;
        private bool locallyReady;
        private bool showingMatchResult;
        private bool returningToRoomEntryAfterLeave;

        public ClientCharacterId SelectedCharacter => profiles != null && profiles.Profile != null
            ? profiles.Profile.selectedCharacter
            : ClientCharacterId.Dog;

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
            profiles.Changed += OnProfileChanged;
            MushroomSurvival.PlayerWallet.Changed += OnWalletChanged;
            if (previewAudio != null) previewAudio.playOnAwake = false;
            BindExistingButtons();
            BindExistingSliders();
            BindLanguageDropdown();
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
                var capturedAction = action;
                UnityAction callback = () => Dispatch(capturedAction.action, capturedAction.index);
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
                var saved = i == 0 ? profiles.Profile.effectsVolume : i == 1 ? profiles.Profile.musicVolume : profiles.Profile.masterVolume;
                slider.SetValueWithoutNotify(saved);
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

        // 버튼에 지정된 동작 종류에 따라 해당 처리 메서드를 호출합니다.
        private void Dispatch(ClientMenuActionType action, int index)
        {
            switch (action)
            {
                case ClientMenuActionType.OpenPage: ShowPage(index); break;
                case ClientMenuActionType.SelectCharacter: SelectCharacter(index); break;
                case ClientMenuActionType.SelectVictoryPose: SelectVictoryPose(index); break;
                case ClientMenuActionType.SelectShopCategory: SelectShopCategory(index); break;
                case ClientMenuActionType.SelectCosmeticSlot: SelectCosmetic(index); break;
                case ClientMenuActionType.PurchaseSelected: PurchaseSelected(); break;
                case ClientMenuActionType.EquipSelected: EquipSelected(); break;
                case ClientMenuActionType.PreviewSelectedAudio: PreviewSelectedAudio(); break;
                case ClientMenuActionType.PreviewEquippedVictoryPose: PreviewEquippedVictoryPose(); break;
                case ClientMenuActionType.PlayEquippedCharacterVoice: PlayEquippedCharacterVoice(); break;
                case ClientMenuActionType.SelectRewardRank: SelectRewardRank(index + 1); break;
                case ClientMenuActionType.ClaimReward: ClaimReward(); break;
                case ClientMenuActionType.CreateRoomPreview: RequestRoom(true); break;
                case ClientMenuActionType.JoinRoomPreview: RequestRoom(false); break;
                case ClientMenuActionType.ToggleReadyPreview: ToggleReady(); break;
                case ClientMenuActionType.SubmitMessagePreview: SubmitMessage(); break;
                case ClientMenuActionType.LeaveRoomPreview: LeaveRoom(); break;
                case ClientMenuActionType.StartMatch: RequestMatchStart(); break;
                case ClientMenuActionType.QuitGame: QuitGame(); break;
            }
        }

        // 메뉴 창을 전환할 때 로비를 배경으로 유지하고 전체 화면 흐름에서는 숨깁니다.
        private void ShowPage(int index)
        {
            if (pages == null || index < 0 || index >= pages.Length) return;
            if (index != 6)
            {
                if (showingMatchResult)
                {
                    if (matchResultTitle != null)
                        matchResultTitle.text = "경기 결과";
                    var resultRows = matchResultRows ?? Array.Empty<Text>();
                    for (int rowIndex = 0; rowIndex < resultRows.Length; rowIndex++)
                    {
                        if (resultRows[rowIndex] == null)
                            continue;
                        resultRows[rowIndex].gameObject.SetActive(true);
                        resultRows[rowIndex].text = $"{rowIndex + 1}위   —";
                    }
                }
                showingMatchResult = false;
                if (rewardDetails != null)
                    rewardDetails.gameObject.SetActive(true);
            }
            var keepLobbyBehindWindow = index == 1 || index == 2 || index == 3 || index == 7;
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
            if (index == 6)
            {
                if (showingMatchResult)
                {
                    if (rewardDetails != null)
                        rewardDetails.gameObject.SetActive(false);
                }
                else
                {
                    if (rewardDetails != null)
                        rewardDetails.gameObject.SetActive(true);
                    RefreshReward();
                }
            }
            if (index == 5) RefreshItems();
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

        // 현재 캐릭터에 장착할 보유 승리 포즈를 선택합니다.
        private void SelectVictoryPose(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= visibleVictoryPoses.Count) return;
            var pose = visibleVictoryPoses[slotIndex];
            if (pose == null) return;
            economy.TryEquip(pose.id, out var message);
            SetNotice(message);
            RefreshCharacter();
            RefreshVictoryPoses();
        }
        // 상점 분류를 바꾸고 해당 상품 목록을 다시 표시합니다.
        private void SelectShopCategory(int categoryIndex)
        {
            if (!Enum.IsDefined(typeof(ClientCosmeticKind), categoryIndex)) return;
            // Category buttons live outside the page groups; keep the shop and lobby visible.
            if (pages != null)
            {
                if (pages.Length > 0 && pages[0] != null) pages[0].SetActive(true);
                if (pages.Length > 2 && pages[2] != null) pages[2].SetActive(true);
            }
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
            RefreshSelectedCosmetic();
        }

        // 선택한 상품을 로컬 재화로 구매합니다.
        private void PurchaseSelected()
        {
            if (selectedCosmetic == null) { SetNotice("상품을 먼저 선택하세요."); return; }
            economy.TryPurchase(selectedCosmetic.id, out var message);
            SetNotice(message);
            RefreshCosmetics();
        }

        // 선택한 보유 상품을 현재 캐릭터에 장착합니다.
        private void EquipSelected()
        {
            if (selectedCosmetic == null) { SetNotice("상품을 먼저 선택하세요."); return; }
            economy.TryEquip(selectedCosmetic.id, out var message);
            SetNotice(message);
            RefreshCosmetics();
            RefreshCharacter();
        }

        // 선택 상품에 연결된 오디오 미리보기를 재생합니다.
        private void PreviewSelectedAudio()
        {
            if (selectedCosmetic == null || selectedCosmetic.previewAudio == null || previewAudio == null)
            {
                SetNotice("연결된 사운드 미리보기 에셋이 없습니다.");
                return;
            }
            previewAudio.Stop();
            previewAudio.clip = selectedCosmetic.previewAudio;
            previewAudio.Play();
            SetNotice(selectedCosmetic.displayName + " 미리 듣기");
        }

        // Presenter에 장착한 승리 포즈의 미리보기를 요청합니다.
        private void PreviewEquippedVictoryPose()
        {
            SetNotice(characterPresenter != null && characterPresenter.PreviewVictoryPose()
                ? "장착한 승리 포즈를 미리 보여줍니다."
                : "장착한 포즈 또는 Animator 상태가 연결되지 않았습니다.");
        }

        // Presenter에 장착 음성 재생을 요청합니다.
        private void PlayEquippedCharacterVoice()
        {
            SetNotice(characterPresenter != null && characterPresenter.PlayEquippedVoice()
                ? "장착한 캐릭터 사운드를 재생합니다."
                : "장착한 캐릭터 사운드가 연결되지 않았습니다.");
        }

        // 보상 화면에서 미리 볼 등수를 선택합니다.
        private void SelectRewardRank(int rank)
        {
            selectedRewardRank = Mathf.Clamp(rank, 1, Math.Max(1, catalog.rankRewards != null ? catalog.rankRewards.Length : 1));
            RefreshReward();
        }

        // 보상 화면은 등수별 보상량만 미리 보여주며, 실제 지급은 경기 결과에서 처리합니다.
        private void ClaimReward()
        {
            SetNotice("경기 종료 후 실제 순위에 따라 잎이 자동 지급됩니다.");
        }

        // 방 생성 또는 참가 미리보기 이벤트를 알리고 상태 문구를 갱신합니다.
        private void RequestRoom(bool create)
        {
            returningToRoomEntryAfterLeave = false;
            var code = roomCodeInput != null ? roomCodeInput.text.Trim() : string.Empty;
            var hasRequestHandler = RoomRequestPreview != null;
            RoomRequestPreview?.Invoke(code, create);
            if (!hasRequestHandler && lobbyStatus != null)
                lobbyStatus.text = create ? "방 생성 요청 미리보기" : $"방 코드 {code} 참가 요청 미리보기";
        }

        // 실제 방 나가기는 네트워크 브리지가 처리하며, 연결되지 않은 미리보기에서는 안내만 표시합니다.
        private void LeaveRoom()
        {
            returningToRoomEntryAfterLeave = true;
            var hasLeaveHandler = RoomLeaveRequested != null;
            RoomLeaveRequested?.Invoke();
            if (!hasLeaveHandler && lobbyStatus != null)
                lobbyStatus.text = "방 나가기 미리보기 · 네트워크 연결이 필요합니다.";
            ShowRoomEntryAfterLeave();
        }

        private void ShowRoomEntryAfterLeave()
        {
            SetActiveIfAssigned(roomCodeEntryRoot, true);
            SetActiveIfAssigned(roomJoinButtonRoot, true);
            SetActiveIfAssigned(roomCreateStartButtonRoot, true);
            SetActiveIfAssigned(roomLeaveButtonRoot, false);
            SetActiveIfAssigned(roomMessageButtonRoot, false);
            if (roomCodeLabel != null) roomCodeLabel.gameObject.SetActive(false);
            if (roomHostIndicatorLabel != null) roomHostIndicatorLabel.gameObject.SetActive(false);
            if (roomCodeInput != null) roomCodeInput.SetTextWithoutNotify(string.Empty);

            if (roomCreateStartButtonRoot != null)
            {
                var action = roomCreateStartButtonRoot.GetComponent<ClientMenuAction>();
                if (action != null) action.action = ClientMenuActionType.CreateRoomPreview;
                var button = roomCreateStartButtonRoot.GetComponent<Button>();
                if (button != null) button.interactable = true;
            }
            if (roomCreateStartButtonLabel != null) roomCreateStartButtonLabel.text = "방 만들기";
            if (lobbyStatus != null) lobbyStatus.text = "다른 방 번호를 입력하거나 새 방을 만드세요.";
        }

        private void RequestMatchStart()
        {
            MatchStartRequested?.Invoke();
        }

        public void PresentMatchResult(
            ulong[] orderedClientIds,
            IReadOnlyList<MushroomSurvival.LobbySlotData> slots,
            ulong? localClientId,
            string matchId,
            ClientCharacterId? localCharacterOverride = null)
        {
            showingMatchResult = true;
            ShowPage(6);

            var ranking = orderedClientIds ?? Array.Empty<ulong>();
            var winner = ranking.Length > 0
                ? ResultPlayerName(ranking[0], slots, localClientId, localCharacterOverride)
                : "승자 없음";

            var localRankIndex = localClientId.HasValue ? Array.IndexOf(ranking, localClientId.Value) : -1;
            var rewardAmount = localRankIndex >= 0 && economy != null
                ? economy.RewardForRank(localRankIndex + 1)
                : 0;
            var rewardClaimed = localRankIndex >= 0 && economy != null &&
                                !string.IsNullOrWhiteSpace(matchId) &&
                                economy.TryClaimReward(matchId, localRankIndex + 1, out rewardAmount);
            var balance = MushroomSurvival.PlayerWallet.Balance;

            if (matchResultTitle != null)
            {
                var title = ranking.Length > 0 ? $"승리: {winner}" : "경기 결과";
                if (localRankIndex >= 0)
                {
                    var payout = string.IsNullOrWhiteSpace(matchId)
                        ? "경기 ID 없음"
                        : rewardAmount <= 0
                            ? "순위 보상 없음"
                            : rewardClaimed
                                ? $"이번 경기 +{rewardAmount:N0} 잎"
                                : "이번 경기 보상 이미 지급됨";
                    title += $"\n내 순위: {localRankIndex + 1}위 · {payout} · 보유 잎: {balance:N0}";
                }
                matchResultTitle.text = title;
            }

            var resultRows = matchResultRows ?? Array.Empty<Text>();
            for (int index = 0; index < resultRows.Length; index++)
            {
                var row = resultRows[index];
                if (row == null)
                    continue;

                bool hasPlacement = index < ranking.Length;
                row.gameObject.SetActive(hasPlacement);
                row.text = hasPlacement
                    ? $"{index + 1}위   {ResultPlayerName(ranking[index], slots, localClientId, localCharacterOverride)}"
                    : string.Empty;
            }
        }

        private string ResultPlayerName(
            ulong clientId,
            IReadOnlyList<MushroomSurvival.LobbySlotData> slots,
            ulong? localClientId,
            ClientCharacterId? localCharacterOverride)
        {
            if (localClientId.HasValue && clientId == localClientId.Value && localCharacterOverride.HasValue)
            {
                var localCharacter = catalog.FindCharacter(localCharacterOverride.Value);
                if (localCharacter != null && !string.IsNullOrWhiteSpace(localCharacter.displayName))
                    return localCharacter.displayName;
            }

            if (slots != null)
            {
                for (int index = 0; index < slots.Count; index++)
                {
                    var slot = slots[index];
                    if (!slot.Occupied || slot.ClientId != clientId)
                        continue;

                    var character = catalog.FindCharacter(ToMenuCharacterId(slot.CharacterId));
                    return character != null && !string.IsNullOrWhiteSpace(character.displayName)
                        ? character.displayName
                        : $"플레이어 {index + 1}";
                }
            }

            return $"플레이어 {clientId + 1}";
        }

        public void PresentCharacterSyncMessage(string message)
        {
            if (lobbyStatus != null)
                lobbyStatus.text = message;
        }

        internal static ClientCharacterId ToMenuCharacterId(int characterId) =>
            ((MushroomSurvival.RunnerCharacter)characterId) switch
            {
                MushroomSurvival.RunnerCharacter.Cat => ClientCharacterId.Cat,
                MushroomSurvival.RunnerCharacter.Duck => ClientCharacterId.Duck,
                MushroomSurvival.RunnerCharacter.Dog => ClientCharacterId.Dog,
                MushroomSurvival.RunnerCharacter.Rabbit => ClientCharacterId.Rabbit,
                _ => ClientCharacterId.Any
            };

        // SessionManager의 실제 상태와 참가 코드를 현재 씬 UI에 반영합니다.
        public void PresentNetworkState(MushroomSurvival.SessionData state)
        {
            if (state == null) return;

            var matchSceneActive = state.Status == MushroomSurvival.SessionStatus.LoadingInGame ||
                                   state.Status == MushroomSurvival.SessionStatus.Starting ||
                                   state.Status == MushroomSurvival.SessionStatus.Playing;
            var joinCode = string.IsNullOrWhiteSpace(state.JoinCode) ? string.Empty : state.JoinCode;
            if (roomCodeLabel != null)
            {
                roomCodeLabel.text = string.IsNullOrEmpty(joinCode) ? "방 번호: --" : $"방 번호: {joinCode}";
                var showJoinCode = !string.IsNullOrEmpty(joinCode) &&
                                   (state.Status == MushroomSurvival.SessionStatus.Connecting ||
                                    state.Status == MushroomSurvival.SessionStatus.Lobby);
                roomCodeLabel.gameObject.SetActive(showJoinCode);
            }
            if (roomCodeInput != null)
            {
                if (state.Status == MushroomSurvival.SessionStatus.Offline)
                    roomCodeInput.SetTextWithoutNotify(string.Empty);
                else if (!string.IsNullOrEmpty(joinCode) && roomCodeInput.text != joinCode)
                    roomCodeInput.SetTextWithoutNotify(joinCode);
            }

            var statusText = state.Status switch
            {
                MushroomSurvival.SessionStatus.Offline => "오프라인",
                MushroomSurvival.SessionStatus.Connecting => "방 연결 중...",
                MushroomSurvival.SessionStatus.Lobby when state.LocalIsHost => "방을 만들었습니다.",
                MushroomSurvival.SessionStatus.Lobby => "방에 참가했습니다.",
                MushroomSurvival.SessionStatus.Starting => "플레이어 준비 중",
                MushroomSurvival.SessionStatus.Playing => "게임 중",
                MushroomSurvival.SessionStatus.Leaving => "방에서 나가는 중...",
                MushroomSurvival.SessionStatus.LoadingInGame => "경기장 로딩 중",
                MushroomSurvival.SessionStatus.Failed => "연결 실패",
                _ => state.Status.ToString()
            };
            if (!string.IsNullOrWhiteSpace(state.Message)) statusText += "\n" + state.Message;

            if (lobbyStatus != null) lobbyStatus.text = statusText;

            var isOffline = state.Status == MushroomSurvival.SessionStatus.Offline ||
                            state.Status == MushroomSurvival.SessionStatus.Failed;
            var isLobby = state.Status == MushroomSurvival.SessionStatus.Lobby;
            SetActiveIfAssigned(roomCodeEntryRoot, isOffline);
            SetActiveIfAssigned(roomJoinButtonRoot, isOffline);
            SetActiveIfAssigned(roomLeaveButtonRoot, isLobby);
            SetActiveIfAssigned(roomMessageButtonRoot, isLobby);

            var canCreateRoom = isOffline;
            var canStartMatch = isLobby && state.LocalIsHost;
            var hasEnoughPlayers = state.PlayerCount >= MushroomSurvival.LobbySettings.MinimumPlayersToStart;
            SetActiveIfAssigned(roomCreateStartButtonRoot, canCreateRoom || canStartMatch);
            if (roomCreateStartButtonRoot != null)
            {
                var action = roomCreateStartButtonRoot.GetComponent<ClientMenuAction>();
                if (action != null)
                    action.action = canStartMatch ? ClientMenuActionType.StartMatch : ClientMenuActionType.CreateRoomPreview;

                var button = roomCreateStartButtonRoot.GetComponent<Button>();
                if (button != null)
                    button.interactable = canCreateRoom || (canStartMatch && hasEnoughPlayers);
            }
            if (roomCreateStartButtonLabel != null)
                roomCreateStartButtonLabel.text = canStartMatch
                    ? $"{(hasEnoughPlayers ? "시작" : "인원 부족")} ({state.PlayerCount}/{MushroomSurvival.LobbySettings.PlayerCount})"
                    : "방 만들기";

            if (roomHostIndicatorLabel != null)
            {
                roomHostIndicatorLabel.text = "방장";
                roomHostIndicatorLabel.gameObject.SetActive(isLobby && state.LocalIsHost);
            }

            if (returningToRoomEntryAfterLeave && !matchSceneActive)
                ShowRoomEntryAfterLeave();
        }

        // LobbySceneController decides when the lobby menu is on screen.
        public void SetLobbyUiVisible(bool visible)
        {
            if (characterPresenter != null)
                characterPresenter.SetActiveCharacterVisible(visible);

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
            if (messageInput != null) messageInput.text = string.Empty;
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
            var profile = profiles.Profile;
            if (index == 0) profiles.SetVolumes(profile.masterVolume, profile.musicVolume, value);
            else if (index == 1) profiles.SetVolumes(profile.masterVolume, value, profile.effectsVolume);
            else
            {
                AudioListener.volume = value;
                profiles.SetVolumes(value, profile.musicVolume, profile.effectsVolume);
            }
        }

        // 주요 메뉴 화면의 표시 데이터를 모두 갱신합니다.
        private void RefreshAll()
        {
            RefreshCurrency();
            RefreshCharacter();
            RefreshVictoryPoses();
            RefreshCosmetics();
            RefreshReward();
            RefreshItems();
        }

        // 현재 로컬 재화 표시를 갱신합니다.
        private void RefreshCurrency()
        {
            if (currencyLabel != null) currencyLabel.text = $"{MushroomSurvival.PlayerWallet.Balance:N0} 잎";
        }

        // 선택 캐릭터 정보와 슬롯, 초상화 및 모델 미리보기를 갱신합니다.
        private void RefreshCharacter()
        {
            if (catalog == null || profiles == null) return;
            var character = catalog.FindCharacter(profiles.Profile.selectedCharacter);
            if (!IsSelectableCharacter(character)) return;
            if (characterPresenter != null) characterPresenter.Present(catalog, profiles.Profile);
            if (characterDetails != null)
            {
                var profile = profiles.Profile;
                var loadout = profile.LoadoutFor(character.id);
                characterDetails.text = $"{character.displayName}\n{character.description}\n고유 스킬 보유: {(character.hasAssignedSkill ? "보유" : "미보유")}\n스킨: {CosmeticName(loadout?.equippedSkinId)} · 사운드: {CosmeticName(loadout?.equippedVoiceId)} · 승리 포즈: {CosmeticName(loadout?.equippedVictoryPoseId)}";
            }
            if (characterPortrait != null && character.portrait != null) characterPortrait.sprite = character.portrait;
            RefreshCharacterSlots(character);
        }

        private void RefreshCharacterSlots(ClientCharacterDefinition character)
        {
            for (var i = 0; i < characterSlots.Length; i++)
            {
                var slot = characterSlots[i];
                if (slot == null) continue;
                var definition = catalog.characters != null && i < catalog.characters.Count ? catalog.characters[i] : null;
                var selectable = IsSelectableCharacter(definition);
                if (slot.button != null)
                {
                    slot.button.gameObject.SetActive(selectable);
                    slot.button.interactable = selectable && definition.id != character.id &&
                                               !takenCharacters.Contains(definition.id);
                }
                if (!selectable) continue;
                if (slot.label != null) slot.label.text = definition.displayName + (definition.id == character.id ? " ✓" : string.Empty);
                if (slot.portrait != null && definition.portrait != null) slot.portrait.sprite = definition.portrait;
            }
        }

        private static bool IsSelectableCharacter(ClientCharacterDefinition character)
        {
            return character != null && character.id != ClientCharacterId.Any;
        }

        // 선택 캐릭터가 보유한 승리 포즈를 선택 목록에 표시합니다.
        private void RefreshVictoryPoses()
        {
            visibleVictoryPoses.Clear();
            var character = profiles != null ? profiles.Profile.selectedCharacter : ClientCharacterId.Any;
            if (catalog != null && catalog.cosmetics != null)
                foreach (var item in catalog.cosmetics)
                    if (item != null && item.kind == ClientCosmeticKind.VictoryPose && economy.Owns(item.id) &&
                        (item.character == ClientCharacterId.Any || item.character == character))
                        visibleVictoryPoses.Add(item);

            for (var i = 0; i < victoryPoseSlots.Length; i++)
            {
                var slot = victoryPoseSlots[i];
                if (slot == null) continue;
                var hasPose = i < visibleVictoryPoses.Count;
                if (slot.root != null) slot.root.SetActive(hasPose);
                if (!hasPose) continue;
                var pose = visibleVictoryPoses[i];
                if (slot.label != null) slot.label.text = pose.displayName;
                if (slot.icon != null && pose.icon != null) slot.icon.sprite = pose.icon;
                if (slot.button != null) slot.button.interactable = true;
            }

            if (victoryPoseStatus != null)
            {
                var loadout = profiles != null ? profiles.Profile.LoadoutFor(character) : null;
                var equipped = loadout != null && catalog != null ? catalog.FindCosmetic(loadout.equippedVictoryPoseId) : null;
                victoryPoseStatus.text = visibleVictoryPoses.Count == 0
                    ? "선택 가능한 승리 포즈가 없습니다."
                    : equipped != null ? $"현재 장착: {equipped.displayName}" : "승리 포즈를 선택하세요.";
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
                if (slot.label != null) slot.label.text = item.displayName;
                if (slot.icon != null && item.icon != null) slot.icon.sprite = item.icon;
                if (slot.statusLabel != null)
                {
                    var owned = economy != null && economy.Owns(item.id);
                    slot.statusLabel.text = owned ? "보유중" : "구매";
                    slot.statusLabel.color = owned
                        ? new Color(.55f, .55f, .55f, 1f)
                        : new Color(.82f, .12f, .16f, 1f);
                }
            }
            if (selectedCosmetic != null && !visibleCosmetics.Contains(selectedCosmetic)) selectedCosmetic = null;
            RefreshSelectedCosmetic();
        }

        // UI의 Skin&Sound 분류는 스킨과 음성을 함께 보여주고, Victory Motion은 포즈만 보여줍니다.
        private bool MatchesShopCategory(ClientCosmeticKind kind)
        {
            if (shopCategoryFilter < 0) return true;
            if (shopCategoryFilter == (int)ClientCosmeticKind.Skin)
                return kind == ClientCosmeticKind.Skin || kind == ClientCosmeticKind.Voice;
            return (int)kind == shopCategoryFilter;
        }

        // 선택 상품의 상세 설명과 미리보기 이미지를 갱신합니다.
        private void RefreshSelectedCosmetic()
        {
            if (selectedCosmetic == null)
            {
                if (shopDetails != null) shopDetails.text = catalog.cosmetics == null || catalog.cosmetics.Count == 0 ? "등록된 상품이 없습니다." : "상품을 선택하세요.";
                RefreshPurchaseButton(null);
                return;
            }
            var state = economy.Owns(selectedCosmetic.id) ? "보유 중" : $"가격: {selectedCosmetic.price:N0} 잎";
            if (shopDetails != null) shopDetails.text = $"{selectedCosmetic.displayName}\n{selectedCosmetic.description}\n{state}";
            if (cosmeticPreviewImage != null && selectedCosmetic.previewSprite != null) cosmeticPreviewImage.sprite = selectedCosmetic.previewSprite;
            RefreshPurchaseButton(selectedCosmetic);
        }

        // 선택 상품의 가격 또는 보유 상태를 구매 버튼 텍스트에 표시합니다.
        private void RefreshPurchaseButton(ClientCosmeticDefinition item)
        {
            if (purchaseButton == null && purchaseButtonLabel == null) return;
            if (purchaseButton != null && !purchaseButton.gameObject.activeSelf)
                purchaseButton.gameObject.SetActive(true);
            var owned = item != null && economy != null && economy.Owns(item.id);
            if (purchaseButtonLabel != null)
            {
                purchaseButtonLabel.text = item == null ? "상품 선택" : owned ? "보유중" : $"{item.price:N0} 잎";
                purchaseButtonLabel.color = item == null || owned
                    ? new Color(.55f, .55f, .55f, 1f)
                    : new Color(.82f, .12f, .16f, 1f);
            }
            if (purchaseButton != null) purchaseButton.interactable = item != null && !owned;
        }

        // 선택 등수의 로컬 미리보기 보상을 표시합니다.
        private void RefreshReward()
        {
            if (rewardDetails != null)
            {
                var reward = economy.RewardForRank(selectedRewardRank);
                rewardDetails.text = reward > 0 ? $"{selectedRewardRank}위 보상: {reward:N0} 잎" : "보상 정보 없음";
            }
        }

        // Catalog의 아이템 설명을 안내 텍스트에 표시합니다.
        private void RefreshItems()
        {
            for (var i = 0; i < itemRows.Length; i++)
            {
                var row = itemRows[i];
                if (row == null) continue;
                var item = catalog.items != null && i < catalog.items.Count ? catalog.items[i] : null;
                row.text = item == null ? string.Empty : $"{item.displayName} · {item.itemType} · {item.effectDescription}";
            }
        }

        // 코스메틱 ID를 이름으로 변환하며 찾지 못하면 기본값을 표시합니다.
        private string CosmeticName(string id)
        {
            var item = catalog.FindCosmetic(id);
            return item != null ? item.displayName : "기본";
        }

        // 프로필이 바뀌면 관련 메뉴 표시를 다시 갱신합니다.
        private void OnProfileChanged(ClientProfile _)
        {
            RefreshCurrency();
            RefreshCharacter();
            RefreshCosmetics();
        }

        // 재화나 보유 목록이 바뀌면 모델 미리보기는 건드리지 않고 표시만 갱신합니다.
        private void OnWalletChanged()
        {
            RefreshCurrency();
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









