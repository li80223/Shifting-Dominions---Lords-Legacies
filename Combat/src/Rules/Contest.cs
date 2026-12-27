using System;

namespace OverhaulCombat
{
    /// <summary>
    /// Eight directions, clockwise from ahead: 0 forward, 2 right, 4 back, 6 left. Below 0: none. Each man reads them as he stands, like a
    /// plan of the ground seen from above, so what is ahead for one is behind for the other.
    /// </summary>
    public static class Dial
    {
        public const int None = -1;

        /// <summary>The same way on the ground, as the man across from him sees it.</summary>
        public static int Across(int direction) => Has(direction) ? (direction + 4) % 8 : None;

        public static bool Has(int direction) => direction >= 0 && direction < 8;

        /// <param name="x">To the right.</param>
        /// <param name="y">Ahead.</param>
        /// <param name="least">Shorter than this is no direction.</param>
        public static int Of(float x, float y, float least)
        {
            if (!(x * x + y * y >= least * least) || x == 0f && y == 0f) return None;
            return ((int)Math.Round(Math.Atan2(x, y) / (Math.PI / 4)) + 8) % 8;
        }

        /// <summary>Steps between two directions, 0 to 4.</summary>
        public static int Apart(int a, int b) { int d = Math.Abs(a - b) % 8; return Math.Min(d, 8 - d); }
    }

    /// <summary>
    /// The mouse as a stick: it stays where he moved it, until he moves it elsewhere, and going on the same way doesn't push it further than its edge.
    /// </summary>
    public sealed class MouseDial
    {
        private float _x, _y;

        public void Reset() => _x = _y = 0f;

        /// <param name="up">Above 0: away from him.</param>
        public void Move(float right, float up)
        {
            if (float.IsNaN(right + up) || float.IsInfinity(right + up)) return;
            _x += right;
            _y += up;
            float far = (float)Math.Sqrt(_x * _x + _y * _y);
            if (far > Tuning.TrackReach) { _x *= Tuning.TrackReach / far; _y *= Tuning.TrackReach / far; }
        }

        public int Direction => Dial.Of(_x, _y, Tuning.TrackReach * Tuning.TrackStill);
    }

    /// <summary>Who has the upper hand: nobody, a little (he may strike), so much that he can bring the other down.</summary>
    public enum Tier { None, One, Two }

    public enum ContestPhase { Standing, Falling, Mounted, Over }

    public enum ContestEnd
    {
        None, LetGo, TimeUp,
        /// <summary>He sat on him until he had no breath left.</summary>
        OutOfBreath,
        /// <summary>A third man hit one of them.</summary>
        Struck,
        PulledApart, NoRoom,
        /// <summary>One of them died, left, or can't be held any more.</summary>
        Gone
    }

    public enum HeldWeapon { Fist, Blunt, Blade }

    /// <summary>A blow with one hand while the other holds him.</summary>
    public enum CloseBlow { None, Punch, HeadStrike, Stab, Slash }

    /// <summary>One man's part in one tick, in his own directions.</summary>
    public struct ContestInput
    {
        /// <summary>Where he pulls away to (WASD), and where he follows the other (mouse). See <see cref="Dial"/>.</summary>
        public int Escape, Track;
        /// <summary>Held: he strikes for as long as he asks. Stab: with the point, if his weapon has one.</summary>
        public bool Strike, Stab;
        /// <summary>Pressed in this tick.</summary>
        public bool Disarm, Takedown, LetGo;
        public bool Struck, Gone;
        /// <summary>0 to 1, new for each tick.</summary>
        public float Roll;
    }

    public struct ContestOutput
    {
        public ContestPhase Phase;
        public ContestEnd End;
        /// <summary>By the seizer and by the held man: a blow that lands now, and a weapon that is wrenched away now.</summary>
        public CloseBlow SeizerLands, HeldLands;
        public bool SeizerDisarmed, HeldDisarmed;
        /// <summary>The takedown begins, or he is on the ground, in this tick.</summary>
        public bool Falls, Mounts;
        /// <summary>Only when it ended.</summary>
        public After Seizer, Held;
    }

