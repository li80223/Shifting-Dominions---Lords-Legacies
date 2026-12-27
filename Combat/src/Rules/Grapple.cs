using System;

namespace OverhaulCombat
{
    /// <summary>What the rules need to know about a man who takes hold of another, or is held.</summary>
    public readonly struct Wrestler
    {
        /// <summary>Body, armour and weapons. This is the only way armour counts: it makes him hard to throw.</summary>
        public readonly float MassKg;
        public readonly float Athletics;
        /// <summary>With the weapon in his hand.</summary>
        public readonly float Skill;
        /// <summary>1 unhurt, 0 unable to fight.</summary>
        public readonly float Fitness;
        /// <summary>A hero's attribute, 0 to 10. Below 0: he has none, like every ordinary soldier.</summary>
        public readonly float Vigor;
        /// <summary>A length of 0 = bare hands.</summary>
        public readonly Weapon Weapon;
        public readonly bool CanStab;
        /// <summary>His breath is only kept in a hold, and starts lower for his wounds: see HeldSoldier.StartingBreath.</summary>
        public readonly bool Soldier;

        public Wrestler(float massKg, float athletics, float skill, in Weapon weapon, bool canStab = true, float fitness = 1f, float vigor = -1f, bool soldier = false)
        {
            MassKg = massKg; Athletics = athletics; Skill = skill; Weapon = weapon; CanStab = canStab; Fitness = fitness; Vigor = vigor; Soldier = soldier;
        }

        public bool Armed => Weapon.LengthM > 0f;
    }

    /// <summary>Why a man can't reach for an enemy now.</summary>
    public enum NoGrab { None, NobodyThere, TooFar, NotInFront, WrongWeapon, NotOnFoot, Busy, Winded, Taken, TooSoon }

    /// <summary>The state of two men when one of them wants to seize the other.</summary>
    public struct GrabChance
    {
        /// <summary>Metres from middle to middle.</summary>
        public float Gap;
        /// <summary>Cosine of the angle between the way he faces and the way to the enemy.</summary>
        public float Facing;
        /// <summary>A melee weapon in his hand, or nothing.</summary>
        public bool HandsFit;
        /// <summary>Both stand on firm ground: no horse, water or ladder.</summary>
        public bool OnFoot;
        /// <summary>He attacks, recovers, steps, staggers, or stands open after a missed parry.</summary>
        public bool Busy;
        public bool Winded;
        /// <summary>One of the two is in a grapple already.</summary>
        public bool Taken;
        /// <summary>Seconds since either of them came out of a grapple.</summary>
        public float SinceLast;
        /// <summary>He may close the last metre with a lunge.</summary>
        public bool Lunges;
    }

    /// <summary>Strength against strength. No game types, no dice of its own.</summary>
    public static class Wrestling
    {
        public static NoGrab CanReach(in GrabChance c)
        {
            if (!c.OnFoot) return NoGrab.NotOnFoot;
            if (!c.HandsFit) return NoGrab.WrongWeapon;
            if (c.Busy) return NoGrab.Busy;
            if (c.Winded && Choices.HoldEndsWhenEmpty) return NoGrab.Winded;
            if (c.Taken) return NoGrab.Taken;
            if (c.SinceLast < Tuning.GrabAgain) return NoGrab.TooSoon;
            return Grabs.Reach(c.Gap, c.Facing, c.Lunges);
        }

        /// <summary>As the hands close. A guard or a shield doesn't matter here; being beside him or too far away does.</summary>
        public static bool InReach(float gap, float facing) => gap <= Tuning.GrabReach && facing >= Tuning.GrabFacing;

        /// <summary>How hard he pushes, pulls and throws. Out of breath he still has half of it.</summary>
        public static float Strength(in Wrestler man, float breath) =>
            Body(man) * Vigour(man.Vigor) * (Tuning.StrengthWinded + (1f - Tuning.StrengthWinded) * Blocking.Clamp01(breath));

