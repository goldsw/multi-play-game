# Graph Report - multi_play_action_game_maybe  (2026-11-26)

## Corpus Check
- 99 files · ~29,100 words
- Verdict: corpus is large enough that graph structure adds value.
- Unclassified: 292 file(s) not represented in the graph (top: .meta 196, .asset 49, .fbx 14)
- WARNING: 292 of 401 files seen (73%) have no supported extractor and are missing from this graph entirely. It may look complete while representing only part of the codebase.

## Summary
- 1557 nodes · 3303 edges · 115 communities (60 shown, 55 thin omitted)
- Extraction: 94% EXTRACTED · 6% INFERRED · 0% AMBIGUOUS · INFERRED: 210 edges (avg confidence: 0.87)
- Token cost: 0 input · 0 output

## Graph Freshness
- Built from commit: `b3af9fee`
- Run `git rev-parse HEAD` and compare to check if the graph is stale.
- Run `graphify update .` after code changes (no API cost).

## Community Hubs (Navigation)
- MushroomSurvival
- MultiplayerSceneSetup.CreateScene
- PlayerCollisionManager
- ItemBox
- CameraEffectManager
- CharacterStateMachine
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
- ReadmeEditor
- ClientCharacterId
- EffectObject
- LobbyView
- com.unity.modules.physics@1.0.0
- SkillCaster
- com.unity.test-framework@1.4.6
- ClientMenuActionType
- PlayerItemInventory
- ItemKind
- SkillDefinition
- SkillRangePreview
- B 작업지침서
- com.unity.modules.uielements@1.0.0
- com.unity.modules.imageconversion
- EffectRequest
- EffectBroadcast
- manifest.json
- dependencies
- com.unity.services.deployment
- LobbyNetworkState
- InGameSceneLoader
- NetworkPlayerSpawner
- com.unity.ext.nunit
- EffectDefinition
- Image
- CooldownSlot
- com.unity.modules.ai@1.0.0
- MovementEffectDefinition
- SkillInput
- com.unity.modules.physics2d
- MovementEffectState
- NetworkObject
- ClientEconomyService
- SessionData
- CooldownTimer
- Sprite
- ClientCharacterPresenter
- RunnerCharacter
- com.unity.modules.unitywebrequest@1.0.0
- ItemBoxSpawner
- com.unity.collab-proxy
- PlayerPositionCorrection
- SkillRangeEnum
- ItemWorldObject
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
- BoxState
- Rigidbody
- RigidbodyMovement
- MovementSmokeProbe
- LobbyPresenter
- EffectObjectManager
- ActiveEffect
- NetworkBehaviour
- ItemIcon.ColorAt
- com.unity.modules.accessibility

## God Nodes (most connected - your core abstractions)
1. `MushroomSurvival` - 74 edges
2. `ClientMenuController` - 60 edges
3. `CharacterStateMachine` - 51 edges
4. `SkillCaster` - 47 edges
5. `LobbyNetworkState` - 43 edges
6. `EffectManager` - 40 edges
7. `SessionManager` - 38 edges
8. `SkillDefinition` - 36 edges
9. `ItemWorldObject` - 32 edges
10. `ItemBox` - 31 edges

## Surprising Connections (you probably didn't know these)
- `구조` --references--> `LobbySettings`  [INFERRED]
  Docs/first-commit-checklist.md → Assets/Scripts/Data/LobbySettings.cs
- `작성·검토 기준` --references--> `RigidbodyMovement`  [INFERRED]
  Docs/multiplayer-architecture.md → Assets/Scripts/Features/Movement/RigidbodyMovement.cs
- `Assets/Scripts/Managers` --references--> `SessionManager`  [INFERRED]
  Docs/multiplayer-architecture.md → Assets/Scripts/Managers/SessionManager.cs
- `경기 규칙 연결` --references--> `MatchPlayerStateManager`  [INFERRED]
  Docs/character-state.md → Assets/Scripts/Managers/MatchPlayerStateManager.cs
- `구조` --references--> `ISessionConnector`  [INFERRED]
  Docs/first-commit-checklist.md → Assets/Scripts/Features/Networking/ISessionConnector.cs

## Import Cycles
- None detected.

## Communities (115 total, 55 thin omitted)

### Community 0 - "MushroomSurvival"
Cohesion: 0.05
Nodes (5): LobbySettings, MovementSettings, MushroomSurvival.ClientUI, MushroomSurvival.Editor, MushroomSurvival

### Community 1 - "MultiplayerSceneSetup.CreateScene"
Cohesion: 0.06
Nodes (20): EffectReapplication, Independent, Refresh, MovementEffectKind, ForcedMovement, Slip, SpeedMultiplier, Stun (+12 more)

### Community 2 - "PlayerCollisionManager"
Cohesion: 0.27
Nodes (3): PlayerCollisionSweep, PlayerCollisionManager, PlayerState

