# 스프라이트 스태킹 조사 (2026-11-24)

희승 요청: "Github sprite stacking이라는 기술 찾아서 다운받고, 우리 프로젝트 고도화에 사용할 수 있는 부분 있을지 분석하고 관련 기획 짜봐." 기획은 [1124_sprite_stacking_plan.md](../design/1124_sprite_stacking_plan.md)에 있다. 이 문서는 기술·저장소·성능·라이선스를 다룬다.

---

## 1. 기술이 뭔가

물체를 **위에서 내려다본 납작한 단면(슬라이스) 여러 장**으로 만든다. 바닥 단면부터 지붕 단면까지 아래에서 위로 그리면서, 장마다 같은 각도로 돌리고(회전), 카메라 기울기만큼 세로로 누르고(납작함), 1px씩 위로 올린다(층 간격). 그러면 단면 묶음 하나로 **어느 각도에서도 돌아가는 가짜 3D 물체**가 나온다. Nium, 2D 탑다운 차량 게임, SpriteStack.io 같은 편집기로 알려졌다.

```
for z in 0..슬라이스수-1:          # 바닥부터
    단면 z를 각도 θ로 회전(중심 기준)
    세로를 납작함 배로 누름
    위로 z × 층간격 만큼 올림
    최근접 필터로 그림
```

| 값 | 의미 | 우리 게임 값 |
|---|---|---|
| 납작함(squash) | 카메라 고도의 sin | 2:1 아이소 = 고도 30° → **0.5** |
| 층 간격(spacing) | 카메라 고도의 cos(아트 px) | **0.866** px/층 |
| 회전 θ | 물체가 도는 각 | 격자에 맞춘 물체는 45°일 때 우리 타일 방향과 같다 |

장점은 "그리는 건 단면 몇 장, 보이는 각도는 무한"이다. 단점은 단면을 그려야 하고, 결과가 **복셀(작은 정육면체) 느낌**이 나며, 매 각도의 음영을 손으로 다듬을 수 없다는 점이다.

---

## 2. 찾은 저장소

