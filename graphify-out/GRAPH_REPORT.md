# Graph Report - multi_play_action_game_maybe  (2026-12-01)

## Corpus Check
- 138 files · ~45,908 words
- Verdict: corpus is large enough that graph structure adds value.
- Unclassified: 379 file(s) not represented in the graph (top: .meta 266, .asset 56, .fbx 14)
- WARNING: 379 of 531 files seen (71%) have no supported extractor and are missing from this graph entirely. It may look complete while representing only part of the codebase.

## Summary
- 1974 nodes · 4516 edges · 153 communities (66 shown, 87 thin omitted)
- Extraction: 94% EXTRACTED · 6% INFERRED · 0% AMBIGUOUS · INFERRED: 264 edges (avg confidence: 0.86)
- Token cost: 0 input · 0 output

## Graph Freshness
- Built from commit: `e3cfa84b`
- Run `git rev-parse HEAD` and compare to check if the graph is stale.
- Run `graphify update .` after code changes (no API cost).

## Community Hubs (Navigation)
- MushroomSurvival
- CharacterVisibility
- PlayerCollisionManager
- ItemBox
- CameraEffectManager
- CharacterEffects
- com.unity.nuget.newtonsoft-json
- com.unity.collections
- com.unity.modules.jsonserialize@1.0.0
- com.unity.modules.unitywebrequest@1.0.0
- Task
- packages-lock.json
- com.unity.render-pipelines.core
- SessionData
- ClientMenuController
- ItemWorldObject
- EffectManager
- com.unity.modules.imgui@1.0.0
- com.unity.nuget.mono-cecil@1.11.6
- LobbyNetworkState
- ClientProfileStore
- Vector3
- ResultSceneDirector
- ClientCosmeticDefinition
- EffectObject
- LobbyView
- com.unity.modules.physics@1.0.0
- SkillCaster
- com.unity.test-framework@1.4.6
- ClientMenuActionType
- ItemInput
- ItemKind
- SkillDefinition
- SkillRangePreview
- B 작업지침서
- com.unity.modules.uielements@1.0.0
- com.unity.modules.imageconversion
- Transform
- system
- manifest.json
- dependencies
- com.unity.services.deployment
- SessionManager
- InGameSceneLoader
- SessionNetworkState
- com.unity.ext.nunit
- EffectDefinition
- MenuItem
- Image
- com.unity.modules.ai@1.0.0
- MovementEffectDefinition
- SkillInput
- com.unity.modules.physics2d
- MovementEffectState
- NetworkObject
- ClientCharacterId
- SessionData
- unityengine_scenemanagement
- Sprite
- ClientCharacterPresenter
- RunnerCharacter
- ItemSceneSetup
- ClientMenuNetworkIntegration
- com.unity.collab-proxy
- PlayerPositionCorrection
- ClientMenuCatalog
- ClientShopGridLayoutSetup.SyncForCatalog
- com.unity.collab-proxy@2.12.4
- com.unity.ide.rider@3.0.39
- com.unity.ide.visualstudio@2.0.26
- com.unity.inputsystem@1.19.0
- com.unity.modules.accessibility@1.0.0
- com.unity.modules.ai@1.0.0
- com.unity.modules.animation@1.0.0
- com.unity.modules.assetbundle@1.0.0
- com.unity.modules.cloth@1.0.0
- com.unity.modules.director@1.0.0
- com.unity.modules.imageconversion@1.0.0
- com.unity.modules.imgui@1.0.0
- com.unity.modules.jsonserialize@1.0.0
- com.unity.modules.physics@1.0.0
- com.unity.modules.screencapture@1.0.0
- com.unity.modules.terrain@1.0.0
- com.unity.modules.tilemap@1.0.0
- com.unity.modules.ui@1.0.0
- com.unity.modules.uielements@1.0.0
- com.unity.modules.umbra@1.0.0
- com.unity.modules.unitywebrequest@1.0.0
- com.unity.modules.unitywebrequesttexture@1.0.0
- com.unity.modules.unitywebrequestwww@1.0.0
- com.unity.modules.vehicles@1.0.0
- com.unity.modules.video@1.0.0
- com.unity.modules.vr@1.0.0
- com.unity.modules.xr@1.0.0
- com.unity.multiplayer.center@1.0.1
- com.unity.pipeline@0.10.0-exp.1
- com.unity.render-pipelines.universal@17.3.0
- com.unity.services.multiplayer@2.4.1
- com.unity.test-framework@1.6.0
- com.unity.timeline@1.8.12
- com.unity.ugui@2.0.0
- com.unity.visualscripting@1.9.11
- WallContactResponse
- Rigidbody
- CharacterStateMachine
- RigidbodyMovement
- MovementSmokeProbe
- LobbyPresenter
- MatchResultEntry
- ActiveEffect
- NetworkBehaviour
- ItemIcon.ColorAt
- dependencies
- WinnerFocus
- LocalPlayerCameraFollow
- ClientMenuSessionBridge
- SpectatorMode
- SkillSceneSetup.ConfigurePlayer
- LobbyPreviewView
- LobbySmokeRunner
- MushroomMatchRoundController
- GameObject
- MatchResultStore
- MultiplayerSceneSetup.CreateScene
- ResultSceneSetup
- SpectatorScreen
- DuckEgg
- ClientCharacterPreviewSetup.Setup
- Scene
- ItemSurfaceKind
- Action
- InGameCooldownHud
- Assets/Scripts/Features
- 구조
- B 작업지침서
- EliminationResult
- OwnerNetworkTransform
- character-state.md
- README.md