        /// <summary>How firmly he stands. Breath counts for more here, so an enemy can be worn down before he is thrown.</summary>
        public static float Stand(in Wrestler man, float breath) =>
            Body(man) * Tuning.StandAdvantage * (Tuning.StandWinded + (1f - Tuning.StandWinded) * Blocking.Clamp01(breath));

        /// <param name="breath">0 = empty, 1 = full, before the throw is paid for.</param>
        public static float ThrowChance(in Wrestler thrower, float breath, in Wrestler victim, float victimBreath)
        {
            float stand = Stand(victim, victimBreath);
            if (!(stand > 0f)) return Tuning.ThrowMost;
            float chance = 0.5f + Tuning.ThrowSlope * (Strength(thrower, breath) / stand - 1f);
            return Math.Max(Tuning.ThrowLeast, Math.Min(Tuning.ThrowMost, chance));
        }

        /// <summary>
        /// How the two move along the line from the first to the second man, m/s: above 0 the second gives way. Each pushes (1),
        /// pulls (-1) or does neither (0). When both work against each other, the difference decides.
        /// </summary>
        public static float Drift(float strength, int push, float otherStrength, int otherPush)
        {
            float both = strength + otherStrength;
            if (!(both > 0f)) return 0f;
            float speed = Tuning.HoldPace * 2f * (strength * push - otherStrength * otherPush) / both;
            return Math.Max(-Tuning.HoldPaceMost, Math.Min(Tuning.HoldPaceMost, speed));
        }

        /// <summary>After the hands closed, how long the other man can still slip out.</summary>
        public static float CounterWindow(float skill) => Tuning.CounterWindow + Tuning.CounterWindowSkill * Blocking.Clamp01(skill / 300f);

        /// <summary>How long before a blow in a hold lands a click still turns it.</summary>
        public static float ParryWindow(float skill) => Tuning.HoldParryWindow + Tuning.HoldParryWindowSkill * Blocking.Clamp01(skill / 300f);

        /// <summary>
        /// How likely the weapon is wrenched out of his hand once it was caught: never a dagger, more the longer it is. A second
        /// hand on it helps, and so does strength. The scale is ours; the user only said that longer ones go more easily.
        /// </summary>
        public static float DisarmChance(in Wrestler armed, float breath, in Wrestler other, float otherBreath)
        {
            if (!armed.Armed || Choices.Disarm == DisarmBy.Never) return 0f;
            float tooLong = Blocking.Clamp01((armed.Weapon.LengthM - Tuning.HoldShortBlade) / (Tuning.DisarmFullLength - Tuning.HoldShortBlade));
            float own = Strength(armed, breath), his = Strength(other, otherBreath);
            float force = own > 0f ? Math.Min(Tuning.DisarmForceMost, his / own) : Tuning.DisarmForceMost;
            return Blocking.Clamp01(Tuning.DisarmMost * tooLong * force * (armed.Weapon.TwoHanded ? Tuning.DisarmTwoHanded : 1f));
        }

        private static float Body(in Wrestler man) =>
            Math.Max(0f, man.MassKg) * (0.7f + 0.6f * Blocking.Clamp01(man.Athletics / 300f))
            * (man.Soldier && Choices.Wounds == SoldierWounds.Breath ? 1f : Blocking.Clamp01(man.Fitness));

        private static float Vigour(float vigor) => vigor < 0f ? 1f : 1f + Tuning.VigorStrength * (Math.Min(10f, vigor) - 5f) / 5f;
    }