    /// <summary>
    /// The hold as a contest: both pull away and follow each other at the same time. Whoever follows well gains control; with enough of it he
    /// strikes, wrenches a weapon away, or brings the other down and sits on him. Begins when the hands have closed (see <see cref="Grapple"/>).
    /// All numbers are provisional, in Tuning. No game types, no dice of its own.
    /// </summary>
    public sealed class Contest
    {
        private sealed class Part
        {
            public Wrestler Man;
            public HeldWeapon Weapon;
            public Breath Breath;
            public int Escape = Dial.None, Track = Dial.None;
            public float EscapeSince = float.NegativeInfinity;
            public CloseBlow Blow;
            public float BlowStart = float.NegativeInfinity, BlowEnds, BlowLands = float.NaN, NotBefore;
            public float Force = 1f;
            public float Strength => Wrestling.Strength(Man, Breath.Left / Tuning.BreathFull);
        }

        private readonly Part _seizer, _held;
        private readonly float _began;
        private float _phaseSince, _last;
        private Part _top;

        public ContestPhase Phase { get; private set; } = ContestPhase.Standing;
        public ContestEnd End { get; private set; }

        /// <summary>-1 to 1: above 0 the seizer has the upper hand.</summary>
        public float Control { get; private set; }

        public Contest(in Wrestler seizer, HeldWeapon seizerWeapon, Breath seizerBreath, in Wrestler held, HeldWeapon heldWeapon, Breath heldBreath, float now)
        {
            _seizer = new Part { Man = seizer, Weapon = seizerWeapon, Breath = seizerBreath ?? throw new ArgumentNullException(nameof(seizerBreath)) };
            _held = new Part { Man = held, Weapon = heldWeapon, Breath = heldBreath ?? throw new ArgumentNullException(nameof(heldBreath)) };
            _began = _phaseSince = _last = now;
            Control = Tuning.ContestStart;
        }

        private Part Of(bool seizer) => seizer ? _seizer : _held;

        // ---- What others may ask ----

        /// <summary>For the display: -1 to 1, where half is the first tier and 1 the second.</summary>
        public static float OnMeter(float control)
        {
            float much = Math.Abs(control);
            float shown = much < Tuning.TierOne ? 0.5f * much / Tuning.TierOne : 0.5f + 0.5f * Math.Min(1f, (much - Tuning.TierOne) / (Tuning.TierTwo - Tuning.TierOne));
            return control < 0f ? -shown : shown;
        }

        /// <summary>As the man himself sees it: above 0 it is his.</summary>
        public float ControlOf(bool seizer) => seizer ? Control : -Control;

        public Tier TierOf(bool seizer) => Mounts(seizer) ? Tier.Two : _tierSeizer == seizer ? _tier : Tier.None;

        /// <summary>He is the one on top, or bringing the other down.</summary>
        public bool Mounts(bool seizer) => _top != null && ReferenceEquals(_top, Of(seizer));

        /// <summary>Where he pulls away to now, in his own directions; it only changes so often.</summary>
        public int EscapeOf(bool seizer) => Phase == ContestPhase.Standing ? Of(seizer).Escape : Dial.None;
        public int TrackOf(bool seizer) => Phase == ContestPhase.Standing ? Of(seizer).Track : Dial.None;

        /// <summary>Where the other man pulls away to, in this man's directions: what he has to follow.</summary>
        public int ToFollow(bool seizer) => Dial.Across(EscapeOf(!seizer));

        /// <summary>The blow on its way, and when it lands; NaN when none is.</summary>
        public CloseBlow BlowOf(bool seizer) => Of(seizer).Blow;
        public float LandsAt(bool seizer) => Of(seizer).BlowLands;
        public float ForceOf(bool seizer) => Of(seizer).Force;

        /// <summary>The chance that he wrenches the other's weapon away now.</summary>
        public float DisarmChance(bool seizer)
        {
            Part one = Of(seizer), other = Of(!seizer);
            return Wrestling.DisarmChance(other.Man, Share(other), one.Man, Share(one));
        }

        private Tier _tier;
        private bool _tierSeizer = true;

        // ---- One tick ----