## God Nodes (most connected - your core abstractions)
1. `MushroomSurvival` - 102 edges
2. `ClientMenuController` - 86 edges
3. `CharacterStateMachine` - 61 edges
4. `SessionManager` - 52 edges
5. `SessionNetworkState` - 51 edges
6. `SkillCaster` - 51 edges
7. `LobbyView` - 36 edges
8. `EffectManager` - 36 edges
9. `ItemBox` - 31 edges
10. `ItemWorldObject` - 30 edges

## Surprising Connections (you probably didn't know these)
- `경기 규칙 연결` --references--> `MatchPlayerStateManager`  [INFERRED]
  Docs/character-state.md → Assets/Scripts/Managers/MatchPlayerStateManager.cs
- `Assets/Scripts/Managers` --references--> `SessionManager`  [INFERRED]
  Docs/multiplayer-architecture.md → Assets/Scripts/Managers/SessionManager.cs
- `작성·검토 기준` --references--> `RigidbodyMovement`  [INFERRED]
  Docs/multiplayer-architecture.md → Assets/Scripts/Features/Movement/RigidbodyMovement.cs
- `Assets/Scripts/Data` --references--> `SessionData`  [INFERRED]
  Docs/multiplayer-architecture.md → Assets/Scripts/Data/SessionData.cs
- `구조` --references--> `SessionStatus`  [INFERRED]
  Docs/first-commit-checklist.md → Assets/Scripts/Data/SessionStatus.cs

## Import Cycles
- None detected.

## Communities (153 total, 87 thin omitted)

### Community 1 - "CharacterVisibility"
Cohesion: 0.21
Nodes (6): VisibilityEffectDefinition, CharacterFlags, FadeSeconds, OwnerOpacity, CharacterVisibility, Opacity

### Community 2 - "PlayerCollisionManager"
Cohesion: 0.25
Nodes (3): PlayerCollisionSweep, PlayerCollisionManager, PlayerState

### Community 3 - "ItemBox"
Cohesion: 0.07
Nodes (17): ItemBoxState, Closed, Opening, Ready, Rolling, Entry, ItemCatalog, Count (+9 more)

### Community 4 - "CameraEffectManager"
Cohesion: 0.09
Nodes (12): CameraEffectDefinition, CharacterFlags, Overlay, Tint, EffectApplied, EffectId, EndsAtServerTime, SourcePlayerId (+4 more)

