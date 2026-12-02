#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using MushroomSurvival.ClientUI;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Read-only editor window for inspecting the client menu profile and catalog.
/// It does not create or modify runtime UI objects or profile data.
/// </summary>
public sealed class ClientStateDebugWindow : EditorWindow
{
    private static readonly BindingFlags InstancePrivate = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly BindingFlags StaticPrivate = BindingFlags.Static | BindingFlags.NonPublic;
    private static readonly ClientCharacterId[] CharacterIds =
    {
        ClientCharacterId.Dog,
        ClientCharacterId.Cat,
        ClientCharacterId.Rabbit,
        ClientCharacterId.Duck,
        ClientCharacterId.Squirrel
    };

    private Vector2 scroll;
    private double nextRepaintTime;
    private string readError;

    [MenuItem("Tools/Client UI/Client State Debugger")]
    private static void Open()
    {
        var window = GetWindow<ClientStateDebugWindow>("Client State");
        window.minSize = new Vector2(390f, 480f);
        window.Show();
    }

    private void OnEnable()
    {
        EditorApplication.update += RepaintWhilePlaying;
    }

    private void OnDisable()
    {
        EditorApplication.update -= RepaintWhilePlaying;
    }

    private void RepaintWhilePlaying()
    {
        if (EditorApplication.timeSinceStartup < nextRepaintTime) return;
        nextRepaintTime = EditorApplication.timeSinceStartup + 0.5d;
        Repaint();
    }

