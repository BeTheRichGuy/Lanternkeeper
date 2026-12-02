using System;

namespace Lanternkeeper.Sim
{
    /// <summary>One thing a townsperson can say (docs/design/1125_town.md P0-2): who says it, when it may come up, and how
    /// urgent it is (a line about this very visit comes before a line about progress, which comes before small talk).</summary>
    public sealed class TownLine
    {
        public TownSpot Speaker;
        public string Id, Text;
        public int Priority;
        public Func<SimWorld, bool> When;
    }

    /// <summary>
    /// The town's people and their lines (GDD §26 tone: loss and forgetting, never gore). One new line per building per
    /// visit; a line once heard is kept in the save. Lines only react to progress the hunt made — no clock anywhere.
    /// </summary>
    public static class TownText
    {
        public const string TownName = "잿빛 마을";

        /// <summary>Who stands at each place (<see cref="TownSpot"/> order); the board, the hall and the nightmare door have nobody.</summary>
        public static readonly string[] Speakers = { "대장장이", "기름지기", "지도 제작자", "불지기", "제단지기", "수상한 행상인", "", "", "" };

        static bool Act(SimWorld w, int act) => w.Hero.DeepestActCleared >= act;
        static bool Reb(SimWorld w, int n) => w.Hero.Rebirths >= n;
        static bool Died(SimWorld w) => w.InTown && w.TownReason == TownReason.Death;
        static bool Cls(SimWorld w, string id) => w.Hero.ClassId == id;
        static bool RecentLegend(SimWorld w)
        {
            foreach (var it in w.RecentDrops) if (it != null && it.Rarity >= Rarity.Legendary) return true;
            return false;
        }
        static bool Enhanced(SimWorld w, int n)
        {
            foreach (var it in w.Hero.Gear.Spots) if (it != null && it.Enhance >= n) return true;
            return false;
        }

        static TownLine L(TownSpot s, string id, int pri, Func<SimWorld, bool> when, string text) =>
            new TownLine { Speaker = s, Id = id, Priority = pri, When = when, Text = text };

        const TownSpot B = TownSpot.Blacksmith, O = TownSpot.OilStore, M = TownSpot.Cartographer, F = TownSpot.Fire, A = TownSpot.Altar, P = TownSpot.Peddler;
        static readonly Func<SimWorld, bool> Always = w => true;