### Community 3 - "ItemBox"
Cohesion: 0.21
Nodes (4): ItemBox, Floor, IsActive, OccupiedPosition

### Community 4 - "CameraEffectManager"
Cohesion: 0.16
Nodes (5): CameraEffectDefinition, CharacterFlags, Overlay, Tint, CameraEffectManager

### Community 5 - "CharacterStateMachine"
Cohesion: 0.06
Nodes (27): CharacterAction, Casting, Eliminated, ForcedMovement, Idle, Stunned, Walking, CharacterEffects (+19 more)

### Community 6 - "com.unity.nuget.newtonsoft-json"
Cohesion: 0.05
Nodes (45): dependencies, depth, source, url, version, dependencies, depth, source (+37 more)

### Community 7 - "com.unity.collections"
Cohesion: 0.06
Nodes (34): dependencies, depth, source, url, version, depth, source, url (+26 more)

### Community 8 - "com.unity.modules.jsonserialize@1.0.0"
Cohesion: 0.06
Nodes (34): dependencies, depth, source, version, dependencies, depth, source, version (+26 more)

### Community 9 - "com.unity.modules.unitywebrequest@1.0.0"
Cohesion: 0.09
Nodes (23): dependencies, depth, source, version, dependencies, depth, source, version (+15 more)

### Community 10 - "Task"
Cohesion: 0.17
Nodes (4): ISessionConnector, RelaySessionConnector, DirectSessionConnector, LobbySmokeRunner

### Community 11 - "packages-lock.json"
Cohesion: 0.08
Nodes (30): dependencies, depth, source, version, dependencies, depth, source, version (+22 more)

### Community 12 - "com.unity.render-pipelines.core"
Cohesion: 0.07
Nodes (29): depth, source, version, dependencies, depth, source, version, dependencies (+21 more)

### Community 13 - "SessionData"
Cohesion: 0.12
Nodes (14): SessionStatus, Connecting, Failed, Leaving, LoadingInGame, Lobby, Offline, Playing (+6 more)

### Community 15 - "ClientMenuController"
Cohesion: 0.10
Nodes (5): ButtonListener, ClientMenuCharacterSlot, ClientMenuController, ClientMenuCosmeticSlot, SliderListener

### Community 16 - "ItemWorldObject"
Cohesion: 0.17
Nodes (10): ItemWorld, Map, Slip, Slow, Stun, ItemWorldRole, Apple, Banana (+2 more)

### Community 17 - "EffectManager"
Cohesion: 0.16
Nodes (4): DogProjectile, SkillProjectile, EffectManager, ActiveEffects

### Community 18 - "com.unity.modules.imgui@1.0.0"
Cohesion: 0.11
Nodes (20): dependencies, depth, source, version, dependencies, depth, source, version (+12 more)

### Community 19 - "com.unity.nuget.mono-cecil@1.11.6"
Cohesion: 0.08
Nodes (25): dependencies, depth, source, version, dependencies, depth, source, url (+17 more)

### Community 21 - "ClientProfileStore"
Cohesion: 0.21
Nodes (5): ClientCharacterLoadout, ClientProfile, ClientProfileStore, Profile, SaveFilePath

### Community 22 - "Vector3"
Cohesion: 0.14
Nodes (9): ItemMap, TileSize, ItemSurface, Kind, ItemSurfaceKind, Border, Bridge, Ground (+1 more)

### Community 23 - "ReadmeEditor"
Cohesion: 0.11
Nodes (8): ReadmeEditor, BodyStyle, ButtonStyle, HeadingStyle, LinkStyle, TitleStyle, Readme, Section

### Community 24 - "ClientCharacterId"
Cohesion: 0.12
Nodes (20): ClientCharacterDefinition, ClientCharacterId, Any, Cat, Dog, Duck, Rabbit, Squirrel (+12 more)

### Community 25 - "EffectObject"
Cohesion: 0.12
Nodes (7): DuckEgg, IsArmed, EffectObject, CasterId, Definition, SkillId, SourcePlayerId

### Community 27 - "com.unity.modules.physics@1.0.0"
Cohesion: 0.10
Nodes (21): dependencies, depth, source, version, dependencies, depth, source, version (+13 more)

### Community 28 - "SkillCaster"
Cohesion: 0.15
Nodes (7): SkillCaster, ActiveEndsAt, Facing, IsTagger, PlacedCount, ServerTime, Skill

### Community 29 - "com.unity.test-framework@1.4.6"
Cohesion: 0.11
Nodes (19): dependencies, dependencies, depth, source, url, version, depth, dependencies (+11 more)

