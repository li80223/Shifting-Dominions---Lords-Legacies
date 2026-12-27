using System;

namespace OverhaulBattleAI.Rules
{
    public enum Step
    {
        /// <summary>Stay at the distance that suits him (<see cref="Distance.StandsAt"/>) and wait for an opening.</summary>
        Wait,
        /// <summary>Go in now.</summary>
        CloseIn,
        /// <summary>Inside with the shorter weapon: stay on him.</summary>
        StayInside,
        /// <summary>The enemy is inside with the shorter weapon: make room, or get help.</summary>
        MakeRoom
    }

    /// <summary>One man facing one enemy, or the front men of one unit facing another, on average. Lengths are the weapons', in metres.</summary>
    public struct Facing
    {
        public float OwnLength, HisLength;
        /// <summary>Metres that a quick step adds to his reach right now, and to the enemy's: <see cref="Distance.StepAdds"/>. 0 = there is no such step.</summary>
        public float OwnStep, HisStep;
        /// <summary>Metres from middle to middle.</summary>
        public float Gap;
        /// <summary>
        /// Combat has no standing guard with a weapon: a block is a short move, and it fails very close in. Only a shield stays up, and only that
        /// can be worn down. False with an older Combat.
        /// </summary>
        public bool Timed;
        /// <summary>0 to 1, like Skill 0 to 300.</summary>
        public float Skill, HisSkill;
        /// <summary>0 = none, 1 = the best in the game.</summary>
        public float Armour;
        public bool Shield;
        /// <summary>1 = unhurt, 0 = can't fight.</summary>
        public float Fitness;
        /// <summary>The breath he lacks at this moment: 0 = fresh, 1 = none left. Counts from <see cref="Tuning.WindedFrom"/> on.</summary>
        public float Winded;
        /// <summary>Optional, 0 when nobody tells: how worn his guard is; at 1 it breaks.</summary>
        public float GuardWear;
        /// <summary>Optional: the blows he can strike before he gets clearly slower. Null = nobody tells.</summary>
        public int? GoodBlows;
        /// <summary>His side has so few men that they fight as individuals; <see cref="Engagement"/> fills it in.</summary>
        public bool SmallSide;
        /// <summary>The enemy lies on the ground; <see cref="Engagement"/> fills it in.</summary>
        public bool HeLies;
        /// <summary>His own weapon strikes with a head at its end: an axe, a mace, a hammer. And where Combat's step with a blow would end, 0 = no step now.</summary>
        public bool Headed;
        public float StepEndsM;
        /// <summary>The longest step he can take with a blow now. At a man on the ground it ends nearer, so <see cref="OwnStep"/> doesn't fit there.</summary>
        public float StepM;
        /// <summary>The weapon in his hand can't swing, like a spear.</summary>
        public bool OnlyStabs;
        /// <summary>How heavy his weapon and the enemy's are to swing: 0 = one hand, 1 = a great axe.</summary>
        public float Heavy, HisHeavy;
        /// <summary>Friends close enough to help him, and enemies near him besides this one.</summary>
        public int Friends, OtherFoes;
        /// <summary>Ordered to charge. That overrides his care, unless something below brings it back.</summary>
        public bool Charging;
        /// <summary>
        /// Optional, 0 to 1 each, and 0 when nobody supplies it: how low his morale is, how much of his strength for the whole battle is spent
        /// (<see cref="Winded"/> is the breath of the moment), and how shaken he is by what just happened.
        /// </summary>
        public float LowMorale, Exhaustion, Shock;
        /// <summary>For a special trait later, off for everyone: wounds and heavy blows don't make him any more careful.</summary>
        public bool Fearless;
        /// <summary>His side is the one that wants the fight.</summary>
        public bool Attacker;
        /// <summary>Seconds he has waited for an opening.</summary>
        public float Waited;
    }