    private void OnGUI()
    {
        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            GUILayout.Label("클라이언트 상태 (읽기 전용)", EditorStyles.boldLabel);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("새로고침", EditorStyles.toolbarButton)) Repaint();
        }

        var controller = FindController();
        var catalog = GetPrivateField<ClientMenuCatalog>(controller, "catalog");
        var store = GetPrivateField<ClientProfileStore>(controller, "profiles");
        ClientProfile profile = null;
        var profileSource = "";
        readError = null;

        if (store != null && store.Profile != null)
        {
            profile = store.Profile;
            profileSource = "실행 중 메모리 프로필";
        }
        else
        {
            profile = ReadSavedProfile();
            profileSource = profile != null ? "CSV 저장 프로필 (마지막 저장 상태)" : "저장 프로필 없음";
        }

        EditorGUILayout.Space(4f);
        EditorGUILayout.LabelField("실행 상태", EditorApplication.isPlaying ? "Play Mode" : "Edit Mode");
        EditorGUILayout.LabelField("데이터 출처", profileSource);
        if (controller == null)
        {
            EditorGUILayout.HelpBox("열린 씬에서 ClientMenuController를 찾지 못했습니다. 메뉴 씬을 열거나 Play Mode에 진입하세요.", MessageType.Info);
            return;
        }
        if (catalog == null)
        {
            EditorGUILayout.HelpBox("ClientMenuController의 ClientMenuCatalog가 지정되지 않았습니다.", MessageType.Warning);
            return;
        }

        scroll = EditorGUILayout.BeginScrollView(scroll);
        DrawProfile(profile);
        DrawCharacters(catalog, profile);
        DrawCosmetics(catalog, profile);
        DrawGameplayItems(catalog);
        EditorGUILayout.EndScrollView();

        EditorGUILayout.Space(3f);
        EditorGUILayout.LabelField("CSV 경로", ClientProfileStore.SaveFilePath, EditorStyles.miniLabel);
        if (!string.IsNullOrEmpty(readError))
            EditorGUILayout.HelpBox("CSV 읽기 실패: " + readError, MessageType.Warning);
    }

    private static ClientMenuController FindController()
    {
        return Resources.FindObjectsOfTypeAll<ClientMenuController>()
            .FirstOrDefault(item => item != null && item.gameObject.scene.IsValid() &&
                                    item.gameObject.scene == SceneManager.GetActiveScene());
    }

    private static T GetPrivateField<T>(object target, string fieldName) where T : class
    {
        if (target == null) return null;
        var field = target.GetType().GetField(fieldName, InstancePrivate);
        return field != null ? field.GetValue(target) as T : null;
    }

    private ClientProfile ReadSavedProfile()
    {
        if (!File.Exists(ClientProfileStore.SaveFilePath)) return null;
        try
        {
            var storeType = typeof(ClientProfileStore);
            var parseCsv = storeType.GetMethod("ParseCsv", StaticPrivate);
            var readProfileValue = storeType.GetMethod("ReadProfileValue", StaticPrivate);
            var readLoadout = storeType.GetMethod("ReadLoadout", StaticPrivate);
            if (parseCsv == null || readProfileValue == null || readLoadout == null)
                throw new MissingMethodException("ClientProfileStore CSV reader methods were not found.");

            var csv = File.ReadAllText(ClientProfileStore.SaveFilePath);
            var rows = parseCsv.Invoke(null, new object[] { csv }) as List<List<string>>;
            if (rows == null) return null;

            var result = new ClientProfile();
            foreach (var row in rows)
            {
                if (row == null || row.Count == 0) continue;
                switch (row[0])
                {
                    case "profile": readProfileValue.Invoke(null, new object[] { result, row }); break;
                    case "owned":
                        if (row.Count > 1 && !string.IsNullOrEmpty(row[1])) result.ownedCosmeticIds.Add(row[1]);
                        break;
                    case "claimed":
                        if (row.Count > 1 && !string.IsNullOrEmpty(row[1])) result.claimedMatchIds.Add(row[1]);
                        break;
                    case "loadout": readLoadout.Invoke(null, new object[] { result, row }); break;
                }
            }
            return result;
        }
        catch (Exception exception)
        {
            readError = exception.GetBaseException().Message;
            return null;
        }
    }

    private static void DrawProfile(ClientProfile profile)
    {
        EditorGUILayout.LabelField("프로필", EditorStyles.boldLabel);
        if (profile == null)
        {
            EditorGUILayout.HelpBox("프로필 데이터를 읽을 수 없습니다.", MessageType.Info);
            return;
        }

        EditorGUILayout.LabelField("선택 캐릭터", profile.selectedCharacter.ToString());
        EditorGUILayout.LabelField("보유 재화", profile.softCurrency.ToString("N0") + " 잎");
        EditorGUILayout.LabelField("보유 코스메틱 수", SafeCount(profile.ownedCosmeticIds).ToString());
        EditorGUILayout.LabelField("수령 기록 경기 수", SafeCount(profile.claimedMatchIds).ToString());
        EditorGUILayout.LabelField("음량", $"전체 {profile.masterVolume:P0} · 배경 {profile.musicVolume:P0} · 효과 {profile.effectsVolume:P0}");
        EditorGUILayout.Space(8f);
    }

    private static void DrawCharacters(ClientMenuCatalog catalog, ClientProfile profile)
    {
        EditorGUILayout.LabelField("캐릭터 선택 상태", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("현재 카탈로그에는 잠금/해금 속성이 없습니다. 등록된 캐릭터는 선택 가능, 정의가 없는 캐릭터는 선택 불가로 표시합니다.", MessageType.None);
        foreach (var id in CharacterIds)
        {
            var definition = catalog.FindCharacter(id);
            var isSelected = profile != null && profile.selectedCharacter == id;
            var state = definition == null ? "선택 불가 · 카탈로그 정의 없음" : isSelected ? "현재 선택" : "선택 가능";
            var name = definition != null && !string.IsNullOrWhiteSpace(definition.displayName) ? definition.displayName : id.ToString();
            EditorGUILayout.LabelField(name, state);
        }
        EditorGUILayout.Space(8f);
        EditorGUILayout.LabelField("캐릭터별 장착 상태", EditorStyles.boldLabel);
        foreach (var id in CharacterIds)
        {
            if (catalog.FindCharacter(id) == null) continue;
            var loadout = profile != null ? profile.LoadoutFor(id) : null;
            if (loadout == null) loadout = new ClientCharacterLoadout { character = id };
            EditorGUILayout.LabelField(id + (profile != null && profile.selectedCharacter == id ? " (선택 중)" : ""),
                $"스킨: {FormatCosmetic(catalog, loadout?.equippedSkinId)} · 음성: {FormatCosmetic(catalog, loadout?.equippedVoiceId)} · 승리 포즈: {FormatCosmetic(catalog, loadout?.equippedVictoryPoseId)}");
        }
        EditorGUILayout.Space(8f);
    }

    private static void DrawCosmetics(ClientMenuCatalog catalog, ClientProfile profile)
    {
        EditorGUILayout.LabelField("상점 코스메틱 보유 상태", EditorStyles.boldLabel);
        if (catalog.cosmetics == null || catalog.cosmetics.Count == 0)
        {
            EditorGUILayout.HelpBox("카탈로그에 등록된 코스메틱이 없습니다.", MessageType.Info);
            return;
        }

        foreach (var cosmetic in catalog.cosmetics)
        {
            if (cosmetic == null) continue;
            var owned = cosmetic.price <= 0 ||
                        (profile != null && profile.ownedCosmeticIds != null && profile.ownedCosmeticIds.Contains(cosmetic.id));
            var matchesSelected = profile != null && (cosmetic.character == ClientCharacterId.Any || cosmetic.character == profile.selectedCharacter);
            var status = owned ? "보유" : "미보유";
            if (owned && matchesSelected && IsEquipped(profile, cosmetic)) status += " · 장착 중";
            else if (!matchesSelected) status += " · 현재 캐릭터 사용 불가";
            EditorGUILayout.LabelField(
                $"{cosmetic.displayName} ({cosmetic.kind}, {cosmetic.character})",
                $"{status} · ID {cosmetic.id} · {cosmetic.price:N0} 잎");
        }
        EditorGUILayout.Space(8f);
    }

    private static void DrawGameplayItems(ClientMenuCatalog catalog)
    {
        EditorGUILayout.LabelField("게임 아이템 카탈로그 (구매 보유와 별도)", EditorStyles.boldLabel);
        if (catalog.items == null || catalog.items.Count == 0)
        {
            EditorGUILayout.HelpBox("등록된 게임 아이템이 없습니다.", MessageType.Info);
            return;
        }

        foreach (var item in catalog.items)
        {
            if (item == null) continue;
            EditorGUILayout.LabelField(item.displayName, $"{item.itemType} · ID {item.itemId}");
        }
    }

    private static string FormatCosmetic(ClientMenuCatalog catalog, string id)
    {
        if (string.IsNullOrEmpty(id)) return "없음";
        var definition = catalog.FindCosmetic(id);
        return definition != null ? definition.displayName : id + " (카탈로그에 없음)";
    }

    private static bool IsEquipped(ClientProfile profile, ClientCosmeticDefinition cosmetic)
    {
        var loadout = profile.LoadoutFor(profile.selectedCharacter);
        if (loadout == null) return false;
        switch (cosmetic.kind)
        {
            case ClientCosmeticKind.Skin: return loadout.equippedSkinId == cosmetic.id;
            case ClientCosmeticKind.Voice: return loadout.equippedVoiceId == cosmetic.id;
            case ClientCosmeticKind.VictoryPose: return loadout.equippedVictoryPoseId == cosmetic.id;
            default: return false;
        }
    }

    private static int SafeCount<T>(List<T> values) => values != null ? values.Count : 0;
}
#endif