    /// <summary>
    /// A blow with the weapon in hand while two men hold each other, towards the face. One rule for all weapons; the dagger is
    /// quick because it is short. What it does to him is Damage's business, and at this distance a long weapon does little.
    /// </summary>
    public readonly struct HoldBlow
    {
        /// <summary>Seconds from the start to the hit, and to the start of the next one.</summary>
        public readonly float Lands, Again;
        public readonly float Breath;
        public readonly bool Thrust;

        private HoldBlow(float again, float breath, bool thrust) { Again = again; Lands = again * Tuning.HoldBlowLands; Breath = breath; Thrust = thrust; }

        public static HoldBlow Of(in Wrestler man)
        {
            if (!man.Armed) return new HoldBlow(Tuning.HoldPunch, Tuning.HoldPunchCost, false);
            float tooLong = Math.Max(0f, man.Weapon.LengthM - Tuning.HoldShortBlade);
            float time = AttackSpeed.WindUp(man.Weapon, man.CanStab, Tuning.HoldBlowSkill) + AttackSpeed.Recovery(man.Weapon, man.CanStab);
            return new HoldBlow(Math.Max(Tuning.HoldBlowQuickest, time * (1f + Tuning.HoldCramped * tooLong)),
                Tuning.HoldBlowCost + Tuning.HoldBlowCostPerMetre * tooLong, man.CanStab);
        }
    }

    /// <summary>What a man does in a hold.</summary>
    public enum HoldAct
    {
        None,
        /// <summary>Forward: gives him ground, and pushes him off when kept up.</summary>
        Push,
        /// <summary>Back: drags him along.</summary>
        Pull,
        Throw, Blow,
        /// <summary>Only for the one who took hold.</summary>
        LetGo
    }

    public enum GrapplePhase { Reach, Counter, Hold, Over }

    public enum GrappleEnd
    {
        None,
        /// <summary>The hands closed on nothing.</summary>
        Missed,
        /// <summary>A timed parry turned the hands aside.</summary>
        GrabParried,
        Countered, LetGo, PushedOff, Thrown, ThrowFailed, TimeUp, OutOfBreath,
        /// <summary>A third man hit one of them.</summary>
        Struck,
        /// <summary>Two blows in a row were parried.</summary>
        BlowsParried,
        PulledApart,
        /// <summary>A wall, a drop, or another man in the way.</summary>
        NoRoom,
        /// <summary>One of them fell, died, mounted or left.</summary>
        Gone
    }

    /// <summary>What becomes of a man when a grapple is over.</summary>
    public enum After { Free, Stagger, KnockDown, Open }

    public enum BlowResult { None, Lands, Parried }

    /// <summary>One man's part in one tick.</summary>
    public struct GrappleInput
    {
        /// <summary>Held keys: a push and a blow go on for as long as they are asked for.</summary>
        public HoldAct Act;
        /// <summary>The grapple key was pressed this tick, to slip out of a hold that is just closing.</summary>
        public bool Counter;
        /// <summary>Right click this tick. Turns a blow, or the hands that reach for him.</summary>
        public bool Parry;
        /// <summary>Where a swing he starts now comes from, as he sees it: left, right or up. A stab has no side.</summary>
        public Side BlowSide;
        /// <summary>The side he put his guard on. None: he chose none.</summary>
        public Side GuardSide;
        /// <summary>His guard doesn't turn by itself, so a parry only works on the side he chose.</summary>
        public bool GuardByHand;
        /// <summary>He is attacking, recovering or stepping, so he can't counter.</summary>
        public bool Busy;
        /// <summary>A third man's hit hurt him.</summary>
        public bool Struck;
        /// <summary>He fell, died, mounted or left.</summary>
        public bool Gone;
        /// <summary>0 to 1, new for each tick; settles his throw, and whether he loses his weapon.</summary>
        public float Roll;
    }

    public struct GrappleOutput
    {
        public GrapplePhase Phase;
        public GrappleEnd End;
        /// <summary>Only when it ended.</summary>
        public After Seizer, Held;
        /// <summary>How far the pair moves in this tick, in metres from the seizer towards the held man.</summary>
        public float Along;
        /// <summary>What became of a blow that was due in this tick, by the one who struck it.</summary>
        public BlowResult SeizerBlow, HeldBlow;
        /// <summary>His weapon was wrenched from his hand.</summary>
        public bool SeizerDisarmed, HeldDisarmed;
    }

