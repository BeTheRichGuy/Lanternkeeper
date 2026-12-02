using System.Collections.Generic;

namespace Lanternkeeper.Platform
{
    /// <summary>
    /// Store achievements (docs/research/1125_launch_platform.md §3). The game never talks to Steamworks directly: it tells this
    /// interface which of its own achievement ids are earned and the implementation maps them to store names. The default
    /// is <see cref="LocalAchievements"/>; a Steamworks.NET one replaces it at start-up once the SDK is in the project.
    /// </summary>
    public interface IAchievements
    {
        /// <summary>True when a store is connected and unlocks leave this PC.</summary>
        bool Connected { get; }

        /// <summary>Makes every id in <paramref name="earnedIds"/> earned on the store (idempotent; ids already sent are skipped).</summary>
        void Sync(IEnumerable<string> earnedIds);
    }

    /// <summary>
    /// Save upload (docs/research/1125_launch_platform.md §4). The plan is Steam Auto-Cloud, which needs no code, so the
    /// shipped implementation does nothing; the hooks exist so a Cloud API version can be dropped in without touching the game.
    /// </summary>
    public interface ICloud
    {
        /// <summary>True when the store's cloud is on for this account and game.</summary>
        bool Available { get; }

        /// <summary>One line for the system settings ("로컬 전용", "Steam Cloud 켜짐").</summary>
        string Status { get; }

        /// <summary>A save file was written (a Cloud API version would upload it).</summary>
        void NotifySaved(string path);

        /// <summary>A save file left the save folder for the trash (a Cloud API version would forget it; Auto-Cloud follows the disk).</summary>
        void NotifyRemoved(string path);
    }

    /// <summary>No store: unlocks are only counted (so tests and the settings can see what would be sent).</summary>
    public sealed class LocalAchievements : IAchievements
    {
        readonly HashSet<string> _sent = new HashSet<string>();
        public bool Connected => false;
        public int SentCount => _sent.Count;
        public bool Has(string id) => _sent.Contains(id);

        public void Sync(IEnumerable<string> earnedIds)
        {
            if (earnedIds == null) return;
            foreach (var id in earnedIds) _sent.Add(id);
        }
    }

    public sealed class LocalCloud : ICloud
    {
        public bool Available => false;
        public string Status => "로컬 전용";
        public void NotifySaved(string path) { }
        public void NotifyRemoved(string path) { }
    }

    /// <summary>The services the game uses. A store build assigns its own at start-up, before the first save.</summary>
    public static class PlatformServices
    {
        public static IAchievements Achievements = new LocalAchievements();
        public static ICloud Cloud = new LocalCloud();
    }

    /// <summary>
    /// Our achievement id → Steamworks API name. A published Steam name can never change, so the table freezes the names:
    /// an id missing here falls back to <c>ACH_</c> + the id in capitals (<see cref="Name"/>), and a test keeps both rules honest.
    /// Steam allows 100 achievements before the store page is vetted.
    /// </summary>
    public static class SteamAchievementMap
    {
        public const int MaxBeforeVetting = 100;

        public static readonly (string id, string steam)[] Table =
        {
            ("kills_100", "ACH_KILLS_100"), ("kills_10k", "ACH_KILLS_10K"), ("chain_5", "ACH_CHAIN_5"),
            ("grand_1", "ACH_GRAND_1"), ("grand_100", "ACH_GRAND_100"),
            ("act1", "ACH_ACT1"), ("act2", "ACH_ACT2"), ("act3", "ACH_ACT3"), ("act4", "ACH_ACT4"), ("act5", "ACH_ACT5"), ("act6", "ACH_ACT6"),
            ("legendary", "ACH_LEGENDARY"), ("runeword_1", "ACH_RUNEWORD_1"), ("runeword_5", "ACH_RUNEWORD_5"),
            ("evolve_1", "ACH_EVOLVE_1"), ("evolve_5", "ACH_EVOLVE_5"), ("bronze_10", "ACH_BRONZE_10"), ("gold_1", "ACH_GOLD_1"),
            ("mastery_3", "ACH_MASTERY_3"), ("lv30", "ACH_LV30"), ("ignite_10", "ACH_IGNITE_10"), ("rebirth_1", "ACH_REBIRTH_1"),
            ("loop_1", "ACH_LOOP_1"), ("lv60", "ACH_LV60"),
            ("class_ashknight", "ACH_CLASS_ASHKNIGHT"), ("class_oathknight", "ACH_CLASS_OATHKNIGHT"),
            ("class_windhunter", "ACH_CLASS_WINDHUNTER"), ("class_starseer", "ACH_CLASS_STARSEER"),
            ("unique_1", "ACH_UNIQUE_1"), ("unique_10", "ACH_UNIQUE_10"), ("unique_all", "ACH_UNIQUE_ALL"),
            ("power_5", "ACH_POWER_5"), ("res_4", "ACH_RES_4"), ("mastery_trio", "ACH_MASTERY_TRIO"),
            ("rebirth_3", "ACH_REBIRTH_3"), ("ember_40", "ACH_EMBER_40"), ("bronze_40", "ACH_BRONZE_40"),
            ("silver_5", "ACH_SILVER_5"), ("oil_1", "ACH_OIL_1"), ("oil_4", "ACH_OIL_4"),
        };

        static Dictionary<string, string> _byId;

        /// <summary>The Steam API name for one of our achievement ids.</summary>
        public static string Name(string id)
        {
            if (_byId == null)
            {
                var d = new Dictionary<string, string>();
                foreach (var (i, s) in Table) d[i] = s;
                _byId = d;
            }
            return _byId.TryGetValue(id, out var steam) ? steam : "ACH_" + id.ToUpperInvariant();
        }

        /// <summary>Steam API names are letters, digits and underscores.</summary>
        public static bool IsValidName(string name)
        {
            if (string.IsNullOrEmpty(name) || name.Length > 128) return false;
            foreach (char c in name)
                if (!((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_')) return false;
            return true;
        }
    }
}
