using System;

namespace OverhaulCombat
{
    /// <summary>
    /// One block with a weapon: it comes up, counts for a short time, and ends by itself. The first part of that time is the parry. Afterwards he can't
    /// block for a moment. Never changed, only replaced, so many threads can read it.
    /// </summary>
    public sealed class ShortBlock
    {
        public readonly Side Side;
        /// <summary>Begun; there; no parry any more; over; free to block again.</summary>
        public readonly float Start, Up, ParryEnds, Ends, FreeAt;

        public ShortBlock(Side side, float start, float rises, float parries, float counts, float recovers)
        {
            Side = side; Start = start; Up = start + rises; ParryEnds = Up + Math.Min(parries, counts); Ends = Up + counts; FreeAt = Ends + recovers;
        }

        /// <summary>He gave it up for a blow of his own; what lands on him now has nothing to do with his timing.</summary>
        public readonly bool GivenUp;

        private ShortBlock(ShortBlock of, float ends, float freeAt, bool givenUp = false)
        {
            GivenUp = givenUp;
            Side = of.Side; Start = of.Start; Up = of.Up; ParryEnds = Math.Min(of.ParryEnds, ends); Ends = ends; FreeAt = freeAt;
        }

        /// <summary>It has done its work.</summary>
        public ShortBlock Done(float now, float freeAt) => new ShortBlock(this, Math.Max(Start, Math.Min(now, Ends)), freeAt);

        public ShortBlock GiveUp(float now) => new ShortBlock(this, Math.Max(Start, Math.Min(now, Ends)) - 0.001f, FreeAt, true);

        /// <summary>His weapon is on its way up or there: what one should see.</summary>
        public bool Shows(float now) => now >= Start && now <= Ends;

        /// <summary>Begun and not over yet, with the moment after it.</summary>
        public bool Lasts(float now) => now >= Start && now < FreeAt;

        /// <param name="share">The part of its time that is left up close, see CloseQuarters.</param>
        public bool Covers(float now, float share = 1f) => now >= Up && now <= Up + (Ends - Up) * share;

        /// <summary>Not there, but only just: a little too late, or a little too early.</summary>
        public bool Nearly(float now, float share, float room) =>
            room > 0f && !GivenUp && now >= Start && now >= Up - room && now <= Up + (Ends - Up) * share + room && !Covers(now, share);

        /// <summary>Why it stopped nothing, when the side was right.</summary>
        public static string Why(ShortBlock b, float now) => b == null ? "no block" : now < b.Up ? "the block wasn't up yet" : now > b.Ends ? "the block was over already" : "the block was over sooner, so close";

        public bool Parries(float now, float share = 1f) => now >= Up && now <= Up + (ParryEnds - Up) * share;
    }

    /// <summary>
    /// A man's blocks, one after another. Each costs breath, and each without a rest since the last costs more and counts for a shorter time, by how worn
    /// his guard is. So pressing again and again loses, and a burst of blows wears him down until one gets through. Safe on any thread.
    /// </summary>
    public sealed class BlockRow
    {
        private readonly object _gate = new object();
        private readonly GuardWear _wear;
        private volatile ShortBlock _block;
        private bool _used, _turned;
        private float _paid;
        private Times _times;

        private struct Times { public float Rises, Parries, Counts, Recovers; }

        public BlockRow(GuardWear wear) { _wear = wear; }

        public ShortBlock Block => _block;

        /// <summary>The block he is in, or in the moment after. Null: none.</summary>
        public ShortBlock At(float now) { ShortBlock b = _block; return b != null && b.Lasts(now) ? b : null; }

        public bool Free(float now) => At(now) == null;

        // ---- How long, for a weapon and a man ----

        public static float Rises(in Weapon guard, float skill, float fitness = 1f) => GuardSpeed.Seconds(guard, skill, fitness) * Choices.BlockRises / Tuning.GuardPaceReference;