    /// <summary>
    /// One man takes hold of another: reach, a moment to slip out, the hold, the end. The game side makes one of these when
    /// <see cref="Wrestling.CanReach"/> allows it, steps it once per tick, and carries out what it says.
    /// </summary>
    public sealed class Grapple
    {
        private sealed class Part
        {
            public Wrestler Man;
            public Breath Breath;
            /// <summary>The strength of the blow on its way, by the breath he had before it.</summary>
            public float Force = 1f;
            public HoldBlow Blow;
            /// <summary>Winded before anyone touched him; that alone doesn't end the hold.</summary>
            public bool CameWinded;
            public float PushedFor;
            public float BlowStart = float.NegativeInfinity;
            public bool BlowOnItsWay;
            public float ThrowEnds = float.NaN, ThrowChance;
            public float ParryPressed = float.NegativeInfinity;
            public bool ParryCounts;
            public int ParriesInARow;
            public Side From, Guard;
            public bool ByHand;

            /// <summary>His guard is where this swing comes from. Against a stab only the moment counts.</summary>
            public bool Meets(Part by) => by.Blow.Thrust || by.From == Side.None || (Guard == Side.None ? !ByHand : Guard == GuardTurn.Against(by.From));

            public bool Throwing => !float.IsNaN(ThrowEnds);
            public float Share => Breath.Left / Tuning.BreathFull;
            /// <summary>How exhausted he is, 0 to 1.</summary>
            public float Weak => Breath.Tired;
            /// <summary>His last blow takes this many times as long, because he was exhausted when he began it.</summary>
            public float Slow = 1f;
            public float Lands => BlowStart + Blow.Lands * Slow;
        }

        private readonly Part _seizer, _held;
        private readonly float _closes;
        private float _since, _counterPressed = float.NaN, _parryPressed = float.NaN;
        private int _counterPresses;

        public GrapplePhase Phase { get; private set; } = GrapplePhase.Reach;
        public GrappleEnd End { get; private set; }

        public Grapple(in Wrestler seizer, Breath seizerBreath, in Wrestler held, Breath heldBreath, float now, float lunge = 0f)
        {
            _seizer = Make(seizer, seizerBreath);
            _held = Make(held, heldBreath);
            _since = now;
            _closes = now + Grabs.Seconds(lunge);
            if (lunge > 0f) _seizer.Breath.Spend(Tuning.GrabLungeCost * lunge, now);
        }

        private static Part Make(in Wrestler man, Breath breath) =>
            new Part { Man = man, Breath = breath ?? throw new ArgumentNullException(nameof(breath)), Blow = HoldBlow.Of(man) };

        /// <summary>When the hands close, and from when the held man can slip out.</summary>
        public float Closes => _closes;

        public Breath BreathOf(bool seizer) => (seizer ? _seizer : _held).Breath;

        /// <summary>The strength of his last blow, by the breath he had before it.</summary>
        public float ForceOf(bool seizer) => (seizer ? _seizer : _held).Force;

        /// <summary>When this man's blow lands; NaN when none is on its way. For soldiers who parry, and for a sign on screen.</summary>
        public float LandsAt(bool seizer)
        {
            Part side = seizer ? _seizer : _held;
            return side.BlowOnItsWay ? side.Lands : float.NaN;
        }

        /// <summary>The hands have closed and it isn't over: from now on the two are a pair, also while he can still slip out.</summary>
        public bool Closed => Phase == GrapplePhase.Counter || Phase == GrapplePhase.Hold;

        /// <summary>Where his blow comes from, as he sees it; None for a stab.</summary>
        public Side BlowFrom(bool seizer) { Part part = seizer ? _seizer : _held; return part.Blow.Thrust ? Side.None : part.From; }

        /// <summary>A blow of his is on its way: from its start until it lands, not between two blows.</summary>
        public bool Striking(bool seizer) => Closed && !float.IsNaN(LandsAt(seizer));

        /// <summary>The chance of a throw started now.</summary>
        public float ThrowChance(bool seizer)
        {
            Part side = seizer ? _seizer : _held, other = seizer ? _held : _seizer;
            return Wrestling.ThrowChance(side.Man, side.Share, other.Man, other.Share);
        }