### Community 5 - "CharacterEffects"
Cohesion: 0.10
Nodes (18): CharacterAction, Casting, Eliminated, ForcedMovement, Idle, Stunned, Walking, CharacterEffects (+10 more)

### Community 6 - "com.unity.nuget.newtonsoft-json"
Cohesion: 0.05
Nodes (52): dependencies, depth, source, version, dependencies, depth, source, url (+44 more)

### Community 7 - "com.unity.collections"
Cohesion: 0.10
Nodes (21): dependencies, depth, source, url, version, dependencies, depth, source (+13 more)

### Community 8 - "com.unity.modules.jsonserialize@1.0.0"
Cohesion: 0.06
Nodes (35): dependencies, dependencies, depth, source, version, dependencies, depth, source (+27 more)

### Community 9 - "com.unity.modules.unitywebrequest@1.0.0"
Cohesion: 0.08
Nodes (29): dependencies, depth, source, version, dependencies, depth, source, version (+21 more)

### Community 10 - "Task"
Cohesion: 0.21
Nodes (3): ISessionConnector, RelaySessionConnector, DirectSessionConnector

### Community 11 - "packages-lock.json"
Cohesion: 0.08
Nodes (30): dependencies, depth, source, version, dependencies, depth, source, version (+22 more)

### Community 12 - "com.unity.render-pipelines.core"
Cohesion: 0.07
Nodes (29): depth, source, version, dependencies, depth, source, version, dependencies (+21 more)

### Community 13 - "SessionData"
Cohesion: 0.17
Nodes (10): SessionStatus, Connecting, Failed, Leaving, LoadingInGame, Lobby, Offline, Playing (+2 more)

### Community 15 - "ClientMenuController"
Cohesion: 0.13
Nodes (7): ClientMenuAction, ButtonListener, ClientMenuCharacterSlot, ClientMenuController, SelectedCharacter, ClientMenuCosmeticSlot, SliderListener

### Community 16 - "ItemWorldObject"
Cohesion: 0.10
Nodes (19): ItemKind, Apple, Banana, None, Water, ItemWorld, Map, Slip (+11 more)

### Community 17 - "EffectManager"
Cohesion: 0.11
Nodes (10): EffectRequest, Definition, Direction, DurationSeconds, Notify, SourcePlayerId, DogProjectile, SkillProjectile (+2 more)

### Community 18 - "com.unity.modules.imgui@1.0.0"
Cohesion: 0.08
Nodes (25): dependencies, depth, source, version, dependencies, depth, source, version (+17 more)

### Community 19 - "com.unity.nuget.mono-cecil@1.11.6"
Cohesion: 0.08
Nodes (25): dependencies, depth, source, version, dependencies, depth, source, url (+17 more)

### Community 21 - "ClientProfileStore"
Cohesion: 0.20
Nodes (4): ClientProfile, ClientProfileStore, Profile, SaveFilePath

### Community 23 - "ResultSceneDirector"
Cohesion: 0.07
Nodes (18): CharacterDefinition, CharacterId, ResultModel, VictoryPoseIndex, VictoryPoseCatalog, DeathMotion, VictoryPoseCount, ResultMotionPlayer (+10 more)

### Community 24 - "ClientCosmeticDefinition"
Cohesion: 0.19
Nodes (11): ClientCosmeticDefinition, ClientCosmeticKind, Skin, VictoryPose, Voice, ClientItemDefinition, ClientItemKind, Consumable (+3 more)

### Community 25 - "EffectObject"
Cohesion: 0.15
Nodes (6): EffectObject, CasterId, Definition, SkillId, SourcePlayerId, EffectObjectManager

### Community 27 - "com.unity.modules.physics@1.0.0"
Cohesion: 0.07
Nodes (28): dependencies, depth, source, version, dependencies, depth, source, version (+20 more)

### Community 28 - "SkillCaster"
Cohesion: 0.14
Nodes (7): SkillCaster, ActiveEndsAt, Facing, IsTagger, PlacedCount, ServerTime, Skill

