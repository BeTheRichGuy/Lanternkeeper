# 메인 화면 · 캐릭터 선택 연출 조사 (12-02)

희승: "시작할때 메인화면도 있어야 할 것 같고. 시작하기 전에 캐릭터 고르는 선택창도 모닥불에서 고르는것처럼 뭐 그런 기믹도 하나 넣어주고."

이전 타이틀(12-01, `docs/specs/2026-12-01-full-journey.md` §1)은 사냥터가 멈춘 채 그 위에 반투명 막을 씌우고 로고와 버튼을 얹었다. 화면 뒤로 HUD 없는 게임 장면이 비쳐서 '일시정지 메뉴'처럼 읽혔다. 직업 선택도 카드 4장짜리 표였다.

## 1. 레퍼런스

| 게임 | 메인 화면 | 캐릭터 선택 | 가져올 점 |
|---|---|---|---|
| Diablo II (2000) / Resurrected | 불타는 로고와 어두운 바탕, 메뉴는 세로 한 줄 | 로그 캠프 모닥불 둘레에 일곱 영웅이 서 있다. 하나를 누르면 그 영웅이 불 앞으로 걸어 나오고, 다른 영웅들은 제자리에서 숨 쉰다. 확인(OK)을 눌러야 정해진다 | **모닥불 둘레 · 앞으로 나서기 · 고른 뒤 확인** |
| Diablo IV (출시 ~1.x) | 시네마틱 배경 | 모닥불 둘레에 직업들이 모여 있다. 2.0에서 아이콘 화면으로 바꾸자 팬들은 모닥불을 '유산'이라 부르며 아쉬워했다 ([Icy Veins](https://icy-veins.com/d4/news/the-campfire-is-gone-diablo-4-2-0-has-a-new-character-creation-screen), [Mein-MMO](https://mein-mmo.de/en/diablo-4-removes-a-small-detail-that-became-legendary-through-diablo-2-disappointing-fans-over-20-years-of-nostalgia,1172618), [Blizzard 포럼](https://us.forums.blizzard.com/en/d4/t/new-character-screen-show-campfire-other-classes/187864)) | 모닥불 선택은 장르 팬이 바로 알아보는 기호다 |
| World of Warcraft | — | 캐릭터 선택을 디아블로풍 모닥불 장면으로 바꿨다 ([Dexerto](https://dexerto.com/diablo/blizzard-swapped-diablo-4-and-wow-character-selection-screens-2889732)) | 같은 회사도 다시 쓸 만큼 통하는 연출이다 |
| Darkest Dungeon | 언덕 위 저택 한 장에 2D 인물이 오간다. 개발자는 우울하고 쓸쓸한 느낌을 노렸다 ([GameSpot](https://www.gamespot.com/articles/the-gothic-sensibilities-of-darkest-dungeon/1100-6424880/)) | 야영(Camp)에서 영웅마다 불가에 앉은 스프라이트가 하나씩 있고, 오른쪽 인물은 좌우를 뒤집어 둘러앉은 듯 보이게 한다 ([TV Tropes](https://tvtropes.org/pmwiki/pmwiki.php/VideoGame/DarkestDungeon)) | **스프라이트 몇 장과 좌우 반전만으로 원형 배치를 만든다.** 우리 직업 스프라이트도 8방향이라 그대로 쓸 수 있다 |
| Hades | 전체 화면 영상 배경([Hades II 모딩 위키](https://sgg-modding.github.io/Hades2ModWiki/docs/creating-mods/animations-video/bink)). 메뉴마다 주제에 맞는 모양과 소리를 쓴다([WhatCulture](https://whatculture.com/gaming/hades-14-awesome-details-you-totally-missed?page=5)) | — | 배경이 살아 움직여야 메인 화면으로 읽힌다 |
| Vampire Survivors | 정지 배경, 큰 로고, 버튼 몇 개 | 초상화 격자 | 가벼운 게임은 단순한 쪽이 낫다. 다만 우리 방향(고딕 호러)과는 맞지 않는다 |

메인 메뉴의 역할을 정리한 글: [GamesRadar — the hidden value of video game main menus](https://www.gamesradar.com/au/the-hidden-value-of-video-game-main-menus-and-the-design-secrets-that-compel-you-to-hit-play), [PopMatters — A good menu sets the mood](https://www.popmatters.com/182374-a-good-menu-sets-the-mood-part-5-2495654564.html). 둘 다 플레이 전 몇 초 동안 분위기를 정하는 일이 핵심이라고 본다.

Diablo II 모닥불 화면을 어떻게 설계했는지 밝힌 1차 자료는 찾지 못했다. Diablo II에는 완성된 설계 문서가 따로 없었다고 한다([Postmortem](https://www.cs.hmc.edu/~markk/SWE_copies/postmortem__diablo_ii.html)). 위 표의 동작 설명은 실제 게임 화면을 보고 정리한 것이다.

## 2. 결론

1. **메인 화면은 사냥터를 덮는 막이 아니라 독립된 한 장면이어야 한다.** 우리 키 아트(심연 계단 앞 등불지기의 뒷모습)를 화면 가득 정수 배율로 깔고 움직임을 더한다. 떨어지는 별의 재, 숨 쉬는 등불 빛, 피어오르는 불티가 그 움직임이다. 메뉴는 왼쪽에 세로 한 줄로 두어(Diablo·Hades처럼) 가운데 인물을 가리지 않는다.
2. **캐릭터 선택은 Diablo II 방식을 따른다.** 모닥불을 가운데 두고 네 직업이 반원으로 둘러서서 불을 바라본다. 마우스를 올리면 그 영웅이 몸을 돌려 이쪽을 보고, 고르면 불 앞으로 걸어 나온다. 그러면 정보 패널이 열리고, 확인을 눌러야 시작된다. Darkest Dungeon처럼 기존 8방향 스프라이트와 반전만 쓰므로 **새 에셋은 필요 없다.**
3. 기존 기능(새로 시작·이어하기·캐릭터 바꾸기·삭제·휴지통·데모 잠금·1~4 키·Esc)은 그대로 둔다. Diablo II처럼 '고르기 → 확인' 두 단계가 되지만, 확인은 Enter, 고른 영웅 다시 클릭, 시작 버튼 중 무엇으로도 된다.