        /// <param name="gap">Metres from middle to middle.</param>
        /// <param name="facing">Cosine between the way the seizer faces and the way to the other man. Only the reach asks for it.</param>
        /// <param name="noRoom">A wall or a drop where they are going.</param>
        public GrappleOutput Step(in GrappleInput seizer, in GrappleInput held, float gap, float facing, bool noRoom, float now, float dt)
        {
            var o = new GrappleOutput();
            if (Phase != GrapplePhase.Over)
            {
                _seizer.Breath.Contact(now);
                _held.Breath.Contact(now);
                if (seizer.Gone || held.Gone) Finish(ref o, GrappleEnd.Gone, After.Free, After.Free);
                // A blow during the reach is penalty enough by itself; in a hold the one who was hit staggers.
                else if (seizer.Struck && Phase == GrapplePhase.Reach) Finish(ref o, GrappleEnd.Struck, After.Free, After.Free);
                else if (Phase != GrapplePhase.Reach && (seizer.Struck || held.Struck))
                    Finish(ref o, GrappleEnd.Struck, seizer.Struck ? After.Stagger : After.Free, held.Struck ? After.Stagger : After.Free);
                else if (Phase == GrapplePhase.Reach) Reaching(ref o, held, gap, facing, now);
                else if (Phase == GrapplePhase.Counter) Countering(ref o, held, now);
                else Holding(ref o, seizer, held, gap, noRoom, now, dt);
            }
            o.Phase = Phase;
            o.End = End;
            return o;
        }

        private void Reaching(ref GrappleOutput o, in GrappleInput held, float gap, float facing, float now)
        {
            // A press just before the hands close still counts; only the first press does, so tapping the key doesn't help.
            Press(held, now);
            // Here too only the first click counts.
            if (held.Parry && !held.Busy && float.IsNaN(_parryPressed)) _parryPressed = now;
            if (now < Closes) return;
            if (!Wrestling.InReach(gap, facing))
            {
                _seizer.Breath.Spend(Tuning.GrabMissCost, now);
                Finish(ref o, GrappleEnd.Missed, After.Open, After.Free);
                return;
            }
            if (Choices.ParryStopsGrab && now - _parryPressed <= Parry.Window(_held.Man.Skill) * Exhaustion.Timing(_held.Weak))
            {
                _seizer.Breath.Spend(Tuning.GrabMissCost, now);
                _held.Breath.Met(Defence.Parried, 0f, now);
                Finish(ref o, GrappleEnd.GrabParried, After.Open, After.Free);
                return;
            }
            Phase = GrapplePhase.Counter;
            _since = now;
            if (_counterPressed >= now - Tuning.CounterEarly) Finish(ref o, GrappleEnd.Countered, After.Stagger, After.Free);
        }

        private void Countering(ref GrappleOutput o, in GrappleInput held, float now)
        {
            if (now - _since > Wrestling.CounterWindow(_held.Man.Skill) * Exhaustion.Timing(_held.Weak))
            {
                Phase = GrapplePhase.Hold;
                _since = now;
                _seizer.CameWinded = _seizer.Breath.Winded;
                _held.CameWinded = _held.Breath.Winded;
                return;
            }
            if (Press(held, now)) Finish(ref o, GrappleEnd.Countered, After.Stagger, After.Free);
        }

        private bool Press(in GrappleInput held, float now)
        {
            if (!held.Counter) return false;
            _counterPresses++;
            if (held.Busy || _counterPresses > 1) return false;
            _counterPressed = now;
            return true;
        }