        /// <param name="wear">0 to 1.</param>
        /// <param name="timing">Shorter for an exhausted man: Exhaustion.Timing.</param>
        public static float Counts(float wear, float timing) => Choices.BlockCounts * (1f - Choices.BlockTires * Blocking.Clamp01(wear)) * timing;

        public static float Parries(float skill, float wear, float timing) =>
            (Choices.BlockParries + Choices.BlockParriesSkill * Blocking.Clamp01(skill / 300f)) * (1f - Choices.BlockTires * Blocking.Clamp01(wear)) * timing;

        public static float Recovers(in Weapon guard, float skill) =>
            Choices.BlockRecovers * Math.Max(0.6f, Math.Min(1.6f, GuardSpeed.Seconds(guard, skill) / Tuning.GuardPaceReference));

        public static float Cost(float wear) => Choices.BlockCosts * (1f + Choices.BlockDearer * Blocking.Clamp01(wear));

        // ---- What he does ----

        /// <returns>False: he can't yet. Otherwise he pays the cost.</returns>
        public bool Press(Side side, in Weapon guard, float skill, float fitness, float tired, float now, out float cost)
        {
            cost = 0f;
            if (side == Side.None || !guard.HasGuard) return false;
            lock (_gate)
            {
                if (!Free(now)) return false;
                float wear = _wear.Broken(now) ? 1f : _wear.At(now), timing = Exhaustion.Timing(tired);
                _times = new Times { Rises = Rises(guard, skill, fitness), Counts = Counts(wear, timing), Parries = Parries(skill, wear, timing), Recovers = Recovers(guard, skill) };
                _paid = cost = Cost(wear);
                _used = _turned = false;
                _wear.Pressed(now);
                Begin(side, now);
                return true;
            }
        }

        /// <summary>The mouse moved just after the press: it goes to that side instead, once, and has to come up anew.</summary>
        public bool Turn(Side side, float now)
        {
            lock (_gate)
            {
                ShortBlock b = _block;
                if (b == null || _turned || side == Side.None || side == b.Side || _used || now < b.Start || now > Math.Max(b.Up, b.Start + Tuning.BlockTurns)) return false;
                _turned = true;
                Begin(side, now);
                return true;
            }
        }

        private void Begin(Side side, float now) => _block = new ShortBlock(side, now, _times.Rises, _times.Parries, _times.Counts, _times.Recovers);

        /// <summary>One block meets one blow. The first who asks gets it.</summary>
        public bool Take() { lock (_gate) { if (_used) return false; _used = true; return true; } }

        public bool Used { get { lock (_gate) return _used; } }

        /// <summary>It stopped a blow: he gets some breath back, the less the harder it was to stop, and is free again sooner.</summary>
        /// <param name="nearly">Only just, see BlockRoom: it costs him all of it.</param>
        public float Stopped(float strain, float now, bool nearly = false)
        {
            lock (_gate)
            {
                End(now, _times.Recovers * Choices.BlockFrees);
                return nearly ? 0f : _paid * Choices.BlockReturns * Blocking.Clamp01(1f - strain / Tuning.GuardLimit);
            }
        }

        /// <summary>He turned a blow aside: he can strike back at once.</summary>
        public void Parried(float now) { lock (_gate) End(now, 0f); }

        private void End(float now, float recovers) { if (_block != null) _block = _block.Done(now, now + recovers); }

        /// <summary>He strikes instead. He can't block again any sooner for it.</summary>
        public void GiveUp(float now) { lock (_gate) if (_block != null) _block = _block.GiveUp(now); }

        /// <summary>A hit or a hold ends it.</summary>
        public void Stop() { lock (_gate) _block = null; }
    }