### Community 29 - "com.unity.test-framework@1.4.6"
Cohesion: 0.08
Nodes (25): dependencies, depth, source, url, version, dependencies, depth, source (+17 more)

### Community 30 - "ClientMenuActionType"
Cohesion: 0.10
Nodes (20): ClientMenuActionType, ClaimReward, CreateRoomPreview, EquipSelected, JoinRoomPreview, LeaveRoomPreview, OpenPage, PlayEquippedCharacterVoice (+12 more)

### Community 32 - "ItemKind"
Cohesion: 0.14
Nodes (3): PlayerItemInventory, Held, InUse

### Community 33 - "SkillDefinition"
Cohesion: 0.10
Nodes (20): SkillDefinition, ArmDelay, Charges, CooldownAfterEffect, CooldownSeconds, Effect, ObjectLifetime, ObjectLimit (+12 more)

### Community 35 - "B 작업지침서"
Cohesion: 0.25
Nodes (6): 1. B와 먼저 합의할 계약, 2. 작업 순서, 3. 파일과 AI 작업 범위, 4. PR 완료 조건, 5. 커밋·업로드할 틀, A 작업지침서 — Relay·NGO와 Unity 통합

### Community 36 - "com.unity.modules.uielements@1.0.0"
Cohesion: 0.12
Nodes (16): dependencies, depth, source, url, version, depth, source, version (+8 more)

### Community 37 - "com.unity.modules.imageconversion"
Cohesion: 0.12
Nodes (16): dependencies, depth, source, version, dependencies, depth, source, version (+8 more)

### Community 40 - "manifest.json"
Cohesion: 0.14
Nodes (13): com.unity.modules.audio@1.0.0, com.unity.modules.particlesystem@1.0.0, com.unity.modules.unityanalytics@1.0.0, com.unity.modules.vectorgraphics@1.0.0, com.unity.modules.wind@1.0.0, com.unity.netcode.gameobjects@2.14.0, com.unity.modules.audio, com.unity.modules.particlesystem (+5 more)

### Community 41 - "dependencies"
Cohesion: 0.14
Nodes (14): dependencies, com.unity.ai.navigation@2.0.12, com.unity.modules.adaptiveperformance@1.0.0, com.unity.modules.androidjni@1.0.0, com.unity.modules.physics2d@1.0.0, com.unity.modules.terrainphysics@1.0.0, com.unity.modules.unitywebrequestassetbundle@1.0.0, com.unity.modules.unitywebrequestaudio@1.0.0 (+6 more)

### Community 42 - "com.unity.services.deployment"
Cohesion: 0.14
Nodes (14): dependencies, depth, source, url, version, dependencies, depth, source (+6 more)

### Community 43 - "SessionManager"
Cohesion: 0.17
Nodes (6): ClientMenuSessionComposition, LobbyBootstrap, LobbyConnectionGate, Test_endMatch, SessionManager, State

### Community 44 - "InGameSceneLoader"
Cohesion: 0.13
Nodes (4): InGameSceneLoader, LoadedScene, ResultSceneLoader, LoadedScene

### Community 45 - "SessionNetworkState"
Cohesion: 0.18
Nodes (6): NetworkPlayerSpawner, SessionNetworkState, LocalCharacterId, PlayerCount, Status, Winner

### Community 46 - "com.unity.ext.nunit"
Cohesion: 0.15
Nodes (13): dependencies, depth, source, version, dependencies, depth, source, url (+5 more)

### Community 47 - "EffectDefinition"
Cohesion: 0.13
Nodes (13): EffectDefinition, CharacterFlags, DurationSeconds, EffectId, Reapplication, EffectReapplication, Independent, Refresh (+5 more)

### Community 49 - "Image"
Cohesion: 0.15
Nodes (6): CooldownSlot, IsEquipped, IsLocked, Timer, CooldownTimer, ItemSlotView