        private void Holding(ref GrappleOutput o, in GrappleInput seizer, in GrappleInput held, float gap, bool noRoom, float now, float dt)
        {
            _seizer.Guard = seizer.GuardSide; _seizer.ByHand = seizer.GuardByHand;
            _held.Guard = held.GuardSide; _held.ByHand = held.GuardByHand;
            Parrying(_seizer, seizer, now);
            Parrying(_held, held, now);

            // Blows first: one that is due still lands when the hold ends in the same tick.
            o.SeizerBlow = Landing(_seizer, _held, now);
            o.HeldBlow = Landing(_held, _seizer, now);
            if (Caught(_seizer, _held, seizer, o.SeizerBlow, out o.SeizerDisarmed)) { Finish(ref o, GrappleEnd.BlowsParried, After.Stagger, After.Free); return; }
            if (Caught(_held, _seizer, held, o.HeldBlow, out o.HeldDisarmed)) { Finish(ref o, GrappleEnd.BlowsParried, After.Free, After.Stagger); return; }

            if (Thrown(ref o, _seizer, seizer, now, true) || Thrown(ref o, _held, held, now, false)) return;

            if (gap > Tuning.HoldApart) { Finish(ref o, GrappleEnd.PulledApart, After.Stagger, After.Stagger); return; }
            if (noRoom) { Finish(ref o, GrappleEnd.NoRoom, After.Stagger, After.Stagger); return; }
            if (seizer.Act == HoldAct.LetGo && !_seizer.Throwing) { Finish(ref o, GrappleEnd.LetGo, After.Free, After.Free); return; }
            bool pending = _seizer.Throwing || _held.Throwing || _seizer.BlowOnItsWay || _held.BlowOnItsWay;
            if (!pending)
            {
                if (now - _since >= Tuning.HoldMost) { Finish(ref o, GrappleEnd.TimeUp, After.Stagger, After.Stagger); return; }
                if (Choices.HoldEndsWhenEmpty && (RanOut(_seizer) | RanOut(_held))) { Finish(ref o, GrappleEnd.OutOfBreath, After.Stagger, After.Stagger); return; }
            }

            // Nobody starts anything new once the time is up; what is on its way is still settled.
            bool late = now - _since >= Tuning.HoldMost;
            int mine = late ? 0 : Acting(_seizer, _held, seizer, now, dt), his = late ? 0 : Acting(_held, _seizer, held, now, dt);
            float strength = Wrestling.Strength(_seizer.Man, _seizer.Share), other = Wrestling.Strength(_held.Man, _held.Share);
            float speed = Wrestling.Drift(strength, mine, other, his);
            o.Along = speed * dt;
            if (PushesOff(_seizer, mine, speed, dt)) Finish(ref o, GrappleEnd.PushedOff, After.Free, After.Stagger);
            else if (PushesOff(_held, his, -speed, dt)) Finish(ref o, GrappleEnd.PushedOff, After.Stagger, After.Free);
        }

        private static bool RanOut(Part side)
        {
            if (!side.Breath.Winded) side.CameWinded = false;
            return side.Breath.Winded && !side.CameWinded;
        }

        /// <summary>One click, one blow; a click too soon after the last, or in the middle of his own blow or throw, is wasted.</summary>
        private static void Parrying(Part side, in GrappleInput input, float now)
        {
            if (!input.Parry) return;
            side.ParryCounts = now - side.ParryPressed >= Tuning.HoldParryAgain && !side.Throwing && !side.BlowOnItsWay;
            side.ParryPressed = now;
        }

        private static BlowResult Landing(Part by, Part at, float now)
        {
            if (!by.BlowOnItsWay || now < by.Lands) return BlowResult.None;
            by.BlowOnItsWay = false;
            float early = by.Lands - at.ParryPressed;
            // Clicking a tick after the moment it was due isn't in time.
            bool parried = at.ParryCounts && at.Meets(by) && early >= 0f && early <= Wrestling.ParryWindow(at.Man.Skill) * Exhaustion.Timing(at.Weak);
            if (parried) { at.ParryCounts = false; at.ParriesInARow++; at.Breath.Met(Defence.Parried, 0f, now); }
            else at.ParriesInARow = 0;
            return parried ? BlowResult.Parried : BlowResult.Lands;
        }