        public static readonly TownLine[] Lines =
        {
            // ---------- 대장장이 ----------
            L(B, "b_hello", 0, Always, "왔나. 쇳물도 별에서 왔지. 나는 그걸 다시 별처럼 벼릴 뿐이야."),
            L(B, "b_soft", 0, Always, "무른 쇠는 없어. 덜 두드린 쇠가 있을 뿐이지."),
            L(B, "b_name", 0, w => w.TownVisits >= 3, "내 이름은 오르반이야. 하루에 한 번씩 소리 내어 부르지. 안개가 그것부터 앗아가거든."),
            L(B, "b_died", 2, Died, "쓰러졌다 돌아온 자의 갑옷은 안쪽부터 봐야 해. 찌그러진 건 겉이 아니라 안이거든."),
            L(B, "b_leg", 1, RecentLegend, "그 주황빛, 오랜만에 보는군. 함부로 녹이지 마. 그런 쇠는 두 번 다시 오지 않아."),
            L(B, "b_unique", 1, w => w.SeenUniques.Count >= 1, "이름 붙은 물건이군. 누가 그걸 끝까지 쥐고 있었는지는 묻지 않으마."),
            L(B, "b_mw", 1, w => Enhanced(w, 5), "다섯 번 넘게 두드린 쇠는 잘 안 잊혀. 실패한 망치질도 쇠가 먼저 기억하지."),
            L(B, "b_act1", 1, w => Act(w, 0), "석관 군주를 베었다고? 그 왕관 쇠는 순도가 좋았을 텐데. …농담이야. 무덤에서 쇠는 가져오지 않아."),
            L(B, "b_act2", 1, w => Act(w, 1), "뿌리 밀림에서 나온 쇠는 녹 대신 이끼가 껴. 닦지 말고 불에 태워야 해."),
            L(B, "b_act3", 1, w => Act(w, 2), "핏덩이 소굴에서 나온 칼은 물에 담그지 마. 핏물이 배어 빠지지 않거든."),
            L(B, "b_act4", 1, w => Act(w, 3), "얼음 동굴에 다녀온 칼은 하루쯤 모루 옆에 둬. 쇠도 떨 줄 알거든."),
            L(B, "b_act5", 1, w => Act(w, 4), "대장간 조합… 내 스승이 거기 있었어. 쇳물에 뛰어든 자들 사이에. 망치 소리를 들었나? 그래, 아직도 두드리고 있군."),
            L(B, "b_act6", 1, w => Act(w, 5), "바닥까지 다녀왔다고? 별 시체 쇠는 아무리 두드려도 식지 않아. 그게 무섭지."),
            L(B, "b_reb1", 1, w => Reb(w, 1), "또 처음부터라고? 그래도 손에 쥔 건 그대로군. 쇠는 사람보다 기억력이 좋아."),
            L(B, "b_reb3", 1, w => Reb(w, 3), "몇 번째 오는 건지 너는 세지 마. 내가 셀 테니. 모루에 금을 하나씩 그어 두지."),
            L(B, "b_lv60", 1, w => w.Hero.Level >= SimWorld.LevelCap, "더 오를 곳이 없다는 얼굴이군. 그럼 모닥불로 가. 거기서 쇠가 아니라 너 자신을 다시 벼려."),
            L(B, "b_ash", 0, w => Cls(w, "ashknight"), "잿불기사라… 그 대검에는 날이 아니라 분노가 서려 있군. 그것도 벼려 주랴?"),
            L(B, "b_oath", 0, w => Cls(w, "oathknight"), "방패에 이름을 새겨 달라던 자가 있었지. 누구 이름이었는지는 끝내 말하지 않더군."),
            L(B, "b_wind", 0, w => Cls(w, "windhunter"), "활은 내 영역이 아니지만 화살촉은 만들어 주지. 도망칠 때 쏘는 것도 화살이니까."),
            L(B, "b_star", 0, w => Cls(w, "starseer"), "별 읽는 손이 쇠를 만지니 떨리는군. 걱정 마. 쇠는 예언을 듣지 않으니까."),

            // ---------- 기름지기 ----------
            L(O, "o_hello", 0, Always, "기름이 마르면 등불도, 너도 끝이야. 아껴 쓰라고."),
            L(O, "o_wick", 0, Always, "네가 잠든 사이에도 심지는 타. 그걸 지키는 게 내 일이지."),
            L(O, "o_soul", 0, w => w.TownVisits >= 2, "이 기름이 뭔지 알아? 쓰러진 자들이 마지막으로 흘린 기억이야. 그러니 함부로 쏟지 마."),
            L(O, "o_died", 2, Died, "등불이 한 번 꺼졌다 다시 붙었어. 그때 빠져나간 게 뭐였는지 기억나?"),
            L(O, "o_store1", 1, w => w.OilStoreLevel >= 1, "통을 하나 더 들였어. 이제 네가 오래 비워도 불은 버틸 거야."),
            L(O, "o_storeMax", 1, w => w.OilStoreLevel >= SimWorld.MaxOilStore, "통이 가득 찼어. 넉넉해. 오늘은 걱정 말고 늦게 와도 돼."),
            L(O, "o_rich", 1, w => w.Bag.LanternOil >= 20, "기름을 이만큼이나 모아 오다니. 저장고를 늘릴 생각 있으면 말해."),
            L(O, "o_act1", 1, w => Act(w, 0), "모래 아래 왕의 기름은 짠 냄새가 나. 눈물이 섞였나 봐."),
            L(O, "o_act2", 1, w => Act(w, 1), "숲 마을 사람들 기름은 풀냄새가 나. 아직 해를 기억하나 봐."),
            L(O, "o_act3", 1, w => Act(w, 2), "…핏덩이 소굴 기름은 받지 않을래. 통이 밤새 뛰거든."),
            L(O, "o_act4", 1, w => Act(w, 3), "얼음 속 기름은 녹이면 아이 웃음소리가 나. 그래서 아주 천천히 녹여."),
            L(O, "o_act5", 1, w => Act(w, 4), "대장간 기름은 뜨거워서 통을 두 겹으로 둘렀어. 아직도 일하고 싶은가 봐."),
            L(O, "o_act6", 1, w => Act(w, 5), "바닥의 기름은 빛이 나지 않아. 그래도 타긴 타. 이상하지."),
            L(O, "o_reb1", 1, w => Reb(w, 1), "환생하고 오면 기름 냄새부터 맡아 봐. 네 것이었던 냄새가 섞여 있을 거야."),
            L(O, "o_ms6", 1, w => w.Milestones >= 6, "세 시간 넘게 내려가 있었지. 심지가 그만큼 짧아졌어. 괜찮아, 내가 갈아 둘게."),
            L(O, "o_lv30", 1, w => w.Hero.Level >= 30, "등불이 처음보다 노래졌어. 많이 먹었구나. 네 기억을."),
            L(O, "o_star", 0, w => Cls(w, "starseer"), "이 불도 별에서 왔어요. 알고 있었죠? …알고 있었구나."),

            // ---------- 지도 제작자 ----------
            L(M, "m_hello", 0, Always, "길은 내가 그려. 내려가는 건 네 몫이고."),
            L(M, "m_wet", 0, Always, "아래로 갈수록 지도가 젖어. 핏덩이 소굴 근처는 특히."),
            L(M, "m_blank", 0, w => w.TownVisits >= 2, "지도 가장자리는 비워 둬. 아직 아무도 돌아와서 말해 주지 않은 곳이니까."),
            L(M, "m_board", 0, w => w.TownVisits >= 2, "게시판 봤어? 오늘 할 일이 붙어 있어. 다 할 필요는 없어. 골라서 해."),
            L(M, "m_died", 2, Died, "쓰러진 자리에 표시해 뒀어. 다음엔 거기서 조금 돌아가."),
            L(M, "m_cart1", 1, w => w.CartographerLevel >= 1, "원정 지령을 붙여 놨어. 보스만 쫓든 보물만 쫓든 네 마음대로."),
            L(M, "m_cart2", 1, w => w.CartographerLevel >= 2, "층 고정이 돼. 같은 층을 계속 돌면 지도가 닳지. 그래도 그 층만큼은 확실히 알게 돼."),
            L(M, "m_cart3", 1, w => w.CartographerLevel >= 3, "도감 먼저라. 이름을 다 적고 내려가겠다는 거지? 그런 사람이 지도를 오래 남겨."),
            L(M, "m_act1", 1, w => Act(w, 0), "석관 군주의 방은 지도에 빈칸으로 남겨 뒀어. 이름 지워진 줄처럼."),
            L(M, "m_act2", 1, w => Act(w, 1), "뿌리 밀림은 매번 모양이 달라. 내가 그리는 동안에도 자라거든."),
            L(M, "m_act3", 1, w => Act(w, 2), "핏덩이 소굴은 안 그렸어. 그린 종이가 다음 날 따뜻해져 있었거든."),
            L(M, "m_act4", 1, w => Act(w, 3), "얼음 요새의 문은 열려 있다고 적었어. 끝까지 열려 있었다고."),
            L(M, "m_act5", 1, w => Act(w, 4), "대장간은 지도보다 소리로 찾는 게 빨라. 망치 소리 쪽으로 내려가."),
            L(M, "m_act6", 1, w => Act(w, 5), "바닥 지도는 없어. 별이 없으면 방향도 없으니까. 네가 돌아와서 그려 줘."),
            L(M, "m_reb2", 1, w => Reb(w, 2), "같은 길을 또 내려가네. 그래도 지도엔 매번 다른 발자국이 찍혀."),
            L(M, "m_wind", 0, w => Cls(w, "windhunter"), "바람사냥꾼은 지도에 도망칠 길부터 그려 달라더군. 부끄러워할 거 없어. 살아 돌아오는 길이잖아."),

            // ---------- 불지기 (모닥불, 환생) ----------
            L(F, "f_hello", 0, Always, "불 곁에 앉아. 여기 불은 꺼진 적이 없어. 우리가 잊어버리지 않는 한."),
            L(F, "f_burn", 0, w => w.TownVisits >= 2, "이 불이 뭘 태우는지 알아? 장작이 아니야. 이름 하나, 얼굴 하나."),
            L(F, "f_cap", 2, w => w.CanRebirth, "다 왔구나. 이제 불에 맡겨. 무엇을 잃을지는 불이 고르지, 네가 아니야."),
            L(F, "f_died", 2, Died, "쓰러졌다 돌아오는 길은 춥지. 불 쬐고 가."),
            L(F, "f_died10", 1, w => w.Deaths >= 10, "몇 번을 쓰러져도 등불이 너를 다시 세워. 그 값을 등불이 어디서 받는지 생각해 봤니?"),
            L(F, "f_reb1", 1, w => Reb(w, 1), "다시 왔구나. 어머니 얼굴은 아직 기억하니? …괜찮아. 대답 안 해도 돼."),
            L(F, "f_reb2", 1, w => Reb(w, 2), "두 번 태운 사람은 불을 덜 무서워해. 그게 더 무섭단다."),
            L(F, "f_reb5", 1, w => Reb(w, 5), "너를 처음 본 날을 나는 기억해. 너는 못 하겠지. 그래서 내가 기억하는 거야."),
            L(F, "f_act1", 1, w => Act(w, 0), "그 왕도 불을 지켰어. 모래 아래에서, 혼자서."),
            L(F, "f_act3", 1, w => Act(w, 2), "병자를 돌보던 사제… 나도 그 사람을 알았어. 손이 따뜻했지."),
            L(F, "f_act6", 1, w => Act(w, 5), "바닥에 다녀왔으면 첫 등불지기를 봤겠구나. 그 사람 얼굴, 너랑 닮았니?"),
            L(F, "f_late", 1, w => w.Milestones >= 12, "밤이 길구나. 아니, 여긴 늘 밤이지. 별이 없으니까."),
            L(F, "f_ash", 0, w => Cls(w, "ashknight"), "화가 많구나. 괜찮아. 화도 불이야. 잘 쓰면 따뜻해."),
            L(F, "f_oath", 0, w => Cls(w, "oathknight"), "맹세는 불에 타지 않아. 그래서 맹세한 사람만 타는 거야."),
            L(F, "f_wind", 0, w => Cls(w, "windhunter"), "한 번 돌아섰던 아이구나. 그래도 다시 내려갔잖아. 그거면 돼."),
            L(F, "f_star", 0, w => Cls(w, "starseer"), "별이 질 걸 알았다고? …그래. 그래도 너도 이 불을 쬐어도 돼."),

            // ---------- 제단지기 (변환 제단) ----------
            L(A, "a_hello", 0, Always, "눈은 안 보여도 룬은 들려. 셋이 모이면 하나가 노래하지."),
            L(A, "a_three", 0, w => w.TownVisits >= 2, "셋이 하나가 되는 건 슬픈 일이 아니야. 같은 노래를 더 크게 부르는 거지."),
            L(A, "a_died", 2, Died, "쓰러질 때 무슨 소리를 들었니? 다음에 그 소리가 들리면 물러서."),
            L(A, "a_rune", 1, w => w.TransmuteFrom != Rune.None, "네 주머니에서 룬끼리 부딪는 소리가 나. 이리 줘 봐."),
            L(A, "a_leg3", 1, w => w.LegendaryRecipeFrom != null, "같은 부위 전설이 셋이나? 하나만 남기고 나머진 내게 맡겨."),
            L(A, "a_runeword", 1, w => w.Hero.RunewordsFound.Count >= 1, "룬어를 엮었구나. 글자가 뜻이 되면 쇠도 기도를 해."),
            L(A, "a_unique", 1, w => w.SeenUniques.Count >= 1, "이름 붙은 물건은 수치가 흔들려. 주인이 바뀔 때마다 조금씩. 다시 굴려 줄 수 있어."),
            L(A, "a_gold", 1, w => w.TrophyCount(TrophyKind.GoldMedal) >= 1, "도감에 금이 붙었더군. 만 번 쓰러뜨린 이름이야. 그 이름들, 한때 다 누구였을까."),
            L(A, "a_act2", 1, w => Act(w, 1), "신목의 장로가 바친 기도, 여기까지 들렸어. 응답은 없었지만."),
            L(A, "a_act4", 1, w => Act(w, 3), "얼음 속 문지기의 손자국… 누가 두드렸는지 알 것 같아. 말하진 않을게."),
            L(A, "a_act6", 1, w => Act(w, 5), "바닥에선 별의 시체가 아직 노래해. 너무 낮아서 귀가 아니라 뼈로 들어."),
            L(A, "a_reb1", 1, w => Reb(w, 1), "환생한 사람 목소리는 반음 낮아져. 무언가 하나를 덜 가져서 그래."),
            L(A, "a_star", 0, w => Cls(w, "starseer"), "별점술사… 너한테선 늘 같은 음이 나. 미안해하는 음."),
            L(A, "a_oath", 0, w => Cls(w, "oathknight"), "서약기사구나. 맹세도 룬처럼 셋이 모이면 무거워져. 하나만 들고 다녀."),

            // ---------- 수상한 행상인 ----------
            L(P, "p_hello", 0, Always, "안을 들여다보면 값이 오르지. 그러니 묻지 마."),
            L(P, "p_luck", 0, Always, "전설이 나오면 내 운이고, 안 나오면 네 운이지."),
            L(P, "p_stock", 0, w => w.TownVisits >= 2, "보스 세 마리마다 짐을 새로 풀어. 시계는 안 봐. 시계 보는 장사꾼은 망해."),
            L(P, "p_died", 2, Died, "쓰러지고도 가방은 그대로네. 운이 좋은 건지, 등불이 좋은 건지."),
            L(P, "p_rich", 1, w => w.Bag.AshShards >= 500, "주머니가 무거워 보이는데. 무거운 건 내가 덜어 주지."),
            L(P, "p_leg", 1, RecentLegend, "그 주황빛 어디서 났어? 아니, 말하지 마. 내 물건이 아닌 것만 확인했으면 됐어."),
            L(P, "p_restock", 1, w => w.PeddlerRestocks >= 3, "물건이 맘에 안 들면 안 사도 돼. 다음 짐 풀 때까지 그대로 둘 테니."),
            L(P, "p_act1", 1, w => Act(w, 0), "석관 군주 무덤은 안 털었어. 그런 데는 먼저 간 사람이 다 털었거든."),
            L(P, "p_act3", 1, w => Act(w, 2), "핏덩이 소굴 물건은 안 받아. 상자가 밤에 숨을 쉬어."),
            L(P, "p_act5", 1, w => Act(w, 4), "대장간 조합 물건은 비싸. 만든 사람이 아직 살아서 망치질을 하니까."),
            L(P, "p_reb1", 1, w => Reb(w, 1), "또 처음이야? 단골은 알아봐. 네가 날 못 알아봐도."),
            L(P, "p_ms6", 1, w => w.Milestones >= 6, "오래 내려가 있었네. 그사이 물건이 세 번 바뀌었어. 아니, 네 번인가."),
            L(P, "p_wind", 0, w => Cls(w, "windhunter"), "사냥꾼 양반, 도망칠 때 신는 신발 있는데. 아, 필요 없다고? 농담이야."),
        };

        /// <summary>The board's day of work: what each kind asks, in words.</summary>
        public static string BoardTaskText(BoardTask t)
        {
            switch (t.Kind)
            {
                case BoardKind.Kills: return $"몬스터 {t.Target.ToString("N0")} 처치";
                case BoardKind.Bosses: return $"보스 {t.Target} 처치 (층 보스 포함)";
                case BoardKind.Elites: return $"정예·챔피언 {t.Target} 처치";
                case BoardKind.Element: return $"{Augments.ElementName(t.Elem)} 원소로 {t.Target.ToString("N0")} 마무리";
                case BoardKind.Ash: return $"잿 파편 {t.Target.ToString("N0")} 모으기";
                case BoardKind.Floors: return $"층 {t.Target}개 돌파";
                default: return $"갈림길 이벤트 {t.Target}번";
            }
        }
    }
}