    /// <summary>What the enemy looks like at this moment.</summary>
    public struct Exposure
    {
        /// <summary>Seconds before he can answer again: he is locked in a swing or stab that misses, or his guard is on its way. 0 = ready.</summary>
        public float OpenSeconds;
        /// <summary>Seconds after that in which a blow still does him more harm, but he can block again: the end of a block that failed.</summary>
        public float ShakenSeconds;
        public bool Busy, TurnedAway;
        /// <summary>He lies on the ground and can neither strike nor guard.</summary>
        public bool Down;
        /// <summary>For how many more seconds he can't answer, getting up included; null = nobody tells, or he can't get up by himself.</summary>
        public float? DownLeft;
        /// <summary>He can't get up by himself, so nobody has to hurry.</summary>
        public bool Helpless;
        /// <summary>He has a shield in hand. His blow is on its way at this man and could reach him.</summary>
        public bool Shield, Strikes;
        /// <summary>Degrees between where he looks and this man: 0 = he looks at him, 180 = he has him behind him. And which way round is shorter to his front: 1 = to the right.</summary>
        public float Aside;
        public int FrontIs;
        /// <summary>As <see cref="Facing.Winded"/>.</summary>
        public float Winded;
        /// <summary>Seconds he has only held his guard up; and optional, 0 when nobody tells, how worn it is (1 = it breaks) and what one more blow of this man adds.</summary>
        public float GuardHeld, GuardWear, BlowWear;
        /// <summary>His guard was broken a moment ago. False when nobody tells.</summary>
        public bool Broken;
    }

    /// <summary>One man's failed blocks, told apart from everything else that opens him. Combat gives one number for all of them.</summary>
    public sealed class FailedBlock
    {
        private float _until = float.NegativeInfinity;

        /// <param name="open">Seconds he is open, as Combat tells.</param>
        /// <param name="sinceHit">Seconds since a blow last got through to him. A long miss of his own reads high too, but not right after that.</param>
        /// <returns>Seconds in which he can do nothing, and those after them in which he is only shaken.</returns>
        public (float Open, float Shaken) Read(float open, float sinceHit, float now)
        {
            if (open > Tuning.ShakenReads && sinceHit <= Tuning.ShakenAfterHit) _until = now + open;
            // Something newer keeps him open for longer.
            if (open <= 0 || Math.Abs(now + open - _until) > 0.1f) return (open, 0);
            return (Math.Max(0, open - Tuning.ShakenSeconds), Math.Min(open, Tuning.ShakenSeconds));
        }
    }

    /// <summary>
    /// Careful soldiers. Only decides where a man wants to stand: whether a guard holds is Combat's business,
    /// and what a long weapon can still do up close is Damage's.
    /// </summary>
    public static class Distance
    {
        /// <summary>Of the weapon alone.</summary>
        public static float Reach(float length) => length + Tuning.ArmM;

        /// <summary>How far he can hit from where he stands, and how far the enemy can. Everything that is about distance asks these two.</summary>
        public static float Reach(in Facing f) => f.HeLies ? Math.Max(Goal(f), Down(f.OwnLength)) + Math.Max(Tuning.StandSlackM, f.StepM) : Reach(f.OwnLength) + f.OwnStep;
        public static float HisReach(in Facing f) => Reach(f.HisLength) + (Tuning.MindsHisStep ? f.HisStep : 0);

        /// <summary>How far over the ground a weapon of that length reaches a man who lies there.</summary>
        private static float Down(float length) => (float)Math.Sqrt(Math.Max(0, Reach(length) * Reach(length) - Tuning.LiesBelowM * Tuning.LiesBelowM));

        /// <summary>From here he needn't walk any nearer. At a man on the ground the last bit is Combat's step, and bodies may stop him just short of it.</summary>
        public static float NearEnough(in Facing f) => f.HeLies ? Math.Max(Goal(f) + 0.05f, Down(f.OwnLength)) : Goal(f);

        /// <summary>
        /// Where a blow at a man on the ground starts from: where Combat ends its step to him. An axe goes nearer than against a standing man. It
        /// loses nothing by that, for the way down gives it the room that Damage asks for.
        /// </summary>
        public static float OnGround(float length) => Math.Max(Tuning.BodiesM, Down(length) * Tuning.DownEndsAt);

        /// <summary>What Combat's step with a blow adds to the reach of a weapon of that length.</summary>
        /// <param name="endsAtM">Where the step ends, from middle to middle; it never goes nearer.</param>
        public static float StepAdds(float length, float stepM, float endsAtM) => stepM <= 0 ? 0 : Math.Max(0, endsAtM + stepM - Reach(length));

