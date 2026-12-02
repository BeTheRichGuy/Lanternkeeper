namespace Lanternkeeper.View
{
    /// <summary>
    /// One modal moment at a time (critique 9, Lv 5: the augment deal, the legendary reveal card and a first tip stood on
    /// the screen together). The order is fixed: the augment deal first (it picks for you after 30 s), then the reveal
    /// card, then the first tips. A moment that waits is held, not dropped: its queue keeps it and its clock stands still.
    /// </summary>
    public static class ModalOrder
    {
        /// <summary>The augment's own auto-pick clock runs only while its cards are on the screen.</summary>
        public static bool HoldAugmentClock(bool offerPending, bool augmentVisible) => offerPending && !augmentVisible;

        /// <summary>The reveal card waits behind a window or screen, and behind the augment deal (waiting or playing).</summary>
        public static bool RevealCovered(bool screenOrWindow, bool augmentPending, bool augmentVisible) => screenOrWindow || augmentPending || augmentVisible;

        /// <summary>
        /// A first tip waits behind everything above, behind a reveal card that is up, and behind the top banner's line
        /// (zone title, level-up, 대공명), which sits right under it (critique 10 P0-5).
        /// </summary>
        public static bool TipsCovered(bool screen, bool augmentVisible, bool revealUp, bool bannerBusy) => screen || augmentVisible || revealUp || bannerBusy;

        /// <summary>The top banner's line waits behind a screen, the augment deal and a reveal card (critique 10 P0-1).</summary>
        public static bool BannerCovered(bool screen, bool augmentVisible, bool revealUp) => screen || augmentVisible || revealUp;

        /// <summary>
        /// critique 10 P0-5: a new hero's three opening notices come after the zone title has had its moment and the first
        /// monster fell (at 0 s they stood with the title, the tips and the cards as one block). Only the zone title holds them
        /// (critique 11: the early level-ups held them past every capture).
        /// </summary>
        public static bool StarterTipsDue(int kills, bool zoneTitleUp) => kills > 0 && !zoneTitleUp;

        /// <summary>A shown card's time moves on only while it is not covered.</summary>
        public static float Advance(float t, float dt, bool covered) => covered ? t : t + dt;

        /// <summary>
        /// Critique 11 P0-2 (one top-centre slot): a find card that has not come up yet also waits while the banner's line is
        /// on screen; once it is up, the banner waits for it (<see cref="BannerCovered"/>).
        /// </summary>
        public static bool RevealWaits(bool covered, bool bannerShowing) => covered || bannerShowing;

        /// <summary>How long a find card must have been on screen to count as read.</summary>
        public const float RevealRead = 1f;

        /// <summary>
        /// Critique 11 P0-2: a card already read that a window then covers is done — it does not come back with its flash
        /// when the window closes (scene_01 → scene_11 → scene_22 showed the same helmet three times).
        /// </summary>
        public static bool RevealGivesWay(bool covered, float seenFor) => covered && seenFor >= RevealRead;

        /// <summary>
        /// Critique 11 P0-5: the level estimate and the hunt board measure only while the hunt runs — not in the town, the
        /// nightmare run, a window or a frozen capture (the rate decayed toward 0 and the estimate grew to 217 h).
        /// </summary>
        public static bool Hunting(bool frozen, bool inTown, bool inDungeon, bool reading) => !frozen && !inTown && !inDungeon && !reading;
    }
}