        /// <returns>True when his blows were parried often enough to break the hold.</returns>
        private static bool Caught(Part by, Part at, in GrappleInput input, BlowResult blow, out bool disarmed)
        {
            disarmed = false;
            if (blow != BlowResult.Parried) return false;
            bool breaks = at.ParriesInARow >= Tuning.HoldParriesToBreak;
            if (Choices.Disarm == DisarmBy.AnyParry || breaks && Choices.Disarm == DisarmBy.BreakingParry)
                disarmed = input.Roll < Wrestling.DisarmChance(by.Man, by.Share, at.Man, at.Share);
            // The game side changes his weapon; until then nothing more comes from an empty hand here.
            if (disarmed)
            {
                by.Man = new Wrestler(by.Man.MassKg, by.Man.Athletics, by.Man.Skill, default, false, by.Man.Fitness, by.Man.Vigor, by.Man.Soldier);
                by.Blow = HoldBlow.Of(by.Man);
            }
            return breaks;
        }

        private bool Thrown(ref GrappleOutput o, Part by, in GrappleInput input, float now, bool seizer)
        {
            if (!by.Throwing || now < by.ThrowEnds) return false;
            bool works = input.Roll < by.ThrowChance;
            After thrower = works ? After.Free : After.Open, other = works ? After.KnockDown : After.Free;
            Finish(ref o, works ? GrappleEnd.Thrown : GrappleEnd.ThrowFailed, seizer ? thrower : other, seizer ? other : thrower);
            return true;
        }

        /// <returns>1 pushes, -1 pulls, 0 neither.</returns>
        private static int Acting(Part side, Part other, in GrappleInput input, float now, float dt)
        {
            // A throw or a blow is committed like every attack: nothing else until it is over.
            if (side.Throwing || side.BlowOnItsWay || side.Breath.Winded && Choices.HoldEndsWhenEmpty) return 0;
            HoldAct act = input.Act;
            switch (act)
            {
                case HoldAct.Throw:
                    // The other man's throw came first.
                    if (other.Throwing) return 0;
                    side.ThrowChance = Wrestling.ThrowChance(side.Man, side.Share, other.Man, other.Share);
                    side.ThrowEnds = now + Tuning.ThrowTime;
                    side.Breath.Spend(Tuning.ThrowCost, now);
                    return 0;
                case HoldAct.Blow:
                    if (now - side.BlowStart < side.Blow.Again * side.Slow) return 0;
                    side.Slow = Exhaustion.Recovery(side.Weak);
                    side.BlowStart = now;
                    side.From = input.BlowSide;
                    side.BlowOnItsWay = true;
                    side.Force = Swings.Force(side.Breath.Left);
                    side.Breath.Spend(side.Blow.Breath, now);
                    return 0;
                case HoldAct.Push:
                case HoldAct.Pull:
                    side.Breath.Spend(Tuning.HoldPushCost * dt, now);
                    return act == HoldAct.Push ? 1 : -1;
                default: return 0;
            }
        }

        /// <summary>Only while he wins ground; against a man who pushes back it takes longer, or never happens.</summary>
        private static bool PushesOff(Part side, int push, float speed, float dt)
        {
            if (push != 1 || !(speed > 0f)) { side.PushedFor = 0f; return false; }
            side.PushedFor += dt * Math.Min(1f, speed / Tuning.HoldPace);
            return side.PushedFor >= Tuning.PushOffTime;
        }

        private void Finish(ref GrappleOutput o, GrappleEnd end, After seizer, After held)
        {
            Phase = GrapplePhase.Over;
            End = end;
            o.Seizer = seizer;
            o.Held = held;
        }
    }

    /// <summary>
    /// What a soldier does about a grapple when nobody tells him: he only defends himself. When to seize someone, and what to do
    /// with him then, are Battle AI's decisions; its wish goes first here.
    /// </summary>
    public sealed class HeldSoldier
    {
        private bool _decided, _counters;
        private float _counterAt, _blowSeen = float.NaN, _parryAt = float.NaN;

        /// <summary>By weapon skill: does he think of slipping out at all?</summary>
        public static float CounterChance(float skill) => Tuning.CounterChance + Tuning.CounterChanceSkill * Blocking.Clamp01(skill / 300f);

        public static float Reaction(float skill) => Tuning.CounterReaction - Tuning.CounterReactionSkill * Blocking.Clamp01(skill / 300f);