        public ContestOutput Step(in ContestInput seizer, in ContestInput held, float now)
        {
            var output = new ContestOutput();
            if (Phase == ContestPhase.Over) return Finish(ref output, End);
            float dt = Math.Max(0f, Math.Min(0.25f, now - _last));
            _last = now;
            if (seizer.Gone || held.Gone) return Finish(ref output, ContestEnd.Gone);
            if (seizer.Struck || held.Struck) return Finish(ref output, ContestEnd.Struck);

            // Nobody's stamina for the battle comes back while they wrestle.
            _seizer.Breath.Contact(now);
            _held.Breath.Contact(now);
            if (Phase == ContestPhase.Standing)
            {
                if (now - _began >= Tuning.ContestMost) return Finish(ref output, ContestEnd.TimeUp);
                Turn(_seizer, seizer, now);
                Turn(_held, held, now);
                Struggle(dt, now);
                Settle();
            }
            else if (Phase == ContestPhase.Falling && now - _phaseSince >= Tuning.TakedownTime)
            {
                Phase = ContestPhase.Mounted;
                _phaseSince = now;
                output.Mounts = true;
            }
            else if (Phase == ContestPhase.Mounted) _top.Breath.Spend(Tuning.MountCost * dt, now);

            Act(true, seizer, now, ref output);
            if (Phase != ContestPhase.Over) Act(false, held, now, ref output);
            if (Phase == ContestPhase.Over) return Finish(ref output, End);

            // The blow he paid his last breath for still lands.
            if (Phase == ContestPhase.Mounted && _top.Breath.Left <= 0f && float.IsNaN(_top.BlowLands)) return Finish(ref output, ContestEnd.OutOfBreath);
            output.Phase = Phase;
            return output;
        }

        /// <summary>The game side ends it: too far apart, or no room.</summary>
        public ContestOutput Break(ContestEnd why) { var output = new ContestOutput(); return Finish(ref output, why); }

        /// <summary>Pulling away in another direction takes a moment and costs a little; following does neither.</summary>
        private static void Turn(Part side, in ContestInput input, float now)
        {
            side.Track = Dial.Has(input.Track) ? input.Track : Dial.None;
            int wants = Dial.Has(input.Escape) ? input.Escape : Dial.None;
            if (wants == side.Escape || now - side.EscapeSince < Tuning.EscapeHolds) return;
            if (wants != Dial.None && side.Escape != Dial.None) side.Breath.Spend(Tuning.EscapeTurnCost, now);
            side.Escape = wants;
            side.EscapeSince = now;
        }

        /// <summary>How well he follows: 1 right on, half beside it, else nothing. Whoever doesn't pull away at all is easy to follow anywhere.</summary>
        public static float Follows(int track, int toFollow)
        {
            if (!Dial.Has(track)) return 0f;
            if (!Dial.Has(toFollow)) return Tuning.FollowIdle;
            int apart = Dial.Apart(track, toFollow);
            return apart == 0 ? 1f : apart == 1 ? Tuning.FollowBeside : 0f;
        }

        /// <summary>Control a second that a man gains by following perfectly.</summary>
        public static float Gain(float strength, float other)
        {
            float ratio = other > 0f ? strength / other : Tuning.ControlForceMost;
            return Tuning.ControlGain * Math.Max(Tuning.ControlForceLeast, Math.Min(Tuning.ControlForceMost, ratio));
        }

        /// <summary>A long weapon is in his way when two men are chest to chest; a dagger or an empty hand isn't.</summary>
        public static float Handy(in Wrestler man) =>
            1f - Tuning.LongHinders * Blocking.Clamp01((man.Weapon.LengthM - Tuning.HoldShortBlade) / (Tuning.DisarmFullLength - Tuning.HoldShortBlade));

