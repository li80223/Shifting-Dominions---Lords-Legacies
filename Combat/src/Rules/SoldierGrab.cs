using System;
using System.Collections.Generic;

namespace OverhaulCombat
{
    /// <summary>What a soldier sees when he might take hold of an enemy.</summary>
    public struct GrabMoment
    {
        /// <summary>The enemy has just opened himself: he can't guard or strike until the hands close.</summary>
        public bool EnemyOpen;
        /// <summary>0 to 1.</summary>
        public float EnemyTired, OwnTired;
        /// <summary>1 unhurt.</summary>
        public float OwnFitness;
        public bool SecondEnemy, TightLine, Mounted;
        public bool ShortBlade, HeavyArmour;
        public float ThrowChance;
        /// <summary>How many of his own last blows on this man armour stopped, in a row.</summary>
        public int Stops;
        /// <summary>A hammer, a heavy axe, anything in two hands: it needs a hold less than a sword or a dagger does.</summary>
        public bool HeavyWeapon;
        /// <summary>The enemy is drawing back or striking.</summary>
        public bool EnemyStrikes;
        /// <summary>A throw would leave him without the breath for a blow after it, and no friend stands near enough to strike instead.</summary>
        public bool SpentByThrow;
    }

    /// <summary>A soldier's own, cautious idea of grappling, until Battle AI decides it for him.</summary>
    public static class SoldierGrab
    {
        /// <summary>Only when it is safe, and only when a hold would gain him something.</summary>
        public static bool Wants(in GrabMoment m) =>
            m.OwnTired < Tuning.GrabTired && m.OwnFitness >= Tuning.GrabFitness && !m.SecondEnemy && !m.TightLine && !m.Mounted
            && ((m.EnemyOpen || m.EnemyTired >= Tuning.GrabTired) && (m.ShortBlade || m.HeavyArmour || m.ThrowChance >= Tuning.GrabThrow)
                || GivesUpBlows(m) && !m.EnemyStrikes);

        /// <summary>His blows don't get through this man's armour, so he wants to bring him down instead. Needs Damage, which says what armour stopped.</summary>
        public static bool GivesUpBlows(in GrabMoment m) => Choices.StopsToGrab > 0 && m.Stops >= (m.HeavyWeapon ? Choices.StopsToGrabHeavy : Choices.StopsToGrab);

        /// <param name="breath">0 to 100.</param>
        public static bool Spends(float breath, float blow, float bringingDown) => breath < bringingDown + blow;

        /// <summary>The same for a wish of Battle AI's.</summary>
        public static HoldAct Allowed(HoldAct wish, bool spentByThrow) => wish == HoldAct.Throw && Choices.KeepsABlow && spentByThrow ? HoldAct.Push : wish;

        /// <summary>What counts as heavy here.</summary>
        public static bool Heavy(in Weapon weapon) => weapon.TwoHanded || weapon.Balance >= Tuning.GrabHeavyHead && weapon.WeightKg >= Tuning.GrabHeavyKg;

        /// <summary>In the hold: out of it when it gets dangerous, a throw when the odds are good, a short blade when he has one, else he pushes.</summary>
        public static HoldAct Act(bool seizer, in GrabMoment m)
        {
            if (m.SecondEnemy || m.OwnTired >= Tuning.GrabTired) return seizer ? HoldAct.LetGo : HoldAct.Push;
            if (!(Choices.KeepsABlow && m.SpentByThrow) && m.ThrowChance >= (GivesUpBlows(m) ? Choices.StoppedThrows : Tuning.GrabThrow)) return HoldAct.Throw;
            return m.ShortBlade ? HoldAct.Blow : HoldAct.Push;
        }
    }

    /// <summary>Blows in a row that armour stopped, for each man against the one he strikes at. A wound, another enemy or a long pause starts it again.</summary>
    public sealed class StoppedBlows
    {
        private struct Row { public int Victim, Count; public float At; }
        private readonly Dictionary<int, Row> _rows = new Dictionary<int, Row>();

        public void Clear() => _rows.Clear();
        public void Forget(int agent) => _rows.Remove(agent);

        public void Landed(int attacker, int victim, bool stopped, float now)
        {
            if (!stopped) { _rows.Remove(attacker); return; }
            _rows[attacker] = new Row { Victim = victim, Count = Of(attacker, victim, now) + 1, At = now };
        }

        public int Of(int attacker, int victim, float now) =>
            _rows.TryGetValue(attacker, out Row row) && row.Victim == victim && now >= row.At && now - row.At <= Tuning.StopsRemembered ? row.Count : 0;
    }

    /// <summary>
    /// Who may be grabbed again, and by whom, so that one man against many has a chance. For soldiers; the player isn't limited as the one
    /// who grabs. The short pause after any grapple (Tuning.GrabAgain) counts for him too.
    /// </summary>
    public sealed class GrabRests
    {
        private readonly Dictionary<int, float> _over = new Dictionary<int, float>(), _grabbed = new Dictionary<int, float>(), _failed = new Dictionary<int, float>();

        public void Clear() { _over.Clear(); _grabbed.Clear(); _failed.Clear(); }

        public void Forget(int agent) { _over.Remove(agent); _grabbed.Remove(agent); _failed.Remove(agent); }

        /// <param name="held">The hold really began. A try that was parried, countered or missed failed.</param>
        public void Over(int seizer, int victim, bool held, float now)
        {
            _over[seizer] = _over[victim] = _grabbed[victim] = now;
            if (!held) _failed[seizer] = now;
        }

        /// <summary>Seconds since either of them came out of a grapple.</summary>
        public float Since(int seizer, int victim, float now) => System.Math.Min(Since(_over, seizer, now), Since(_over, victim, now));

        /// <param name="givesUp">His blows don't get through: he tries again sooner.</param>
        public bool SoldierMay(int soldier, int victim, float now, bool givesUp = false) =>
            Since(_grabbed, victim, now) >= Choices.GrabRest && Since(_failed, soldier, now) >= (givesUp ? Math.Min(Choices.StoppedRest, Choices.GrabRestOwn) : Choices.GrabRestOwn);

        private static float Since(Dictionary<int, float> times, int agent, float now) => times.TryGetValue(agent, out float then) ? now - then : float.PositiveInfinity;
    }
}
