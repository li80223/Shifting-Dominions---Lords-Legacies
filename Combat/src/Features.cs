using System;
using System.Collections.Generic;

namespace OverhaulCombat
{
    /// <summary>
    /// How much of the module is at work. Every battle starts with Everything, and with the older hold. The first F11 brings the newer grappling, a test of its
    /// own (the user, 2026-12-26: "behind a dedicated F11 test level so existing combat testing remains available"); each one after that turns something off.
    /// </summary>
    public enum TestLevel { Off, BlockOnly, NoExtras, NoGrapples, Everything, NewGrappling }

    /// <summary>
    /// Every switch of the module, in one place. The switches stand for things only the game can prove; each one turns itself off after an
    /// error, and the rest goes on.
    /// </summary>
    public static class Features
    {
        public static volatile TestLevel Level = TestLevel.Everything;

        /// <summary>His guard follows the player's hand.</summary>
        public static bool TurnGuard = true;
        /// <summary>Wheel up bashes when the weapon has no stab.</summary>
        public static bool Bash = true;
        /// <summary>The dot in the middle of the screen. Lock-on works without it.</summary>
        public static bool Dot = true;
        /// <summary>The breath and stamina bars on screen.</summary>
        public static bool BreathBar = true;
        /// <summary>The small display on foot. Off: the bars at the bottom, as on horseback. Its size: Display.Size.</summary>
        public static bool StatusDisplay = true;
        public static bool Status => StatusDisplay && BreathBar;
        /// <summary>A man on the ground may get up early, for breath. Needs Damage's word on who lies there.</summary>
        public static bool GetUp = true;
        public static bool EarlyRise => GetUp && Exhaustion;
        /// <summary>Committed attacks.</summary>
        public static bool Commitment = true;
        /// <summary>The quick step.</summary>
        public static bool QuickStep = true;
        /// <summary>Everybody's breath and stamina.</summary>
        public static bool Stamina = true;
        /// <summary>Taking hold of a man.</summary>
        public static bool Grapples = true;
        /// <summary>Pulling a rider off his horse on foot. Needs Damage's IRiderDrag.</summary>
        public static bool RiderDrag = true;
        /// <summary>The newer hold: a contest for control, a takedown and the mount. Without it the older hold is used.</summary>
        public static bool Contests = true;
        /// <summary>The hold's animation, when the module with it is there. Without it the hands below.</summary>
        public static bool HoldClips = true;
        /// <summary>TEMPORARY: the hands on each other's wrists in the newer hold, by the engine's arm control. The hold works without it.</summary>
        public static bool HoldPoses = true;
        /// <summary>The display for the newer hold. The hold works without it.</summary>
        public static bool GrappleHud = true;
        /// <summary>The combat walk.</summary>
        public static bool GuardedPace = true;
        /// <summary>Live arrow sway, ranged breath and stamina, and the spread for Damage.</summary>
        public static bool Archery = true;
        /// <summary>Soldiers sprint when Battle AI asks for it.</summary>
        public static bool SoldierSprint = true;
        /// <summary>Everyone steps forward with a blow that would fall short.</summary>
        public static bool StepsWithBlows = true;

        // ---- From BlockOnly on ----

        /// <summary>Our own block for everyone on foot.</summary>
        public static bool OwnBlock => Choices.Block == BlockBy.Ours && TurnGuard && Level >= TestLevel.BlockOnly;
        /// <summary>No standing guard with a weapon: a short block, in time. For everyone on foot without a shield.</summary>
        public static bool ShortBlocks => OwnBlock && Choices.WeaponBlock == WeaponGuard.Timed;
        /// <summary>Our rules decide whether a guard holds, for everyone.</summary>
        public static bool Blocks => Level >= TestLevel.BlockOnly;
        /// <summary>Moving a guard to another side takes time, by weapon, and on the way it covers nothing. For everyone.</summary>
        public static bool GuardSpeed => Level >= TestLevel.BlockOnly;
        /// <summary>A weapon that is just held up doesn't stop a stab; it has to be swept across in time. For everyone.</summary>
        public static bool Stabs => Level >= TestLevel.BlockOnly;

        // ---- From NoExtras on ----

        /// <summary>The ready stance.</summary>
        public static bool Stance => Choices.Stance && Level >= TestLevel.NoExtras;
        /// <summary>Attacks are committed: a wind-up, then nobody can turn or guard until it is over. Parries and guard changes too. For everyone on foot.</summary>
        public static bool Commit => Commitment && Level >= TestLevel.NoExtras;
        /// <summary>Up close long weapons are drawn back more slowly, and short ones faster. What it does to blocks belongs to ShortBlocks.</summary>
        public static bool Close => Commit;
        /// <summary>The player pays for effort with breath.</summary>
        public static bool Breath => Level >= TestLevel.NoExtras;
        /// <summary>Everyone tires, soldiers too, and has one stamina for the whole battle.</summary>
        public static bool Exhaustion => Stamina && Breath;
        /// <summary>Soldiers' parries follow our timing.</summary>
        public static bool TimedParries => Exhaustion;
        /// <summary>Live arrow sway and ranged breath and stamina, plus the spread for Damage.</summary>
        public static bool Aim => Archery && Breath;