GitHub API로 `sprite stacking`, `spritestack`, `sprite stack unity`, `sprite-stacking`, `spritestacking`, `sprite stacking shader`를 검색했다(이 PC에는 `gh`가 없어 REST API로 검색). 아래 네 개를 내려받았다. 모두 `git clone --depth 1`이고 위치는 `C:\Unity Projects\research_dl\sprite_stacking\<이름>\`이다. `research_dl/`은 저장소 루트 `.gitignore`에 넣어 커밋되지 않는다. 내려받은 코드는 읽기만 했고 실행·빌드·설치하지 않았으며 아트는 프로젝트로 가져오지 않았다.

| 저장소 | 별 | 라이선스 | 마지막 커밋 | 언어 | 크기(클론) | 고른 이유 |
|---|---|---|---|---|---|---|
| [danielwh2/sprite-stacking](https://github.com/danielwh2/sprite-stacking) | 697 | MIT | 2026-11-21 | Python + HTML | 6.7 MB | 4방향 그림(위·옆·앞·뒤) → 슬라이스 자동 생성. 법선맵·발광 마스크까지 뽑는다. AI 그림 생성 파이프라인과 가장 가깝다 |
| [x3cca/Shader-Stacker](https://github.com/x3cca/Shader-Stacker) (원작 CoolDotty) | 71 | MPL-2.0 | 2026-08-01 | GDScript(Godot 4) | 9.4 MB | 엔진 런타임 렌더러의 표준형: 층 그리기 + 카메라 회전 + 화면 정렬 + 가로세로 다른 줌으로 아이소 흉내 |
| [TigerJ/Unity-Pancakes](https://github.com/TigerJ/Unity-Pancakes) | 15 | MIT | 2018-06-28 | C#(Unity 2018.1) | 7.0 MB | 유일하게 라이선스 있는 Unity 구현. 가장 단순한 "층마다 SpriteRenderer" 방식 |
| [DarkDes/AsepriteSpriteStackEd](https://github.com/DarkDes/AsepriteSpriteStackEd) | 181 | 스크립트 MIT, **그림은 CC-BY-NC** | 2024-07-19 | Lua(Aseprite) | 1.5 MB | 손으로 슬라이스를 그릴 때 쓰는 Aseprite 미리보기·자르기 도구 |

내려받지 않고 기록만 한 것:

| 저장소 | 별 | 라이선스 | 메모 |
|---|---|---|---|
| [loktar00/sprite-stack-engine](https://github.com/loktar00/sprite-stack-engine) | 47 | MIT | WebGL2, 지연 조명·숨은 면 제거. 104 MB(상한 200 MB 안이지만 웹 엔진이라 우리와 거리가 멀어 생략) |
| [VitSoonYoung/SpriteStack2D](https://github.com/VitSoonYoung/SpriteStack2D) | 230 | MIT | Godot. 이름과 달리 "여러 각도에서 찍은 그림 한 장"을 각도에 따라 바꿔 보여 주는 방식이다(진짜 적층 아님) |
| [puszke/Unity-Sprite-stacking](https://github.com/puszke/Unity-Sprite-stacking) | 27 | **없음** | Unity C#. 라이선스가 없어 코드를 가져다 쓸 수 없다 |
| [Gizmo199/fauxton3D](https://github.com/Gizmo199/fauxton3D) | 57 | 불명(NOASSERTION) | GameMaker 엔진 |
| [wolfenrain/sashimi](https://github.com/wolfenrain/sashimi) | 28 | MIT | Flutter Flame |
| [StanislavPetrovV/SpriteStacking](https://github.com/StanislavPetrovV/SpriteStacking) | 38 | MIT | Pygame. 시작 시 각도별 그림을 미리 구워 두는 캐시 방식 |

GitHub 밖의 제작 도구: **SpriteStack.io**(상용 슬라이스 편집기), **MagicaVoxel**(무료 복셀 편집기, 슬라이스 PNG로 내보내기 가능).

---

## 3. 각 저장소가 어떻게 동작하나 (읽은 파일)

### 3.1 danielwh2/sprite-stacking (`skills/sprite-stacking/scripts/views_to_slices.py`, `SKILL.md`, `references/engines.md`)
- **입력**: 한 줄로 놓인 정사영 그림 4장(위·옆·앞·뒤), 흰 바탕, 같은 축척.
- **조각(carve)**: 네 그림의 실루엣이 **모두 덮는 칸만** 남기는 시각 껍질(visual hull) 방식이다. `occ[z] = 위_마스크 & 옆_행[z] & (앞_행[z] | 뒤_행[z])`. `--round`를 주면 각 층을 옆·앞 폭이 그리는 타원으로 다시 깎는다(탑·항아리용).
- **색 칠하기**: 위에서 보이는 칸은 위 그림 색, 벽면 칸은 가장 가까운 면(옆·앞·뒤)의 그 높이 줄 색을 쓴다. 아래층일수록 약간 어둡게(`--shade`).
- **부가 출력**: `--normals`(복셀 점유를 소벨 필터로 미분해 층마다 법선맵), `--emissive`(밝고 채도 높은 작은 표면 → 발광 마스크), `--html`(회전·단면·폭발 보기·16방향 시트 내보내기를 하는 단독 뷰어).
- **렌더 규칙**(SKILL.md, 쓸 만한 것만): 출력 외곽선은 **다 그린 뒤 한 번만**(층마다 그리면 몸통에 줄무늬), 회전 중심은 `(w-1)/2`로 대칭(아니면 90°마다 반 픽셀 흔들림), 움직임은 실수 좌표로 두고 마지막 그릴 때만 스냅, 물체끼리는 **땅 접점 기준으로 통째로** 정렬(다른 물체와 층을 섞지 않음), 1px 가는 부분(기둥·밧줄)은 돌 때 깜빡이므로 2px 이상, **움직이지 않는 적층은 시작할 때 보통 스프라이트로 구워 둘 것**("나무 200그루 × 30층 = 프레임당 6,000번 그리기").
- **Unity 안내**: "층마다 자식 SpriteRenderer, 정렬 순서 오름차순, Point 필터, 부모는 정수 픽셀에 스냅. 외곽선은 RenderTexture에 한 번 그린 뒤." 한 단락뿐이다.
- 주의: 이 저장소는 AI 에이전트용 "스킬"이라 `SKILL.md`가 에이전트에게 지시하는 글이다. 데이터로만 읽었고 설치하지 않았다.

### 3.2 x3cca/Shader-Stacker (`addons/ShaderStacker/SpriteStack/SpriteStack.gd`, `StackCamera/StackCamera.gd`)
- 이름은 "셰이더"지만 Godot 4판은 **셰이더가 아니다**. `_draw()`에서 층마다 `draw_texture_rect_region`을 한 번씩 부른다(층 수만큼 그리기 명령).
- 층의 위 방향 벡터 = `(0, -pitch)`를 `yaw + 카메라 회전 - 노드 회전`만큼 돌린 뒤 `zoom.x / zoom.y`(가로세로 줌 비)를 곱한다. **세로 줌을 줄여 아이소처럼 누르는** 방식이라, 카메라가 돌아도 물체 높이 방향이 맞게 따라간다.
- `StackCamera`가 매 프레임 참여 노드를 (높이 z, 회전된 화면 y) 순으로 정렬해 `z_index`를 다시 매긴다. 노드 수에 비례하는 정렬 비용.
- 쓸 만한 것: "카메라가 도는 게임에서 적층이 빛난다"는 점이 코드에 그대로 드러난다. 우리는 카메라가 돌지 않는다.

### 3.3 TigerJ/Unity-Pancakes (`Assets/Scripts/SpriteStacker.cs`)
- `Sprites` 리스트를 받아 층마다 자식 GameObject + SpriteRenderer를 만들고 `sortingOrder = 층 번호`, 위치를 `OffsetX/OffsetY`씩 누적한다. 회전은 `Update`에서 자식마다 `transform.Rotate`(일정 속도) 또는 목표를 향해 `AngleAxis`.
- **세로 납작함이 없다**(완전 위에서 본 시점 전용). 정렬 순서를 0부터 쓰므로 다른 물체와 섞이면 정렬이 깨진다. 우리 게임에 그대로 쓸 수 없고, "가장 단순한 Unity 형태" 참고용이다.

### 3.4 DarkDes/AsepriteSpriteStackEd (`SpriteStack_Previewer.lua`, `SpriteStack_Slicer.lua`)
- 미리보기: Aseprite의 **프레임 하나 = 슬라이스 하나**로 보고, 회전·층 간격·높이 축소(카메라 기울기)를 실시간으로 보여 주며 360° 회전 애니를 내보낸다.
- 자르기: 평면 그림을 세로 줄마다 잘라 프레임으로 만든다(옆모습 그림 → 층).
- 우리에게 의미: 손으로 슬라이스를 다듬을 때 쓸 도구. Aseprite는 GDD §17.3의 선택 도구라 아직 없다.

---

## 4. 성능

| 방식 | 그리기 횟수 | CPU | 겹쳐 그리기(overdraw) | 픽셀 정확도 | 비고 |
|---|---|---|---|---|---|
| A. 층마다 SpriteRenderer (Pancakes, engines.md의 Unity 안내) | 물체당 N개 렌더러. 같은 아틀라스·머티리얼이면 2D 렌더러가 묶어 그려 드로우콜은 적다 | 렌더러 N개의 컬링·정렬 비용. 30층 × 20개 = 600 렌더러 | 발밑 면적 × N | 우리 월드는 정수 배율(×2~×4) 텍스처에 그리므로 **회전된 층이 아트 픽셀 격자보다 잘게** 찍혀 섞인 크기 픽셀(mixel)이 생긴다 | 정렬은 `SortingGroup`으로 묶어야 다른 물체와 안 섞인다 |
| B. 한 장 셰이더(쿼드 하나, 픽셀마다 층을 위에서 아래로 훑어 처음 맞는 층 색) | 물체당 1 | 거의 없음 | 쿼드 면적 × 최대 N 텍스처 읽기 | 셰이더에서 아트 픽셀 격자로 좌표를 내림하면 정확하게 만들 수 있다 | 직접 짜야 한다. URP 2D Lit 셰이더 구조는 우리 `GradedLit`에 이미 있다 |
| C. **구워 두기**(N방향 프레임 시트로 미리 렌더) | 물체당 1(보통 스프라이트) | 없음(플립북) | 없음 | 1 아트 px로 미리 래스터하므로 **완벽** | 각도가 16~32개로 끊긴다. 회전 중 살짝 계단. 메모리: 48×56 × 32프레임 ≈ 86K px, 물체당 0.3 MB 미만 |

우리 규모(바닥 드롭 수십 개, 보스 소품 몇 개)에서는 A·B·C 모두 PC 비용이 무시할 만하다. 결정 요인은 성능이 아니라 **픽셀 정확도와 기존 파이프라인 결합**이다. 그 기준으로는 C가 압도적이다. `SpriteCatalog`가 이미 플립북 클립(프레임·fps·반복)을 다루고, `GradedLit`/`ActorSprite` 셰이더와 정렬(`IsoProjection.SortOrder`)이 그대로 돈다.

---

## 5. 라이선스 메모 (가져다 쓸 수 있나)

| 저장소 | 코드 재사용 | 조건 |
|---|---|---|
| danielwh2/sprite-stacking | **가능** | MIT. 파이썬 도구를 `tools/`(Assets 밖)에 두고 쓰면 저작권 문구와 LICENSE를 함께 둔다. 출시 빌드에 들어가지 않는 개발 도구라 고지 부담도 작다 |
| TigerJ/Unity-Pancakes | 가능(MIT) | 다만 30줄짜리 단순 코드라 가져올 이유가 없다. 직접 쓰는 편이 낫다 |
| x3cca/Shader-Stacker | 조건부 | MPL-2.0은 **파일 단위 카피레프트**: 그 파일을 고쳐 배포하면 그 파일 소스를 MPL로 공개해야 한다. GDScript라 어차피 못 쓴다. 아이디어(줌 비로 아이소 누르기, 화면 y 정렬)만 참고 |
| DarkDes/AsepriteSpriteStackEd | 스크립트 가능(MIT) | **예제 그림은 CC-BY-NC(비상업)** — 상용 게임에 절대 넣지 않는다 |
| puszke/Unity-Sprite-stacking | 불가 | 라이선스 없음 = 모든 권리 보유 |

기법 자체(층을 쌓아 그리기)는 누구의 것도 아니다. 우리 구현은 직접 작성한다. 시험 스크립트(아래 §6)도 내려받은 코드를 쓰지 않고 새로 썼다.

---

## 6. 오프라인 시험 (PixelLab 생성 0회)

직접 쓴 파이썬 스크립트로 우리 각도(납작함 0.5, 층 간격 0.866)에서 적층을 그려 봤다. 스크립트(`stack_mock.py`)와 결과 그림은 `docs/research/sprite_stacking/`에 있다. 다시 그리려면 `python -I docs/research/sprite_stacking/stack_mock.py "C:/Unity Projects" docs/research/sprite_stacking`.

| 파일 | 내용 |
|---|---|
| `01_turntable_angles.png` | 절차 생성 등불(26층)·상자(15층)·룬 기둥(34층), 고유 아이콘 2개를 4px 두께 판으로 늘린 것(32층). 0°~180° 일곱 각도, ×3 |
| `02_vs_project_art.png` | 같은 아트 픽셀 배율에서 우리 PixelLab 소품(상자·기둥·첫 등불)과 나란히 |
| `03_normal_lighting.png` | 적층에서 계산한 법선으로 움직이는 빛(등불)을 비춘 룬 기둥 4방향. 룬은 발광 마스크로 빛과 무관하게 밝음 |
| `04_drop_swing.png` | 고유 아이콘 판을 ±30° 흔든 모습(왼쪽 끝은 원래 평면 아이콘) |
| `turn_*.gif` | 각 물체 32프레임 회전, `turn_drop_swing.gif`은 ±30° 흔들기 |

**본 것**
1. **기하학적 물체는 깔끔하게 돈다.** 등불·기둥처럼 축대칭이거나 상자형인 물체는 32방향 어디서도 무너지지 않는다. 룬 띠처럼 발광하는 선은 도는 동안 잘 읽힌다.
2. **우리 아트와 결이 다르다.** PixelLab 소품은 손으로 칠한 듯한 빛·그늘·이끼·금이 있는데, 적층은 면마다 같은 색이 반복되는 복셀 느낌이다. 같은 장면에 섞으면 적층 물체가 "다른 게임 물건"처럼 보인다. 같은 품질에 맞추려면 발밑 48~64px, 40~60층, 층마다 손질이 필요하다(물체당 수 시간).
3. **아이콘 판은 90°에서 3~4px 막대가 된다**(동전 옆면). 한 바퀴 돌리기보다 ±30° 흔들기가 낫다. 흔들어도 32px 아이콘의 잔선이 줄 단위로 약간 기어 다녀, 평면 아이콘보다 선명함은 떨어진다. 얻는 것은 "두께와 움직임"이다.
4. **적층의 법선은 공짜로 맞는다.** 볼륨에서 법선을 뽑으니 각도마다 정확한 법선맵이 나온다. 트랙 1-1(법선맵 조명)에서 PixelLab 그림에 법선을 "추정"해야 하는 문제를, 적층으로 만든 물체에 한해서는 없앤다.
5. 회전하지 않는 물체에는 이득이 없다. 고정 카메라에서 한 각도로만 보이면 보통 스프라이트와 똑같다.

---

## 7. 한 줄 정리

스프라이트 스태킹은 **카메라가 돌거나 물체가 도는 게임**의 기술이다. 우리는 카메라가 고정된 2:1 아이소이고 아트가 PixelLab 고해상 도트라서, 월드 전반에 깔 기술은 아니다. 쓸 자리는 "**도는 것이 의미인 소수의 물체**"(고유 드롭, 보스 방 중심 유물, 층층이 도는 마법진)와 "**움직이는 빛을 정확히 받아야 하는 소수의 물체**"(적층 법선)뿐이다. 런타임 렌더러를 새로 넣기보다 **오프라인에서 N방향 플립북과 법선 시트로 구워** 지금 파이프라인에 그대로 꽂는 것이 맞다.
