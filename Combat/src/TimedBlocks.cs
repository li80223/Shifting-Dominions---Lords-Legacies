using TaleWorlds.MountAndBlade;

namespace OverhaulCombat
{
    /// <summary>
    /// The short blocks of everyone on foot who has a weapon and no shield, the player's and soldiers' alike. The rules are in Rules/ShortBlock.cs.
    /// Safe on any thread, except Press.
    /// </summary>
    public static class TimedBlocks
    {
        /// <summary>He has no standing guard: he blocks in time or not at all.</summary>
        public static bool For(Agent man) => Features.ShortBlocks && man.MountAgent == null && !Fighter.HasShield(man) && Fighter.HasMeleeInHand(man) && (!man.IsMainAgent || PlayerControls.ByHand);

        /// <summary>His block, or the moment after it. Null: none.</summary>
        public static ShortBlock Of(Agent man, float now) => Men.TryGetBlocks(man.Index, out BlockRow row) ? row.At(now) : null;

        /// <summary>He begins a block and pays for it. False: he can't yet.</summary>
        public static bool Press(Agent man, Side side, float now)
        {
            float skill = Fighter.SkillOf(man, Fighter.WeaponOf(man)), tired = man.IsMainAgent ? Exertion.Tired : Men.TiredOf(man);
            float quick = Hooks.FitnessOf(man.Index) * (man.IsMainAgent ? Exertion.GuardSpeedFactor : Exhaustion.GuardSpeed(tired));
            if (!Men.BlocksOf(man).Press(side, Fighter.GuardOf(man), skill, quick, tired, now, out float cost)) return false;
            if (man.IsMainAgent) Exertion.Spend(cost, now); else Men.Spend(man, cost, now);
            return true;
        }

        public static void GiveUp(Agent man, float now) { if (Men.TryGetBlocks(man.Index, out BlockRow row)) row.GiveUp(now); }

        /// <summary>He is struck or held.</summary>
        public static void Stop(Agent man) { if (Men.TryGetBlocks(man.Index, out BlockRow row)) row.Stop(); }

        /// <summary>Middle to middle, to the man he fights; far away when there is none.</summary>
        public static float GapOf(Agent man)
        {
            Agent enemy = man.IsMainAgent ? PlayerControls.Facing : man.GetTargetAgent();
            return enemy == null || !enemy.IsActive() ? float.MaxValue : (enemy.Position - man.Position).Length;
        }

        /// <summary>Up close long weapons take longer to draw back, short ones and stabs less.</summary>
        public static float Draw(Agent man, bool stab) => Features.Close ? CloseQuarters.Draw(Fighter.Describe(man.WieldedWeapon, Fighter.WeaponOf(man)), stab, GapOf(man)) : 1f;

        public static float Recovery(Agent man, bool stab) => Features.Close ? CloseQuarters.Recovery(Fighter.Describe(man.WieldedWeapon, Fighter.WeaponOf(man)), stab, GapOf(man)) : 1f;

        /// <summary>For the test log: how the block stood when a blow came.</summary>
        public static string Timing(ShortBlock b, float now) =>
            b == null ? "no block" : now < b.Up ? "block " + (b.Up - now).ToString("0.00") + " s too late" : now > b.Ends ? "block " + (now - b.Ends).ToString("0.00") + " s too early"
            : "block " + b.Side + ", up for " + (now - b.Up).ToString("0.00") + " of " + (b.Ends - b.Up).ToString("0.00") + " s";
    }
}