### Community 50 - "com.unity.modules.ai@1.0.0"
Cohesion: 0.17
Nodes (12): dependencies, depth, source, url, version, dependencies, depth, source (+4 more)

### Community 51 - "MovementEffectDefinition"
Cohesion: 0.18
Nodes (9): MovementEffectDefinition, Amount, CharacterFlags, Kind, MovementEffectKind, ForcedMovement, Slip, SpeedMultiplier (+1 more)

### Community 53 - "com.unity.modules.physics2d"
Cohesion: 0.18
Nodes (11): dependencies, depth, source, version, dependencies, depth, source, version (+3 more)

### Community 54 - "MovementEffectState"
Cohesion: 0.18
Nodes (8): MovementEffectState, ForcedPlanarVelocity, HasForcedMovement, Neutral, SpeedMultiplier, Stunned, MovementEffectSync, State

### Community 56 - "ClientCharacterId"
Cohesion: 0.17
Nodes (8): ClientEconomyService, ClientCharacterId, Any, Cat, Dog, Duck, Rabbit, Squirrel

### Community 57 - "SessionData"
Cohesion: 0.11
Nodes (8): LobbySlotData, SessionData, JoinCode, LocalIsHost, Message, PlayerCount, Slots, Status

### Community 58 - "unityengine_scenemanagement"
Cohesion: 0.24
Nodes (3): MushroomSurvival.ClientUI, MushroomSurvival.Editor, MushroomSurvival.ClientUI.Editor

### Community 60 - "ClientCharacterPresenter"
Cohesion: 0.27
Nodes (3): ClientCharacterPresenter, ClientCharacterRendererSlot, ClientCharacterSceneBinding

### Community 61 - "RunnerCharacter"
Cohesion: 0.29
Nodes (6): RunnerCharacter, Cat, Dog, Duck, Rabbit, Squirrel

### Community 64 - "com.unity.collab-proxy"
Cohesion: 0.33
Nodes (6): dependencies, depth, source, url, version, com.unity.collab-proxy

### Community 66 - "ClientMenuCatalog"
Cohesion: 0.18
Nodes (3): ClientStateDebugWindow, ClientCharacterDefinition, ClientMenuCatalog

### Community 106 - "CharacterStateMachine"
Cohesion: 0.13
Nodes (8): CharacterStateMachine, Action, AllowsItemUse, AllowsPlayerActions, Effects, Elimination, IsEliminated, StopsMovement

### Community 110 - "MatchResultEntry"
Cohesion: 0.17
Nodes (3): MatchResultEntry, WinnerAnnouncement, IsActive

### Community 111 - "ActiveEffect"
Cohesion: 0.40
Nodes (3): ActiveEffect, ExpiresAt, Request

### Community 112 - "NetworkBehaviour"
Cohesion: 0.18
Nodes (5): MushroomMatchResultBroadcaster, MushroomTaggerVisual, MushroomMatchResultSignal, NetworkPlayerReadiness, IsReady

### Community 114 - "dependencies"
Cohesion: 0.10
Nodes (20): dependencies, depth, source, version, depth, source, version, dependencies (+12 more)

### Community 115 - "WinnerFocus"
Cohesion: 0.18
Nodes (6): WinnerFocus, BannerVisible, FocusedClientId, IsFocused, WinnerBanner, IsVisible

### Community 116 - "LocalPlayerCameraFollow"
Cohesion: 0.17
Nodes (5): LocalPlayerCameraFollow, ActiveTarget, FollowDistance, SpectatorCycleSmokeProbe, WinnerFocusSmokeProbe

### Community 118 - "SpectatorMode"
Cohesion: 0.21
Nodes (4): SpectatorMode, IsCelebrating, IsSpectating, WatchedClientId

### Community 126 - "MatchResultStore"
Cohesion: 0.21
Nodes (3): MatchResultStore, Entries, IsReady

### Community 130 - "DuckEgg"
Cohesion: 0.22
Nodes (3): DuckEgg, IsArmed, TaggerTrap