        // ---- From NoGrapples on ----

        /// <summary>The player can sprint.</summary>
        public static bool Sprint => Level >= TestLevel.NoGrapples;
        /// <summary>The player pushes people he runs into.</summary>
        public static bool Push => Level >= TestLevel.NoGrapples;
        /// <summary>Space is a quick step in the stance.</summary>
        public static bool Step => QuickStep && Level >= TestLevel.NoGrapples;
        public static bool Steps => StepsWithBlows && Commit && Level >= TestLevel.NoGrapples;
        public static bool Pace => GuardedPace && Level >= TestLevel.NoGrapples;

        // ---- Everything ----

        /// <summary>The player and soldiers can take hold of an enemy.</summary>
        public static bool Grapple => Grapples && Level >= TestLevel.Everything;
        /// <summary>The player and soldiers can seize a slow or halted rider on foot.</summary>
        public static bool SeizeRider => RiderDrag && Grapple && Exhaustion;

        // ---- Only NewGrappling ----

        /// <summary>The hold is a contest for control. Never at the same time as the older hold.</summary>
        public static bool Contest => Grapple && Contests && Level == TestLevel.NewGrappling;

        /// <summary>From everything to the newer grappling, then down step by step; from the last one back to everything.</summary>
        /// <returns>True when it started over.</returns>
        public static bool Next()
        {
            bool over = Level == TestLevel.Off;
            Level = over ? TestLevel.Everything : Level == TestLevel.Everything ? TestLevel.NewGrappling : Level == TestLevel.NewGrappling ? TestLevel.NoGrapples : Level - 1;
            return over;
        }

        private static readonly List<string> Failed = new List<string>();

        private static readonly Skips Skipped = new Skips();
        private static readonly List<System.Reflection.FieldInfo> Off = new List<System.Reflection.FieldInfo>();

        /// <summary>One of our parts failed over this man. He is left out, and the part goes on for the others.</summary>
        public static void Skip(string part, int man, Exception e)
        {
            if (Skipped.Failed(part, man)) TestLog.Error(new Exception(part + " failed over man " + man + "; he is left out, the others go on", e));
        }

        public static bool LeavesOut(string part, int man) => Skipped.LeavesOut(part, man);

        /// <summary>A failure that concerns nobody but the player, or a whole part: this tick is lost, and only after many of them it stops.</summary>
        /// <returns>True: enough.</returns>
        public static bool Fails(string part, Exception e)
        {
            if (Skipped.Failed(part, -1)) TestLog.Error(new Exception(part + " failed; it is tried again", e));
            return Skipped.GivesUp(part);
        }

        /// <summary>A new battle: whatever stopped after errors in the last one gets another try.</summary>
        public static void Fresh()
        {
            foreach (System.Reflection.FieldInfo field in Off) field.SetValue(null, true);
            Off.Clear();
            Skipped.Clear();
            lock (Failed) Failed.Clear();
        }

        /// <summary>For the log, at the end of a battle.</summary>
        public static string Failures() => Skipped.ToString();

        /// <summary>After too many failures. The ones before cost only the moment they came in.</summary>
        public static void TurnOff(ref bool feature, string name, Exception e)
        {
            if (!feature || !Fails(name, e)) return;
            var on = new List<System.Reflection.FieldInfo>();
            foreach (System.Reflection.FieldInfo field in typeof(Features).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static))
                if (field.FieldType == typeof(bool) && (bool)field.GetValue(null)) on.Add(field);
            feature = false;
            foreach (System.Reflection.FieldInfo field in on) if (!(bool)field.GetValue(null)) Off.Add(field);
            lock (Failed) Failed.Add(name);
            TestLog.Write(e.ToString());
            TestLog.Show(name + " is off for this battle after many errors (see Reports\\combat-test.txt)");
        }

        /// <summary>For the player, in words: what is on, what turned itself off, and what can't work without the Damage module.</summary>
        public static string Describe()
        {
            string line = What();
            lock (Failed) if (Failed.Count > 0) line += ". Off after an error: " + string.Join(", ", Failed);
            string missing = Hooks.DamageIsThere ? "" : Missing();
            return line + (missing == "" ? "" : ". Without the Damage module: " + missing);
        }

