using System;

namespace Lanternkeeper.Sim
{
    /// <summary>GDD §5.2 태세: how boldly the hero fights. S cycles it.</summary>
    public enum Stance { Balanced, Charge, Careful }

    public sealed partial class SimWorld
    {
        public Stance Stance = Stance.Balanced;
        bool _resting;

        /// <summary>
        /// 11-24 P2-28 (재기획 §8): a stance changes only how the hero behaves between packs, never damage dealt or taken
        /// (돌격 was ±12%, 신중 −8% / −12%); the charge stance is called 돌격 everywhere.
        /// </summary>
        public static string StanceName(Stance s) => s == Stance.Charge ? "돌격" : s == Stance.Careful ? "신중" : "균형";

        /// <summary>
        /// Between packs, a hero low on life waits to recover (out-of-combat regen is 5%/s) before the next room:
        /// 균형 below 35% until 75%, 신중 below 70% until 95%, 돌격 never.
        /// </summary>
        bool RestBetweenPacks()
        {
            if (Stance == Stance.Charge) { _resting = false; return false; }
            float hp = Hero.Stats.Hp / Hero.Stats.MaxHp;
            float low = Stance == Stance.Careful ? 0.7f : 0.35f, high = Stance == Stance.Careful ? 0.95f : 0.75f;
            if (!_resting && hp < low) _resting = true;
            else if (_resting && hp >= high) _resting = false;
            return _resting;
        }

        public bool Resting => _resting;
    }
}
