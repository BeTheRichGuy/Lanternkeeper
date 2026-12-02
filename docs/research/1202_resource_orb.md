# 1202 생명·자원 구슬 — 디아블로식 "안에서 빛나는 액체" 조사

희승 12-02: "집중 게이지 민트 단색 너무 안예쁜데, 디아블로에 보면 마나통같은거 되게 영롱하게 안에서 빛나는데 그런식으로."

## 디아블로 구슬이 영롱해 보이는 이유 (II·III·IV 공통 요소)

| 요소 | 무엇을 하나 | 출처 |
|---|---|---|
| 흐르는 속 무늬 | 별무늬(노이즈) 텍스처를 3장 겹쳐 각각 다른 방향·속도로 흘리고 곱한다 → 한 장이 흐르는 것보다 훨씬 복잡한 소용돌이로 보인다 (D3) | Simon Schreibt, *Diablo 3 Resource Bubbles* |
| 차오른 높이 | 0~1 `Level` 값 하나가 채움 높이를 정하고, 수면 위는 빈 유리 | 같은 글, GameDev.net 재구현 |
| 수면의 빛 줄 | 수면에 밝은 선 — 높이를 한눈에 읽게 하고 "위에서 빛을 받는 액체"로 보이게 | GameDev.net *Diablo 3 Resource Bubbles* |
| 일렁임 | 수면이 사인파로 출렁이고 거품처럼 보이는 노이즈 | GameDev.net, 80.lv(UE5 D4 재현) |
| 부피감 | 흐르는 무늬를 구면처럼 휘어(가장자리 압축) 공처럼 보이게, 가장자리는 어둡게 | Ben Golus 방식(단일 쿼드 UV 변형) 언급, 80.lv Chequi D4 재현(Tuatara의 "panning texture에 볼륨" 팁) |
| 유리 반사광 | 왼쪽 위의 초승달 하이라이트 + 작은 점 — 구슬이 유리 그릇이라는 신호 | D2/D3/D4 화면 공통(직접 관찰), WoW 애드온 rOrbs·oUF_Diablo 재현 |
| 위험 맥동 | 생명이 낮으면 맥동(애드온 재현들 공통) | CurseForge rOrbs |

D4의 공식 기술 해설은 없다 — 위는 D3 해설과 팬 재현에서 가져온 것.

## Emberlast에 맞춘 결정

- **픽셀 아트 톤**: 셰이더가 마스크 텍스처의 텍셀 격자로 UV를 양자화하고, 시간도 12 fps로 끊어 움직인다. 색은 연속 그라데이션이 아니라 5단 팔레트(심연·짙음·중간·밝음·코어)로 끊고, 단 사이는 4×4 베이어 디더.
- **소용돌이**: D3처럼 노이즈 3겹을 서로 다른 방향으로 흘려 곱하되, 텍스처 대신 값 노이즈(텍스처 0장), 구면처럼 휜 좌표 위에서.
- **안에서 빛나는 코어**: 아래 중앙 쪽 방사형 밝기 → 코어 단에서 흰빛 쪽으로.
- **수면**: 두 사인파 합으로 일렁이는 1 텍셀 밝은 선, 그 위는 짙은 빈 유리.
- **가장자리 어둡게 + 유리 반사광**: 타원 비네트, 왼쪽 위 초승달과 반짝이 점.
- **떠오르는 불티**: 액체 속 작은 점이 천천히 위로(셀 해시).
- **가득 참(다음 스킬 강화)**: `_Pulse`=1이면 셰이더가 스스로 밝기를 맥동 — C#에서 매 프레임 색을 바꾸지 않으니 캔버스 재빌드 없음.
- **생명 위험**: `_Alarm`=1이면 붉은 맥동(기존 30% 미만 깜빡임을 셰이더로 옮김).
- **성능**: 구슬당 재질 1개(생명 1·자원 1). 채움·맥동은 재질 값이라 메시 재빌드가 없다. 오버레이 캔버스라 SRP 배처 대상은 아니며, 늘어나는 드로 콜은 몇 개뿐.

## 출처

- Simon Schreibt, Diablo 3 Resource Bubbles — https://simonschreibt.de/gat/diablo-3-resource-bubbles
- GameDev.net, Diablo 3 Resource Bubbles (GLSL 재구현) — https://gamedev.net/blogs/entry/2263632-diablo-3-resource-bubbles
- 80.lv, Diablo-Style Health Orb Shader Made With UE5 (Giovanni Chequi, D4 재현) — https://80.lv/articles/diablo-style-health-orb-shader-made-with-unreal-engine-5
- 80.lv, Making a Diablo-Style Fluid Orb UI Effect in Houdini & UE5 (Simon Verstraete) — https://80.lv/articles/tutorial-making-a-diablo-style-fluid-orb-ui-effect-in-houdini-ue5
- Moure Orb Shader (Unity, zlib, 2015) — https://gitee.com/eloncode/MoureOrbShaderUnity
- CurseForge rOrbs (WoW 애드온, 맥동·소용돌이 재현) — https://www.curseforge.com/wow/addons/rorbs
- Diablo Wiki, Globes — https://diablo.fandom.com/wiki/Globes

## 확인 (12-02, 1080p 전체 화면 빌드)

![직업 4종 × 빈/절반/가득](1202_resource_orb_compare.png)

행: 잿빛기사(열기)·맹세기사(맹세)·바람사냥꾼(집중)·별점술사(예지), 열: 0%·50%·100%(가득 = 맥동). 각 칸 왼쪽이 생명, 오른쪽이 직업 자원.
플레이 중 0.4초 간격 두 장면에서 자원 구슬 안 3,620 픽셀이 바뀜 — 액체가 흐른다. 세이브는 건드리지 않음(-nosaves, 해시 동일). EditMode 641/641.
첫 빌드에서 생명 구슬 코어가 흰빛이 강해 심장이 분홍으로 바래 보여, 생명만 코어 흰빛 비율을 0.65 → 0.4로 낮췄다.