        private static string Missing()
        {
            switch (Level)
            {
                case TestLevel.Off: return "";
                case TestLevel.BlockOnly: return "a blow that beats a guard keeps only about a third of its force";
                case TestLevel.NoExtras: return "tired swings are as quick and strong as fresh ones";
                default: return "no sprint, tired swings are as quick and strong as fresh ones, and nobody is knocked down, only staggered";
            }
        }

        private static string What()
        {
            switch (Level)
            {
                case TestLevel.Off: return "OFF, the game's own combat";
                case TestLevel.BlockOnly: return "ONLY THE BLOCK: press right mouse as the blow comes, the mouse picks the side (hold it with a shield); no stance, no stamina";
                case TestLevel.NoExtras: return "NO MOVEMENT EXTRAS: block, stance, committed attacks, stamina and timed parries; no sprint, step, push, combat walk or grapples";
                case TestLevel.NoGrapples: return "NO GRAPPLES, everything else is on";
                case TestLevel.NewGrappling: return Contests ? "NEW GRAPPLING (a test): C, then the mouse follows him and WASD pulls away; everything else is on" : "THE NEW GRAPPLING FAILED, the usual hold is used; everything else is on";
                default: return "EVERYTHING IS ON, with the usual hold";
            }
        }
    }

    /// <summary>
    /// What other modules offer us. Empty unless OverhaulCombat.Bridge.dll fills them, so this library never needs the contracts.
    /// </summary>
    public static class Hooks
    {
        /// <summary>Agent index: 1 = unhurt, 0 = can't fight. Safe on any thread.</summary>
        public static Func<int, float> Fitness;
        /// <summary>Victim, pusher, seconds, thrown and not pushed: makes him fall. False when he can't. A newer Damage decides the seconds itself. Main thread only.</summary>
        public static Func<int, int, float, bool, bool> KnockDown;
        /// <summary>More about a man on the ground, from a newer Damage. Null, or null from it: only IsDown is known.</summary>
        public static Func<int, GroundState?> Fallen;
        /// <summary>He gets up now. False when he can't. Main thread only.</summary>
        public static Func<int, bool> Rise;
        /// <summary>He lies on the ground, as Damage tells. Without Damage nobody does. Main thread.</summary>
        public static Func<int, bool> IsDown = _ => false;

        /// <summary>Victim, attacker, a swing and no stab: a blow in a hold that got through. False when nothing happened. Main thread only.</summary>
        public static Func<int, int, bool, bool> HoldBlow;

        /// <summary>Attacker, rider, seconds, strength (0 to 2): drags a rider down via Damage's IRiderDrag, or null without it. Main thread only.</summary>
        public static Func<int, int, float, float, DragAnswer?> DragRider;
        /// <summary>Attacker, rider, strength (0 to 2): asks Damage's IRiderDrag whether dragging is possible without pulling, or null without it. Main thread only.</summary>
        public static Func<int, int, float, DragAnswer?> AskRiderDrag;
        /// <summary>Attacker, victim: about how many clean hits Damage says he needs (PositiveInfinity when he has no weapon), or null without IHitsNeeded. Main thread only.</summary>
        public static Func<int, int, float?> HitsNeeded;

        /// <summary>
        /// Attacker, victim: what Damage says about the blow that has just landed. Null: it says nothing. Only inside the engine's report of that
        /// same blow; a tick later it is gone. The one place where the coming answer goes in.
        /// </summary>
        public static Func<int, int, Landing?> LastBlow;

        /// <summary>The Damage module is on and connected.</summary>
        public static Func<bool> Damage;

        /// <summary>Agent index, item id, usage index, weapon skill: what Gear says about this man with this bow, or null.</summary>
        public static Func<int, string, int, float, BowFeel?> BowDraw;

        /// <summary>Item id, usage index: whether Gear says this crossbow is spanned by lever or windlass, or null without Gear.</summary>
        public static Func<string, int, bool?> HeavyCrossbow;

        public static bool DamageIsThere => Damage?.Invoke() ?? false;

        /// <summary>From Skills: what a man's branches and knacks change about his wind-up (true) or recovery, for a stab (true) or a swing. A share: -0.1 is a tenth less. Any thread.</summary>
        public static Func<int, bool, bool, float> SkillShare;
        /// <summary>Tells Skills once that we apply those two, when every module is there.</summary>
        public static Action ClaimSkills;
        /// <summary>1 without Skills. Never below a quarter, whatever it says.</summary>
        public static float SkillTimes(int agent, bool windUp, bool stab) { float share = SkillShare?.Invoke(agent, windUp, stab) ?? 0f; return float.IsNaN(share) ? 1f : Math.Max(0.25f, Math.Min(2f, 1f + share)); }

        public static float FitnessOf(int agent) => Fitness?.Invoke(agent) ?? 1f;
    }
}