        private void Struggle(float dt, float now)
        {
            float mine = Follows(_seizer.Track, ToFollow(true)), his = Follows(_held.Track, ToFollow(false));
            float strong = _seizer.Strength, other = _held.Strength;
            float change = mine * Gain(strong, other) * Handy(_seizer.Man) - his * Gain(other, strong) * Handy(_held.Man);
            // While nobody follows, it slips back to even.
            if (mine == 0f && his == 0f) change = -Math.Sign(Control) * Math.Min(Tuning.ControlSlips, dt > 0f ? Math.Abs(Control) / dt : 0f);
            Control = Math.Max(-1f, Math.Min(1f, Control + change * dt));
            foreach (Part side in new[] { _seizer, _held })
                if (Dial.Has(side.Escape) || Dial.Has(side.Track)) side.Breath.Spend(Tuning.ContestCost * dt, now);
        }

        /// <summary>A tier is kept a little below where it was gained, so that it doesn't flicker.</summary>
        private void Settle()
        {
            bool seizer = Control >= 0f;
            float much = Math.Abs(Control);
            Tier had = _tierSeizer == seizer ? _tier : Tier.None;
            _tier = much >= Tuning.TierTwo || had == Tier.Two && much >= Tuning.TierTwo - Tuning.TierSlack ? Tier.Two
                : much >= Tuning.TierOne || had >= Tier.One && much >= Tuning.TierOne - Tuning.TierSlack ? Tier.One : Tier.None;
            _tierSeizer = seizer;
        }

        private void Act(bool seizer, in ContestInput input, float now, ref ContestOutput output)
        {
            Part side = Of(seizer), other = Of(!seizer);
            Tier tier = TierOf(seizer);

            // A blow under way lands even if he loses the upper hand meanwhile; only a fall takes it from the other man.
            if (!float.IsNaN(side.BlowLands) && now >= side.BlowLands)
            {
                if (seizer) output.SeizerLands = side.Blow; else output.HeldLands = side.Blow;
                side.BlowLands = float.NaN;
                side.Blow = CloseBlow.None;
                if (Phase == ContestPhase.Standing) Loses(seizer, Tuning.BlowLoses);
            }
            if (Phase == ContestPhase.Falling) return;
            if (input.LetGo && (Phase == ContestPhase.Mounted ? Mounts(seizer) : TierOf(!seizer) == Tier.None)) { Finish(ref output, ContestEnd.LetGo); return; }
            if (tier == Tier.None || now < side.BlowEnds || now < side.NotBefore) return;

            if (Phase == ContestPhase.Standing && tier == Tier.Two && input.Takedown)
            {
                side.Breath.Spend(Tuning.TakedownCost, now);
                _top = side;
                other.BlowLands = float.NaN;
                other.Blow = CloseBlow.None;
                Phase = ContestPhase.Falling;
                _phaseSince = now;
                output.Falls = true;
                return;
            }
            if (Phase == ContestPhase.Standing && input.Disarm && other.Man.Armed)
            {
                float chance = DisarmChance(seizer);
                side.Breath.Spend(Tuning.WrenchCost, now);
                side.NotBefore = now + Tuning.WrenchAgain;
                if (input.Roll < chance)
                {
                    if (seizer) output.HeldDisarmed = true; else output.SeizerDisarmed = true;
                    other.Man = Unarmed(other.Man);
                    other.Weapon = HeldWeapon.Fist;
                    other.BlowLands = float.NaN;
                    other.Blow = CloseBlow.None;
                    Loses(!seizer, Tuning.WrenchGains);
                }
                else Loses(seizer, Tuning.WrenchLoses);
                return;
            }
            if (!input.Strike) return;
            var blow = HoldBlow.Of(side.Man);
            float slow = Exhaustion.Recovery(side.Breath.Tired);
            side.Blow = Kind(side.Weapon, side.Man.CanStab, input.Stab);
            side.BlowStart = now;
            side.BlowLands = now + blow.Lands * slow;
            side.BlowEnds = now + blow.Again * slow;
            side.Force = Swings.Force(side.Breath.Left);
            side.Breath.Spend(blow.Breath, now);
        }

        public static CloseBlow Kind(HeldWeapon weapon, bool canStab, bool stab) =>
            weapon == HeldWeapon.Fist ? CloseBlow.Punch : weapon == HeldWeapon.Blunt ? CloseBlow.HeadStrike : stab && canStab ? CloseBlow.Stab : CloseBlow.Slash;

        private void Loses(bool seizer, float amount) { Control = Math.Max(-1f, Math.Min(1f, Control + (seizer ? -amount : amount))); Settle(); }