        /// <summary>Where his blow should land from: inside a longer weapon, otherwise where his own hits well. Never where bodies stop each other.</summary>
        public static float Goal(in Facing f) => f.HeLies ? OnGround(f.OwnLength) : Math.Max(Math.Max(Bites(f), Steps(f)),
            f.OwnLength + Tuning.ShorterByM <= f.HisLength ? Math.Min(f.Timed ? Math.Min(Tuning.CloseFull, Within(f, f.HisLength)) : Inside(f.HisLength), Reach(f.OwnLength)) : Reach(f.OwnLength) * (f.Timed ? Tuning.HitsWellTimed : Tuning.HitsWellAt));

        /// <summary>The nearest from which his weapon still bites in full. A dagger or a sword does from wherever bodies stop each other.</summary>
        public static float Bites(in Facing f) => f.Timed && (f.Headed || f.OwnLength >= Tuning.LongFromM) ? Tuning.HeadBitesFromM : Tuning.NearestM;

        /// <summary>Where Combat ends his step is near enough, unless he wants inside a longer weapon.</summary>
        private static float Steps(in Facing f) => f.Timed && f.OwnLength + Tuning.ShorterByM > f.HisLength ? Math.Min(f.StepEndsM, Reach(f.OwnLength)) : 0;

        /// <summary>Closer than this, a weapon of that length hardly bites any more.</summary>
        public static float Inside(float length) => Tuning.HalfBodyM + Tuning.InsideShare * length;

        /// <summary>The same for a fight: with timed blocks nobody can block up close, whatever he holds, so there it begins sooner.</summary>
        private static float Within(in Facing f, float length) => f.Timed ? Math.Max(Inside(length), Tuning.CloseFades) : Inside(length);

        /// <summary>He is inside a longer weapon and wants to be.</summary>
        public static bool IsInside(in Facing f) => !f.HeLies && f.OwnLength + Tuning.ShorterByM <= f.HisLength && f.Gap <= Within(f, f.HisLength);

        public static Step Choose(in Facing f, float opening)
        {
            if (IsInside(f)) return Step.StayInside;
            if (f.HisLength + Tuning.ShorterByM <= f.OwnLength && f.Gap <= Within(f, f.OwnLength)) return Step.MakeRoom;
            return opening >= Caution(f) ? Step.CloseIn : Step.Wait;
        }

        /// <summary>Where he waits: with the longer weapon as far away as he can still hurt, otherwise just out of the enemy's reach.</summary>
        public static float StandsAt(in Facing f) =>
            f.OwnLength >= f.HisLength + Tuning.ShorterByM ? Math.Max(HisReach(f), Reach(f)) : HisReach(f) + Tuning.SafetyM;

        /// <summary>The risk he sees: how good an opening he wants before he goes in.</summary>
        public static float Caution(in Facing f)
        {
            float c = Tuning.CautionBase + Tuning.CautionPerMetre * (f.Timed ? Tuning.CautionShortTimed : 1) * Math.Max(0, f.HisLength - f.OwnLength)
                + (f.Fearless ? 0 : Tuning.CautionHurt * (1 - f.Fitness)) + Tuning.CautionWinded * Low(f.Winded) + Tuning.CautionSpent * Clamp01(f.Exhaustion)
                + Tuning.CautionMorale * Clamp01(f.LowMorale) + Tuning.CautionShock * Clamp01(f.Shock) + Tuning.CautionPerFoe * Few(f.OtherFoes)
                - (f.Shield ? Tuning.BoldShield : 0) - Tuning.BoldArmour * f.Armour - Tuning.BoldSkill * (f.Skill - f.HisSkill);
            // Friends make him bolder, but the blow still hits him and not them.
            c = Math.Max(Math.Min(c, Tuning.CautionOwnLife), c - Tuning.BoldPerFriend * Few(f.Friends));
            if (Reckless(f)) return 0;
            float patience = (f.Attacker ? Tuning.PatienceAttacker : Tuning.PatienceSeconds) * (1 + Tuning.PatienceSpent * Clamp01(f.Exhaustion));
            return Math.Max(Tuning.CautionLeast, Clamp01(c)) * Clamp01(1 - f.Waited / patience);
        }

        /// <summary>
        /// Ordered to charge, and that switches his care off: the game's own charge. The user decided against it on 2026-12-26, so this is only
        /// for the two other settings of <see cref="Choices.CareInCharge"/>.
        /// </summary>
        public static bool Reckless(in Facing f) => f.Charging && !(Choices.CareInCharge == InCharge.Always || (Choices.CareInCharge == InCharge.SmallFights && f.SmallSide));