### Community 30 - "ClientMenuActionType"
Cohesion: 0.11
Nodes (19): ClientMenuAction, ClientMenuActionType, ClaimReward, CreateRoomPreview, EquipSelected, JoinRoomPreview, LeaveRoomPreview, OpenPage (+11 more)

### Community 32 - "ItemKind"
Cohesion: 0.13
Nodes (9): ItemKind, Apple, Banana, None, Water, PlayerItemInventory, Held, InUse (+1 more)

### Community 33 - "SkillDefinition"
Cohesion: 0.13
Nodes (15): SkillDefinition, ArmDelay, Charges, CooldownAfterEffect, CooldownSeconds, Effect, ObjectLifetime, ObjectLimit (+7 more)

### Community 34 - "SkillRangePreview"
Cohesion: 0.17
Nodes (3): EffectIndicator, SkillRangePreview, SkillRangeView

### Community 35 - "B 작업지침서"
Cohesion: 0.13
Nodes (13): 1. B와 먼저 합의할 계약, 2. 작업 순서, 3. 파일과 AI 작업 범위, 4. PR 완료 조건, 5. 커밋·업로드할 틀, A 작업지침서 — Relay·NGO와 Unity 통합, 1. 첫 빌드 기준, 2. 작업 순서 (+5 more)

### Community 36 - "com.unity.modules.uielements@1.0.0"
Cohesion: 0.12
Nodes (16): dependencies, depth, source, url, version, depth, source, version (+8 more)

### Community 37 - "com.unity.modules.imageconversion"
Cohesion: 0.08
Nodes (27): dependencies, depth, source, version, dependencies, depth, source, version (+19 more)

### Community 38 - "EffectRequest"
Cohesion: 0.26
Nodes (6): EffectRequest, Definition, Direction, DurationSeconds, Notify, SourcePlayerId

### Community 39 - "EffectBroadcast"
Cohesion: 0.16
Nodes (7): EffectApplied, EffectId, EndsAtServerTime, SourcePlayerId, TargetPlayerId, EffectBroadcast, ServerTime

### Community 40 - "manifest.json"
Cohesion: 0.14
Nodes (13): com.unity.modules.audio@1.0.0, com.unity.modules.particlesystem@1.0.0, com.unity.modules.unityanalytics@1.0.0, com.unity.modules.vectorgraphics@1.0.0, com.unity.modules.wind@1.0.0, com.unity.netcode.gameobjects@2.14.0, com.unity.modules.audio, com.unity.modules.particlesystem (+5 more)

### Community 41 - "dependencies"
Cohesion: 0.14
Nodes (14): dependencies, com.unity.ai.navigation@2.0.12, com.unity.modules.adaptiveperformance@1.0.0, com.unity.modules.androidjni@1.0.0, com.unity.modules.physics2d@1.0.0, com.unity.modules.terrainphysics@1.0.0, com.unity.modules.unitywebrequestassetbundle@1.0.0, com.unity.modules.unitywebrequestaudio@1.0.0 (+6 more)

### Community 42 - "com.unity.services.deployment"
Cohesion: 0.14
Nodes (14): dependencies, depth, source, url, version, dependencies, depth, source (+6 more)

### Community 43 - "LobbyNetworkState"
Cohesion: 0.11
Nodes (6): LobbyBootstrap, LobbyConnectionGate, LobbyNetworkState, LocalCharacterId, PlayerCount, Status

### Community 45 - "NetworkPlayerSpawner"
Cohesion: 0.23
Nodes (3): NetworkPlayerSpawner, SessionManager, State

### Community 46 - "com.unity.ext.nunit"
Cohesion: 0.15
Nodes (13): dependencies, depth, source, version, dependencies, depth, source, url (+5 more)

### Community 47 - "EffectDefinition"
Cohesion: 0.17
Nodes (10): EffectDefinition, CharacterFlags, DurationSeconds, EffectId, Reapplication, FishProjectile, 구성, 스킬·아이템 연결 (+2 more)

### Community 49 - "CooldownSlot"
Cohesion: 0.17
Nodes (7): CooldownSlot, IsEquipped, IsLocked, Timer, InGameCooldownHud, ItemSlot, SkillSlot

### Community 50 - "com.unity.modules.ai@1.0.0"
Cohesion: 0.17
Nodes (12): dependencies, depth, source, url, version, dependencies, depth, source (+4 more)

### Community 51 - "MovementEffectDefinition"
Cohesion: 0.33
Nodes (4): MovementEffectDefinition, Amount, CharacterFlags, Kind

### Community 53 - "com.unity.modules.physics2d"
Cohesion: 0.18
Nodes (11): dependencies, depth, source, version, dependencies, depth, source, version (+3 more)

### Community 54 - "MovementEffectState"
Cohesion: 0.18
Nodes (8): MovementEffectState, ForcedPlanarVelocity, HasForcedMovement, Neutral, SpeedMultiplier, Stunned, MovementEffectSync, State