    /// <summary>Up close, middle to middle: long weapons are in the way, for blocking and for drawing back; short ones and stabs are at home. How hard they hit there is Damage's business.</summary>
    public static class CloseQuarters
    {
        /// <summary>1 = as close as it gets, 0 = far enough.</summary>
        public static float Near(float distance) => Blocking.Clamp01((Choices.CloseEnds - distance) / Math.Max(0.01f, Choices.CloseEnds - Choices.CloseFull));

        /// <summary>0 for a dagger, 1 from an ordinary sword on.</summary>
        public static float Unhandy(in Weapon weapon) => Blocking.Clamp01((weapon.LengthM - Tuning.CloseHandy) / (Tuning.CloseAwkward - Tuning.CloseHandy));

        /// <summary>0 up to a sword, 1 for a spear or a pole.</summary>
        private static float Long(in Weapon weapon) => Blocking.Clamp01((weapon.LengthM - Tuning.CloseAwkward) / (Tuning.CloseLong - Tuning.CloseAwkward));

        /// <summary>The part of a block's time that is left.</summary>
        public static float Block(in Weapon guard, float distance) => guard.Shield ? 1f : 1f - (1f - Choices.CloseBlocks) * Near(distance) * Unhandy(guard);

        /// <summary>His draw takes so many times longer or shorter. A stab only has to be pulled back.</summary>
        public static float Draw(in Weapon weapon, bool stab, float distance)
        {
            float near = Near(distance), quick = Math.Max(stab ? 0.5f : 0f, 1f - Unhandy(weapon));
            return 1f + near * (Choices.CloseDraws * (stab ? 0.5f : 1f) * (0.3f * Unhandy(weapon) + 0.7f * Long(weapon)) - Choices.CloseQuickens * quick * (1f - Long(weapon)));
        }

        /// <summary>And he is ready again so much sooner with a short weapon or after a sword's stab, and so much later with a spear, however he struck: it has to come back past the man.</summary>
        public static float Recovery(in Weapon weapon, bool stab, float distance) => Math.Min(1f, Draw(weapon, stab, distance)) + Near(distance) * Choices.CloseDraws * Long(weapon);
    }

    /// <summary>
    /// A soldier has no button either, but his block is the same move as the player's, begun when he thinks it is time. Skill says how well he judges that; the
    /// side comes from SoldierEyes.
    /// </summary>
    public static class SoldierTiming
    {
        /// <summary>Seconds he is off, as a standard deviation.</summary>
        public static float Off(float skill, float tired, int foes) =>
            (Choices.BlockOff - Choices.BlockOffSkill * Blocking.Clamp01(skill / 300f)) / Exhaustion.Timing(tired) * (1f + Tuning.BlockOffFoes * Math.Max(0, foes - 1));

        /// <summary>When to begin, so that the blow arrives where he wants it: a master in the parry, a beginner in the middle.</summary>
        /// <param name="arrives">When the blow should land.</param>
        /// <param name="wide">Two numbers from 0 to 1 give how far he is off this time.</param>
        public static float Begins(float arrives, in Weapon guard, float skill, float fitness, float wear, float tired, int foes, float one, float two, bool stab = false)
        {
            // Only the parry turns a stab, so there everyone aims for it.
            float s = stab ? 1f : Blocking.Clamp01(skill / 300f), timing = Exhaustion.Timing(tired);
            float middle = BlockRow.Counts(wear, timing) * 0.5f, parry = BlockRow.Parries(skill, wear, timing) * (stab ? 0.5f : 0.6f);
            return arrives - BlockRow.Rises(guard, skill, fitness) - (middle + (parry - middle) * s) + Off(skill, tired, foes) * Bell(one, two);
        }

        /// <summary>A number around 0 with a standard deviation of 1, never wilder than 2.5.</summary>
        public static float Bell(float one, float two)
        {
            double b = Math.Sqrt(-2.0 * Math.Log(Math.Max(1e-6, 1.0 - one))) * Math.Cos(2.0 * Math.PI * two);
            return (float)Math.Max(-2.5, Math.Min(2.5, b));
        }
    }
}