        private static Wrestler Unarmed(in Wrestler man) => new Wrestler(man.MassKg, man.Athletics, man.Skill, default, false, man.Fitness, man.Vigor, man.Soldier);

        private static float Share(Part side) => side.Breath.Left / Tuning.BreathFull;

        private ContestOutput Finish(ref ContestOutput output, ContestEnd why)
        {
            Phase = output.Phase = ContestPhase.Over;
            End = output.End = why;
            _seizer.BlowLands = _held.BlowLands = float.NaN;
            // Whoever lies on the ground stays there for a moment; nobody else is held any longer.
            if (_top != null) { if (ReferenceEquals(_top, _seizer)) output.Held = After.KnockDown; else output.Seizer = After.KnockDown; }
            return output;
        }
    }

    /// <summary>
    /// How a soldier takes part: where he pulls away to, how soon and how well he follows, and what he does with the upper hand. One of these
    /// for each soldier in a hold. Takes its chances from outside.
    /// </summary>
    public sealed class SoldierContest
    {
        private int _escape = Dial.None, _track = Dial.None, _seen = Dial.None;
        private float _turnAt = float.NegativeInfinity, _seenAt, _reaction;
        private bool _answered = true, _wantsDown;
        private Tier _had;

        /// <summary>Seconds until he follows a new direction, and how often he then goes wrong by one step.</summary>
        public static float Reaction(float skill, float tired) => (Tuning.FollowReaction - Tuning.FollowReactionSkill * Blocking.Clamp01(skill / 300f)) / Exhaustion.Timing(tired);
        public static float Wrong(float skill) => Tuning.FollowWrong - Tuning.FollowWrongSkill * Blocking.Clamp01(skill / 300f);

        /// <param name="toFollow">Contest.ToFollow for him.</param>
        /// <param name="threatened">A second enemy is near: he would rather be free.</param>
        /// <param name="roll">A new number from 0 to 1 for each call.</param>
        public ContestInput Decide(Contest contest, bool seizer, float skill, float breath, float tired, bool threatened, int toFollow, float now, Func<float> roll)
        {
            var input = new ContestInput { Escape = Dial.None, Track = Dial.None, Roll = roll() };
            if (contest.Phase == ContestPhase.Standing)
            {
                if (now >= _turnAt)
                {
                    // Somewhere else than before.
                    _escape = Dial.Has(_escape) ? (_escape + 1 + (int)(roll() * 6.999f)) % 8 : (int)(roll() * 7.999f);
                    _turnAt = now + Tuning.EscapeLeast + (Tuning.EscapeMost - Tuning.EscapeLeast) * roll();
                }
                if (toFollow != _seen) { _seen = toFollow; _seenAt = now; _reaction = Reaction(skill, tired); _answered = false; }
                if (!_answered && now - _seenAt >= _reaction)
                {
                    _answered = true;
                    _track = !Dial.Has(_seen) ? 0 : roll() >= Wrong(skill) ? _seen : (_seen + (roll() < 0.5f ? 1 : 7)) % 8;
                }
                input.Escape = _escape;
                input.Track = _track;
            }
            Tier tier = contest.TierOf(seizer);
            // With the upper hand he makes up his mind: strike now, or go on until he can bring him down.
            if (_had == Tier.None && tier != Tier.None) _wantsDown = roll() < Tuning.WantsDown;
            _had = tier;
            if (tier == Tier.None) { input.LetGo = threatened && contest.TierOf(!seizer) == Tier.None; return input; }
            if (threatened) { input.LetGo = true; return input; }
            if (contest.Phase == ContestPhase.Mounted) { input.Strike = input.Stab = true; return input; }
            if (tier == Tier.Two && breath >= Tuning.TakedownBreath) { input.Takedown = true; return input; }
            if (contest.DisarmChance(seizer) >= Tuning.WrenchWorth) { input.Disarm = true; return input; }
            input.Strike = breath >= Tuning.HoldStrikeBreath && !(_wantsDown && breath >= Tuning.TakedownBreath);
            input.Stab = true;
            return input;
        }
    }
}