### Community 57 - "SessionData"
Cohesion: 0.17
Nodes (10): SessionData, JoinCode, LocalIsHost, Message, PlayerCount, Slots, Status, Assets/Scripts/Data (+2 more)

### Community 60 - "ClientCharacterPresenter"
Cohesion: 0.32
Nodes (3): ClientCharacterPresenter, ClientCharacterRendererSlot, ClientCharacterSceneBinding

### Community 61 - "RunnerCharacter"
Cohesion: 0.29
Nodes (6): RunnerCharacter, Cat, Dog, Duck, Rabbit, Squirrel

### Community 62 - "com.unity.modules.unitywebrequest@1.0.0"
Cohesion: 0.09
Nodes (23): dependencies, depth, source, version, dependencies, depth, source, version (+15 more)

### Community 63 - "ItemBoxSpawner"
Cohesion: 0.21
Nodes (3): MatchItems, ItemBoxSpawner, IsMatchPlaying

### Community 64 - "com.unity.collab-proxy"
Cohesion: 0.33
Nodes (6): dependencies, depth, source, url, version, com.unity.collab-proxy

### Community 65 - "PlayerPositionCorrection"
Cohesion: 0.18
Nodes (7): PlayerPositionCorrection, LastAppliedSequence, 데이터·매니저·기능 구조, 독버섯 폭탄 주의보 멀티플레이 아키텍처, 목표 런타임 흐름, 씬 전환, 작성·검토 기준

### Community 66 - "SkillRangeEnum"
Cohesion: 0.40
Nodes (5): SkillRangeEnum, DirectionLine, None, SelfCircle, TargetCircle

### Community 67 - "ItemWorldObject"
Cohesion: 0.27
Nodes (4): ItemWorldObject, Item, Source, SourceId

### Community 108 - "MovementSmokeProbe"
Cohesion: 0.31
Nodes (3): OwnerNetworkTransform, MovementSmokeProbe, Assets/Scripts/Features

### Community 111 - "ActiveEffect"
Cohesion: 0.40
Nodes (3): ActiveEffect, ExpiresAt, Request

### Community 114 - "com.unity.modules.accessibility"
Cohesion: 0.40
Nodes (5): dependencies, depth, source, version, com.unity.modules.accessibility

## Knowledge Gaps
- **184 isolated node(s):** `CharacterFlags`, `FadeSeconds`, `OwnerOpacity`, `Opacity`, `JoinCode` (+179 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 545 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **55 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `dependencies` connect `com.unity.modules.imageconversion` to `com.unity.collab-proxy`, `com.unity.modules.uielements@1.0.0`, `com.unity.nuget.newtonsoft-json`, `com.unity.collections`, `com.unity.modules.jsonserialize@1.0.0`, `com.unity.modules.unitywebrequest@1.0.0`, `com.unity.services.deployment`, `packages-lock.json`, `com.unity.render-pipelines.core`, `com.unity.ext.nunit`, `com.unity.modules.ai@1.0.0`, `com.unity.modules.accessibility`, `com.unity.modules.imgui@1.0.0`, `com.unity.modules.physics2d`, `com.unity.nuget.mono-cecil@1.11.6`, `com.unity.modules.physics@1.0.0`, `com.unity.test-framework@1.4.6`, `com.unity.modules.unitywebrequest@1.0.0`?**
  _High betweenness centrality (0.067) - this node is a cross-community bridge._
- **What connects `CharacterFlags`, `FadeSeconds`, `OwnerOpacity` to the rest of the system?**
  _184 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `MushroomSurvival` be split into smaller, more focused modules?**
  _Cohesion score 0.05192107995846314 - nodes in this community are weakly interconnected._
- **Why does `ClientMenuController` connect `ClientMenuController` to `MushroomSurvival`, `MultiplayerSceneSetup.CreateScene`, `LobbyNetworkState`, `ClientMenuController.RefreshCharacter`, `Image`, `ClientProfileStore`, `ClientCharacterId`, `ClientEconomyService`, `ClientCharacterPresenter`?**
  _High betweenness centrality (0.053) - this node is a cross-community bridge._
- **Should `MultiplayerSceneSetup.CreateScene` be split into smaller, more focused modules?**
  _Cohesion score 0.05524537173082574 - nodes in this community are weakly interconnected._
- **Why does `MushroomSurvival` connect `MushroomSurvival` to `ItemKind`, `MultiplayerSceneSetup.CreateScene`, `SessionData`, `ActiveEffect`, `EffectDefinition`, `Vector3`, `RunnerCharacter`?**
  _High betweenness centrality (0.043) - this node is a cross-community bridge._
- **Should `CharacterStateMachine` be split into smaller, more focused modules?**
  _Cohesion score 0.056429232192414434 - nodes in this community are weakly interconnected._