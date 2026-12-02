using System;
using System.Collections.Generic;

namespace Lanternkeeper.Sim
{
    /// <summary>
    /// 데모판과 정식판 (희승 11-25: "데모는 캐릭터 하나 60레벨까지 키우는거까지. 그리고 데모 이후에 게임 구매하면 세이브 데이터
    /// 이어서 진행할 수 있도록 설정."). One code base: a build with the scripting define <c>LK_DEMO</c> is the demo
    /// (메뉴 Lanternkeeper → Build → Demo define). In the demo: one character, Lv 60 and no XP past it (no ember, no
    /// rebirth, no wick), the nightmare door shut; everything else as the full game. The save format and folder are the same,
    /// so the full game simply loads a demo save (<see cref="SaveData.DemoOrigin"/> only remembers where it came from).
    /// </summary>
    public static class Edition
    {
#if LK_DEMO
        public const bool DemoBuild = true;
#else
        public const bool DemoBuild = false;
#endif
        /// <summary>The rules in force. Tests flip it (and put it back); the game never does.</summary>
        public static bool Demo = DemoBuild;

        /// <summary>The line on anything the demo keeps shut.</summary>
        public const string LockedLine = "정식판에서 열립니다";
        public const string EndTitle = "데모는 여기까지 · 정식판에서 이어서 진행됩니다";
        /// <summary>The store page the end card points to. Placeholder until the Steam page is public (empty: the button only closes).</summary>
        public const string StorePageUrl = "";

        /// <summary>
        /// The demo's one character: a class is shut when another class already has a character (the first one is free to
        /// choose). <paramref name="hasCharacter"/> answers for each class; the full game shuts nothing.
        /// </summary>
        public static bool ClassLocked(string classId, IEnumerable<string> classes, Func<string, bool> hasCharacter)
        {
            if (!Demo) return false;
            if (hasCharacter(classId)) return false;
            foreach (var c in classes)
                if (c != classId && hasCharacter(c)) return true;
            return false;
        }
    }
}
