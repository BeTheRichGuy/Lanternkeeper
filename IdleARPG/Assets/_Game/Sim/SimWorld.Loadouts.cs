using System;
using System.Collections.Generic;

namespace Lanternkeeper.Sim
{
    /// <summary>
    /// GDD §7.3 로드아웃 (gap audit P2-32): one setup — skill placement, glyphs, skill tree, worn gear (by item uid). Plain
    /// public fields so the save can hold it as it is.
    /// </summary>
    [Serializable]
    public sealed class Loadout
    {
        /// <summary>False until the number was first used: switching to it then copies the setup in use.</summary>
        public bool Saved;
        public int Preset;
        public bool UseCustomRing;
        /// <summary>Four base skill ids ("" for none) and four glyphs (<see cref="Sigil"/> as int).</summary>
        public List<string> Skills = new List<string>();
        public List<int> Sigils = new List<int>();
        /// <summary>Tree nodes in the order they were taken, and 자동 분배.</summary>
        public List<string> Tree = new List<string>();
        public bool TreeAuto = true;
        /// <summary>Item uid per <see cref="EquipSpot"/> (0 = nothing worn there).</summary>
        public List<int> Gear = new List<int>();
    }

    /// <summary>
    /// GDD §7.3 로드아웃 3개. The setup in use always belongs to <see cref="LoadoutIndex"/>; switching keeps it there and puts
    /// on the other number's in one call (one ring refresh, one stat recompute). Rules:
    /// - Free and with no cooldown (GDD §7.3: placement and glyphs are always free). Not while a boss is fighting: a new
    ///   ring's skills start ready, so switching back and forth there would fire them twice.
    /// - A number never used starts as a copy of the setup in use (nothing changes).
    /// - A piece that is gone (salvaged, sold) or can no longer be worn (요구 레벨 after a rebirth) leaves its spot as it is.
    /// - Not hashed; a run that never switches is the same run.
    /// </summary>
    public sealed partial class SimWorld
    {
        public const int LoadoutCount = 3;
        public readonly Loadout[] Loadouts = { new Loadout(), new Loadout(), new Loadout() };
        public int LoadoutIndex { get; private set; }

        /// <summary>A boss is fighting the hero (the HUD's boss bar is up): loadouts wait.</summary>
        public bool BossFighting
        {
            get
            {
                foreach (var e in _enemies) if (e.Boss && e.Aggro && e.Alive) return true;
                return false;
            }
        }

        /// <summary>Keeps the setup in use under its number and puts on loadout <paramref name="index"/>. False when it is
        /// already in use, out of range, or a boss is fighting.</summary>
        public bool SwitchLoadout(int index)
        {
            if (index < 0 || index >= LoadoutCount || index == LoadoutIndex || BossFighting) return false;
            Loadouts[LoadoutIndex] = CaptureLoadout();
            LoadoutIndex = index;
            if (!Loadouts[index].Saved) { Loadouts[index] = CaptureLoadout(); return true; }
            ApplyLoadout(Loadouts[index]);
            return true;
        }

        /// <summary>A bag piece another (saved) loadout puts on: 일괄 분해 and the altar leave it alone, like a locked one.</summary>
        public bool InOtherLoadout(Item it)
        {
            if (it == null || it.Uid <= 0) return false;
            for (int k = 0; k < LoadoutCount; k++)
                if (k != LoadoutIndex && Loadouts[k].Saved && Loadouts[k].Gear.Contains(it.Uid)) return true;
            return false;
        }

        /// <summary>The setup in use as a loadout.</summary>
        public Loadout CaptureLoadout()
        {
            var h = Hero;
            var l = new Loadout { Saved = true, Preset = h.Preset, UseCustomRing = h.UseCustomRing, TreeAuto = h.TreeAuto };
            for (int i = 0; i < 4; i++) { l.Skills.Add(h.CustomSkills[i] ?? ""); l.Sigils.Add((int)h.CustomSigils[i]); }
            l.Tree.AddRange(h.TreeOrder);
            foreach (var it in h.Gear.Spots) l.Gear.Add(it?.Uid ?? 0);
            return l;
        }

        void ApplyLoadout(Loadout l)
        {
            var h = Hero;
            // Gear: from the bag (the piece worn now takes its place there) or from the other ring spot.
            for (int s = 0; s < h.Gear.Spots.Length && s < l.Gear.Count; s++)
            {
                int uid = l.Gear[s];
                var worn = h.Gear.Spots[s];
                if (uid <= 0 || worn != null && worn.Uid == uid) continue;
                int bi = Bag.Items.FindIndex(i => i.Uid == uid);
                if (bi >= 0)
                {
                    var it = Bag.Items[bi];
                    if (it.Slot != Equipment.SlotOf((EquipSpot)s) || it.ReqLevel > h.IntegratedLevel || !HeroStats.FitsClass(it, h.ClassId)) continue;
                    Bag.Items.RemoveAt(bi);
                    if (worn != null) Bag.Items.Insert(bi, worn);
                    h.Gear.Spots[s] = it;
                    continue;
                }
                int other = Array.FindIndex(h.Gear.Spots, i => i != null && i.Uid == uid);
                if (other >= 0) { h.Gear.Spots[s] = h.Gear.Spots[other]; h.Gear.Spots[other] = worn; }
                // else: gone — the spot keeps what it wears
            }
            // Placement, glyphs, tree.
            h.Preset = Math.Max(0, Math.Min(SkillBook.PresetsFor(h.ClassId).Length - 1, l.Preset));
            h.UseCustomRing = l.UseCustomRing;
            for (int i = 0; i < 4; i++)
            {
                h.CustomSkills[i] = i < l.Skills.Count && !string.IsNullOrEmpty(l.Skills[i]) ? l.Skills[i] : null;
                h.CustomSigils[i] = i < l.Sigils.Count ? (Sigil)l.Sigils[i] : Sigil.None;
            }
            h.TreeAuto = l.TreeAuto;
            h.TreeNodes.Clear();
            h.TreeOrder.Clear();
            var tree = SkillTree.For(h.ClassId);
            foreach (var id in l.Tree) if (tree.Get(id) != null && h.TreeNodes.Add(id)) h.TreeOrder.Add(id);
            _undoPreset = -1; // 직전 배치 되돌리기 belonged to the other loadout
            RefreshRing();    // trims a hand tree to the points, rebuilds the ring, recomputes the stats
            SocketRunes();    // the pieces just put on take what the hoard completes (as 장착 does)
        }

        void WriteLoadouts(SaveData s)
        {
            s.LoadoutIndex = LoadoutIndex;
            for (int k = 0; k < LoadoutCount; k++) s.Loadouts.Add(k == LoadoutIndex ? CaptureLoadout() : Loadouts[k]);
        }

        /// <summary>Old saves (none written): loadout 1 is the setup they load with, 2 and 3 empty.</summary>
        void ReadLoadouts(SaveData s)
        {
            LoadoutIndex = 0;
            if (s.Loadouts == null || s.Loadouts.Count == 0 || s.SkillSet < SkillSetVersion) return; // rebuilt skill sets: only the live one stays
            for (int k = 0; k < LoadoutCount && k < s.Loadouts.Count; k++)
            {
                var l = s.Loadouts[k] ?? new Loadout();
                l.Skills = l.Skills ?? new List<string>();
                l.Sigils = l.Sigils ?? new List<int>();
                l.Tree = l.Tree ?? new List<string>();
                l.Gear = l.Gear ?? new List<int>();
                Loadouts[k] = l;
            }
            LoadoutIndex = Math.Max(0, Math.Min(LoadoutCount - 1, s.LoadoutIndex));
        }
    }
}