        /// <summary>Just out of the enemy's reach, whatever he holds himself.</summary>
        public static float Outside(in Facing f) => HisReach(f) + Tuning.SafetyM;

        /// <summary>Where a man waits for his turn: neither can hurt the other, or everyone with a spear would strike from there at once.</summary>
        public static float Ring(in Facing f) => Math.Max(HisReach(f), Reach(f)) + Tuning.RingM;

        /// <summary>How good the opening is. Time to get in counts, so the same mistake is a better chance against a shorter weapon.</summary>
        public static float Opening(in Facing f, in Exposure him)
        {
            if (him.Down) return 1;
            float needs = Needs(f);
            float inTime = him.OpenSeconds <= 0 ? 0 : needs <= 0 ? 1 : Clamp01(him.OpenSeconds / needs);
            if (him.ShakenSeconds > 0 && needs <= him.OpenSeconds + him.ShakenSeconds) inTime = Math.Max(inTime, Tuning.OpenShaken);
            // A guard that is only held can be hammered down, and the more so the more worn it is.
            float guard = him.GuardHeld >= Tuning.GuardHeldFor || him.GuardWear > 0 ? Burst.Breaks(f, him) == false ? Tuning.OpenGuardHard : Tuning.OpenGuard + (Tuning.OpenGuardWorn - Tuning.OpenGuard) * Clamp01(him.GuardWear) : 0;
            return Math.Max(Math.Max(inTime, guard), Math.Max(him.TurnedAway ? Tuning.OpenTurnedAway : 0, Math.Max(him.Busy ? Tuning.OpenBusy : 0, Tuning.OpenWinded * Low(him.Winded))));
        }

        /// <summary>
        /// Seconds until he can strike. With a step the enemy sees the blow coming and it lands late, so the whole blow counts: a man who is
        /// open for less than a second is out of reach for it.
        /// </summary>
        public static float Needs(in Facing f) => Math.Max(0, f.Gap - Reach(f)) / Tuning.GoesInAt + (f.OwnStep > 0 && f.Gap > Reach(f.OwnLength) ? Tuning.StepSeconds + SwingTimes.Lands(f) : 0);

        /// <summary>Whether his blow comes down on a man on the ground before that man can answer. Always, when nobody tells how long he lies.</summary>
        public static bool InTime(in Facing f, in Exposure him) =>
            !(him.DownLeft < Math.Max(0, f.Gap - Reach(f)) / Tuning.GoesInAt + SwingTimes.Lands(f));

        /// <summary>After a block of his in good time: whether his blow lands before the one that enemy can begin when the initiative is over.</summary>
        public static bool ComesFirst(in Facing f, float lead)
        {
            float needs = Needs(f);
            return (f.OwnStep > 0 && f.Gap > Reach(f.OwnLength) ? needs : needs + SwingTimes.Lands(f)) <= lead + SwingTimes.HisLands(f);
        }

        /// <summary>What he takes the opening for: the less skill, the further off.</summary>
        /// <param name="luck">-1 to 1.</param>
        public static float Believed(float opening, float skill, float luck) => Clamp01(opening + luck * Tuning.Misjudges * (1 - Clamp01(skill)));

        /// <summary>How much missing breath counts, 0 to 1: nothing at first, then more and more.</summary>
        public static float Low(float winded) => Clamp01((winded - Tuning.WindedFrom) / (Tuning.WindedFull - Tuning.WindedFrom));

        private static int Few(int n) => Math.Max(0, Math.Min(Tuning.NeighboursCount, n));

        private static float Clamp01(float v) => Math.Max(0, Math.Min(1, v));
    }

    public enum LineStep
    {
        /// <summary>Stand, and strike what comes within reach.</summary>
        Hold,
        /// <summary>The whole unit steps forward together until it is inside.</summary>
        Press,
        /// <summary>The whole unit steps back together.</summary>
        GiveGround
    }

    /// <summary>In a line nobody has room to choose his own distance, so the unit does it for all, by the same rules.</summary>
    public static class Line
    {
        public static LineStep Choose(in Facing average, float opening, float discipline)
        {
            switch (Distance.Choose(average, opening))
            {
                case Step.CloseIn: case Step.StayInside: return LineStep.Press;
                case Step.MakeRoom: return discipline >= Tuning.GivesGroundFrom ? LineStep.GiveGround : LineStep.Hold;
                default: return LineStep.Hold;
            }
        }
    }
}