        public static float ParryChance(float skill) => Tuning.HoldParryChance + Tuning.HoldParryChanceSkill * Blocking.Clamp01(skill / 300f);

        /// <summary>A soldier's breath isn't kept outside a hold, so he starts with less the more he is wounded.</summary>
        public static Breath StartingBreath(float fitness, float now)
        {
            var breath = new Breath();
            if (Choices.Wounds == SoldierWounds.Strength) return breath;
            // Never quite empty: he isn't out of breath before it starts.
            breath.Spend(Tuning.BreathFull * Math.Min(0.9f, 1f - Blocking.Clamp01(fitness)), now);
            return breath;
        }

        /// <summary>
        /// Once per tick from the first moment he can know of it: the start of the reach when he sees it, else when the hands
        /// close. While he is busy with his own attack he notices nothing.
        /// </summary>
        /// <param name="roll">0 to 1; used once.</param>
        public bool Counters(float skill, bool notices, float roll, float closes, float now)
        {
            if (!_decided)
            {
                if (!notices) return false;
                _decided = true;
                _counters = roll < CounterChance(skill);
                _counterAt = Math.Max(closes, now + Reaction(skill));
            }
            if (!_counters || now < _counterAt) return false;
            _counters = false;
            return true;
        }

        /// <param name="landsAt">When the enemy's blow lands, NaN for none.</param>
        /// <param name="roll">0 to 1; used once for each blow.</param>
        public bool Parries(float skill, float landsAt, float roll, float now)
        {
            if (float.IsNaN(landsAt)) return false;
            if (landsAt != _blowSeen)
            {
                _blowSeen = landsAt;
                _parryAt = roll < ParryChance(skill) ? landsAt - Wrestling.ParryWindow(skill) * 0.5f : float.NaN;
            }
            if (float.IsNaN(_parryAt) || now < _parryAt) return false;
            _parryAt = float.NaN;
            return true;
        }

        /// <param name="wish">From Battle AI; None when it has nothing to say or isn't there.</param>
        /// <param name="breath">His own, 0 to 1.</param>
        public static HoldAct Act(HoldAct wish, bool seizer, float breath)
        {
            if (wish != HoldAct.None) return wish;
            // Nobody told him to go on: he who holds lets go, he who is held pushes, however tired he is.
            if (seizer) return HoldAct.LetGo;
            return !Choices.HoldEndsWhenEmpty || breath * Tuning.BreathFull > Tuning.HoldPushCost * Tuning.PushOffTime ? HoldAct.Push : HoldAct.None;
        }
    }

    /// <summary>What the player's keys mean in a hold, and what space means at all.</summary>
    public sealed class HoldKeys
    {
        public enum Space { Nothing, Throw, Step, Jump }

        private bool _waitForRelease;

        /// <summary>One thing at a time, the most decisive first.</summary>
        public static HoldAct Act(bool grapplePressed, bool space, bool blow, bool forward, bool back) =>
            grapplePressed ? HoldAct.LetGo : space ? HoldAct.Throw : blow ? HoldAct.Blow
            : forward == back ? HoldAct.None : forward ? HoldAct.Push : HoldAct.Pull;

        /// <summary>After a hold, space does nothing until it was let go once, so a late press never turns into a step or a jump.</summary>
        public Space SpaceMeans(bool inHold, bool lockedOn, bool down)
        {
            if (inHold) { _waitForRelease = true; return down ? Space.Throw : Space.Nothing; }
            if (!down) { _waitForRelease = false; return Space.Nothing; }
            return _waitForRelease ? Space.Nothing : lockedOn ? Space.Step : Space.Jump;
        }
    }

    /// <summary>Other men around a pair.</summary>
    public static class ThirdMan
    {
        /// <summary>For soldiers. Nobody but the player himself decides whom the player strikes.</summary>
        /// <param name="striking">How many already strike at the man in the hold.</param>
        public static bool MayStrike(bool victimIsPlayer, int striking) =>
            victimIsPlayer && !Choices.StrikeHeldPlayer ? false : striking < Tuning.HoldStrikers;
    }
}
