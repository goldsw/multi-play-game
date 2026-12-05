using UnityEngine;

namespace MushroomSurvival.ClientUI
{
    // 메뉴 버튼에서 실행할 동작의 종류입니다.
    // 씬의 버튼이 이 값을 숫자로 저장하므로 번호를 고정합니다. 9·10은 제거한 로비 결과 화면의 동작이었습니다.
    public enum ClientMenuActionType
    {
        OpenPage = 0,
        SelectCharacter = 1,
        SelectShopCategory = 2,
        SelectCosmeticSlot = 3,
        PurchaseSelected = 4,
        EquipSelected = 5,
        PreviewSelectedAudio = 6,
        PreviewEquippedVictoryPose = 7,
        PlayEquippedCharacterVoice = 8,
        RetryHost = 11,
        JoinRoomPreview = 12,
        ToggleReadyPreview = 13,
        SubmitMessagePreview = 14,
        LeaveRoomPreview = 15,
        SelectVictoryPose = 16,
        StartMatch = 17,
        QuitGame = 18,
        SelectSkin = 19,
        OpenRoomSearch = 20,
        CloseRoomSearch = 21
    }

    /// <summary>기존 씬 Button에 붙이고 Inspector에서 동작과 인덱스를 지정합니다.</summary>
    public sealed class ClientMenuAction : MonoBehaviour
    {
        // 버튼 클릭 시 실행할 동작입니다.
        public ClientMenuActionType action;
        // 페이지, 슬롯, 카테고리 등에 사용하는 0부터 시작하는 인덱스입니다.
        public int index;
    }
}