### Community 133 - "ItemSurfaceKind"
Cohesion: 0.24
Nodes (7): ItemSurface, Kind, ItemSurfaceKind, Border, Bridge, Ground, Other

### Community 135 - "InGameCooldownHud"
Cohesion: 0.22
Nodes (3): InGameCooldownHud, ItemSlot, SkillSlot

### Community 136 - "Assets/Scripts/Features"
Cohesion: 0.22
Nodes (9): Assets/Scripts/Data, Assets/Scripts/Features, Assets/Scripts/Managers, 데이터·매니저·기능 구조, 독버섯 폭탄 주의보 멀티플레이 아키텍처, 목표 런타임 흐름, 씬 전환, 작성·검토 기준 (+1 more)

### Community 137 - "구조"
Cohesion: 0.25
Nodes (6): LobbySettings, 검증 기록, 구조, 실행, 이번 커밋 범위, 첫 커밋 검토 — 4인 Relay 접속 틀

### Community 138 - "B 작업지침서"
Cohesion: 0.29
Nodes (7): 1. 첫 빌드 기준, 2. 작업 순서, 3. A를 기다리지 않고 HUD 개발하기, 4. 파일과 AI 작업 범위, 5. PR 완료 조건, B 작업지침서, 담당 배정 · 2026-11-12

## Knowledge Gaps
- **213 isolated node(s):** `OpenPage`, `SelectCharacter`, `SelectShopCategory`, `SelectCosmeticSlot`, `PurchaseSelected` (+208 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 621 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **87 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `ClientMenuController` connect `ClientMenuController` to `ClientMenuCatalog`, `ClientShopGridLayoutSetup.SyncForCatalog`, `ClientCharacterPreviewSetup.Setup`, `Transform`, `SessionManager`, `ClientMenuController.Dispatch`, `GameObject`, `Image`, `MenuItem`, `ClientMenuSessionBridge`, `ClientProfileStore`, `ClientCharacterId`, `ClientCosmeticDefinition`, `ClientCharacterPresenter`, `ClientMenuNetworkIntegration`?**
  _High betweenness centrality (0.083) - this node is a cross-community bridge._
- **What connects `OpenPage`, `SelectCharacter`, `SelectShopCategory` to the rest of the system?**
  _213 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `MushroomSurvival` be split into smaller, more focused modules?**
  _Cohesion score 0.07885304659498207 - nodes in this community are weakly interconnected._
- **Why does `MushroomSurvival` connect `MushroomSurvival` to `DuckEgg`, `ItemBox`, `ItemSurfaceKind`, `system`, `구조`, `OwnerNetworkTransform`, `SessionData`, `ResultMotionPlayer.cs`, `ActiveEffect`, `ItemWorldObject`, `EffectDefinition`, `SessionManager.cs`, `unityengine_ui`, `RunnerCharacter`?**
  _High betweenness centrality (0.057) - this node is a cross-community bridge._
- **Should `ItemBox` be split into smaller, more focused modules?**
  _Cohesion score 0.07111756168359942 - nodes in this community are weakly interconnected._
- **Why does `CharacterStateMachine` connect `CharacterStateMachine` to `MushroomSurvival`, `CharacterVisibility`, `DuckEgg`, `CameraEffectManager`, `CharacterEffects`, `InGameCooldownHud`, `EliminationResult`, `ItemWorldObject`, `Vector3`, `SkillCaster`, `ItemKind`, `SkillRangePreview`, `Image`, `SkillInput`, `MovementEffectState`, `NetworkObject`, `Rigidbody`, `RigidbodyMovement`, `NetworkBehaviour`, `SpectatorMode`, `SkillSceneSetup.ConfigurePlayer`, `MushroomMatchRoundController`?**
  _High betweenness centrality (0.052) - this node is a cross-community bridge._
- **Should `CameraEffectManager` be split into smaller, more focused modules?**
  _Cohesion score 0.08712121212121213 - nodes in this community are weakly interconnected._