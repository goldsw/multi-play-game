# 툰 셰이딩

외부 에셋 없이 URP 17 용 HLSL 로 직접 구현했습니다. 셰이더는 `Mushroom/Toon Lit` 하나이고, 파일은 `Assets/Art/Toon/` 에 있습니다.

## 선택한 방식

* **HLSL**: 외곽선처럼 패스가 둘 이상인 셰이더는 Shader Graph 하나로 만들 수 없고, HLSL 은 PR 에서 diff 로 검토할 수 있습니다.
* **외곽선은 Inverted Hull**: 머티리얼 단위로 켜고 끌 수 있어 캐릭터·상자에만 선이 생깁니다. 깊이·노멀 기반 Full Screen Pass 는 화면 전체(효과, 월드 UI 포함)에 선이 생기고 depth/normal 프리패스와 전체 화면 패스 비용이 듭니다.
  Inverted Hull 의 비용은 외곽선이 켜진 렌더러의 드로우 콜이 하나 더 느는 것입니다. 대신 겹친 면 안쪽의 선은 그리지 않습니다.

## 머티리얼 값

| 값 | 의미 | 기본값 |
| --- | --- | --- |
| Bands | 음영 단계 (2 또는 3) | 맵 2, 캐릭터·상자·벽·시상대 3 |
| Shade Edge | 그림자색이 끝나는 N·L | 2단 0.1, 3단 0.05 |
| Light Edge | 3단에서 가장 밝은 단계가 시작하는 N·L | 0.65 |
| Edge Softness | 단계 경계의 부드러움 | 0.04 |
| Shadow Tint | 그림자 색 (원래 색에 곱함) | (0.66, 0.68, 0.84) |
| Received Shadow Strength | 다른 물체의 그림자를 받는 정도 | 1 |
| Rim Strength / Color / Width | 림 라이트, 0 이면 꺼짐 | 강아지 0.25, 나머지 0 |
| Outline Width | 1080p 화면 기준 픽셀 두께, 0 이면 꺼짐 | 캐릭터 2.5, 상자 2, 벽·시상대 1.5, 맵 0 |
| Outline Color | 외곽선 색 | (0.12, 0.10, 0.16) |
| Box Mesh | Unity 기본 Cube 처럼 모서리 노멀이 갈라진 상자에 켬 | 큐브 캐릭터·상자·벽·시상대 |

`Outline Width` 를 0 에서 올릴 때는 머티리얼의 `SRPDefaultUnlit` 패스도 켜져 있어야 합니다. 선 없이 만든 머티리얼은 이 패스가 꺼져 있으니, Inspector 의 Debug 모드에서 `Disabled Shader Passes` 항목을 지우세요.

## 씬 설정

* 메인 라이트: Soft Shadows, Strength 0.75
* Main Camera 배경: 단색 (0.76, 0.89, 0.96)
* `PC_RPAsset`: MSAA 4x, Shadow Distance 40, Cascade 1
* `PC_Renderer`: SSAO 끔 (색면이 얼룩지지 않게)

## 맵 모델과 배경 텍스처

`Assets/Resources/Models/Maps` 의 FBX 는 자체 머티리얼이 없어, 임포트할 때 `ToonMapModelPostprocessor` 가 툰 머티리얼을 입힙니다. `.meta` 에서 머티리얼을 직접 지정하면 그 지정이 우선합니다.

| 머티리얼 | 텍스처 | 대상 |
| --- | --- | --- |
| `MapGround` | `Map_BaseColor.png` | `Map.fbx` |
| `MapProps` | `Ob_low_DefaultMaterial_BaseColor.png` | 나머지 모델 (술래 버섯 포함) |
| `ItemCrate` | `Ob_low_DefaultMaterial_BaseColor.png` | 아이템 상자 프리팹의 Body (`Item_Box.fbx`) |
| `ItemCrateOutline` | 없음 | 상자 몸체 외곽선만 그리는 큐브 (`Body Outline`) |

* `Ob_low.fbx` 는 소품 전체를 한 메시로 묶은 파일이고, `Ob_low_Ob_BaseColor.png` 는 같은 UV 의 단색 버전입니다. 둘 다 임포트만 했습니다.
* 지형과 소품은 어느 씬에도 배치하지 않았습니다.
* 아이템 상자 모델은 뚜껑이 분리되지 않은 한 메시라 열리는 `Lid` 는 기존 큐브를 그대로 씁니다. 틀과 들어간 판자로 된 메시는 자체 Inverted Hull 이 면을 가로지르는 선을 만들어, 같은 크기의 `Body Outline` 큐브가 외곽선만 그립니다.
* 술래 버섯은 모델에 텍스처가 있으면 그 색을 그대로 쓰고, 없을 때만 `markerColor` 로 칠합니다.

이후에 추가되는 URP Lit 맵 머티리얼은 `Tools > Mushroom Survival > Toon > Apply Toon Materials` 로 바꿀 수 있습니다. 이미 툰 셰이더인 머티리얼의 조절 값은 그대로 둡니다.

## 되돌리기

`Tools > Mushroom Survival > Toon > Revert To URP Lit` 는 툰 머티리얼의 셰이더만 URP Lit 으로 바꿉니다. 색과 텍스처는 그대로입니다. 씬·렌더러 설정까지 되돌리려면 해당 커밋을 revert 하세요.
