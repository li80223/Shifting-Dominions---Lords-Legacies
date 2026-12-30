using System;
using System.Runtime.CompilerServices;
using Overhaul.Contracts;

namespace OverhaulCombat
{
    /// <summary>The only code that touches the contracts library. The main library starts it by name.</summary>
    public static class Bridge
    {
        public static void Connect()
        {
            Services.Register<IHitDefence>(new PublishedDefence());
            Services.Register<ICombatPace>(new PublishedPace());
            Services.Register<IReadiness>(new PublishedReadiness());
            Services.Register<ICommitment>(new PublishedCommitment());
            Services.Register<IExhaustion>(new PublishedExhaustion());
            Services.Register<IGrapples>(new PublishedGrapples());
            Services.Register<ISprint>(new PublishedSprint());
            // An older contracts library doesn't know these; each may fail on its own.
            Try(RegisterStepIn, "the step with a blow");
            Try(RegisterStepAttack, "blows that Battle AI asks for");
            Try(RegisterBursts, "bursts");
            Try(RegisterIntent, "how a soldier should lean");
            Try(RegisterFocus, "whom a soldier fights");
            Try(RegisterAim, "archery aim");
            Try(RegisterStrength, "the strength of a blow");
            Try(RegisterInitiative, "who may act first after a stopped blow");
            Try(AskSkills, "what a man's skills change");
            Try(AskLanded, "what a blow did");
            Try(AskRiderDrag, "pulling riders down");
            Try(AskHitsNeeded, "how many hits a man needs");

            // Looked up each time: Damage and Gear may load after us, or not at all.
            Hooks.IsDown = agent => Services.TryGet(out IInjuries hurt) && (hurt.Of(agent) & Injury.KnockedDown) != 0 && (hurt.Of(agent) & Injury.Unconscious) == 0;
            Hooks.Fitness = agent => Services.TryGet(out IInjuries injuries) ? injuries.Fitness(agent) : 1f;
            Hooks.Damage = () => Services.TryGet(out IKnockDowns _);
            Hooks.KnockDown = (victim, by, seconds, thrown) => KnockDown(victim, by, seconds);
            Hooks.HoldBlow = (victim, by, swing) => swing ? Services.TryGet(out IHoldSwings swings) && swings.TrySwing(victim, by, HoldTarget.Face)
                : Services.TryGet(out IHoldHits stabs) && stabs.TryStab(victim, by, HoldTarget.Face);
            Hooks.BowDraw = GetBowDraw;
            Hooks.HeavyCrossbow = IsHeavyCrossbow;
            // Last: it takes the place of what is above.
            Try(RegisterFallen, "getting up early");
        }

        private static bool KnockDown(int victim, int by, float seconds)
        {
            if (!Services.TryGet(out IKnockDowns falls) || !falls.TryKnockDown(victim, by, seconds)) return false;
            // For the display: how long he will lie there.
            Grounds.Fell(victim, seconds);
            return true;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void RegisterFallen()
        {
            Services.Register<IFallenChoices>(new PublishedChoices());
            Func<int, bool> before = Hooks.IsDown;
            Hooks.IsDown = agent => Services.TryGet(out IFallen fallen) ? fallen.Of(agent).IsDown : before(agent);
            Hooks.Fallen = agent => Services.TryGet(out IFallen fallen) ? Ours(fallen.Of(agent)) : (GroundState?)null;
            Hooks.Rise = agent => Services.TryGet(out IFallen fallen) && fallen.TryRise(agent);
            Hooks.KnockDown = (victim, by, seconds, thrown) => Services.TryGet(out IFallen fallen) ? fallen.TryBringDown(victim, by, thrown ? FallReason.Thrown : FallReason.Pushed) : KnockDown(victim, by, seconds);
        }

        private static GroundState Ours(Fallen f) => new GroundState { Down = f.IsDown, Helpless = f.Reason == FallReason.Helpless, Rising = f.Rising, MayAct = f.MayAct, Seconds = f.SecondsLeft };

        private sealed class PublishedChoices : IFallenChoices
        {
            public bool Has(int agent) => Grounds.May(agent);
        }

        private static void Try(Action register, string what)
        {
            try { register(); }
            catch (Exception e) when (e is TypeLoadException || e is MissingMethodException) { TestLog.Write("the contracts module is too old for " + what); }
        }

        /// <summary>His weapon skill itself is in our own times. Skills gives what branches and knacks add; it is claimed, so that nobody else counts it too.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void AskSkills()
        {
            Hooks.SkillShare = (agent, windUp, stab) => Services.TryGet(out IFighterSkills skills) ? skills.Change(agent, windUp ? SkillEffect.WindUp : SkillEffect.Recovery, stab ? SkillMoment.Stab : SkillMoment.Swing) : 0f;
            Hooks.ClaimSkills = () => { if (Services.TryGet(out IFighterSkills skills)) skills.Claim(SkillEffect.WindUp | SkillEffect.Recovery); };
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void RegisterInitiative() => Services.Register<IInitiative>(new PublishedInitiative());

        /// <summary>Silent while committing to attacks is turned down.</summary>
        private sealed class PublishedInitiative : IInitiative
        {
            public bool TryGet(int agent, out Initiative state)
            {
                bool known = Initiatives.TryGet(agent, out int opponent, out bool has, out float seconds, out bool parried);
                state = new Initiative(opponent, has, seconds, parried);
                return known;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void RegisterStepIn() => Services.Register<IStepIn>(new PublishedStepIn());

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void RegisterStepAttack() => Services.Register<IStepAttack>(new PublishedStepAttack());

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void RegisterBursts() => Services.Register<IBursts>(new PublishedBursts());

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void RegisterIntent() => Services.Register<IGuardIntent>(new PublishedIntent());

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void RegisterFocus() => Services.Register<IFocus>(new PublishedFocus());

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void RegisterAim() => Services.Register<IAim>(new PublishedAim());

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static BowFeel? GetBowDraw(int agent, string itemId, int usage, float skill)
        {
            if (itemId == null || !Services.TryGet(out IRangedWeapons ranged)) return null;
            float strength = agent >= 0 && Services.TryGet(out IFighterSkills skills) && skills.OfAgent(agent, out FighterSkill fighter) ? fighter.Strength : 0f;
            return ranged.TryGetDraw(itemId, usage, skill, strength, out BowDraw d)
                ? new BowFeel(d.Shake, d.SteadySeconds, d.BreathPerShot, d.BreathHolding, d.ShakeGrowth)
                : (BowFeel?)null;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool? IsHeavyCrossbow(string itemId, int usage) =>
            itemId != null && Services.TryGet(out IRangedWeapons ranged) && ranged.TryGet(itemId, usage, out _, out Spanning spanning, out _, out _)
                ? spanning == Spanning.Lever || spanning == Spanning.Windlass
                : (bool?)null;

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void RegisterStrength() => Services.Register<IBlowStrength>(new PublishedStrength());

        private sealed class PublishedStrength : IBlowStrength
        {
            public bool TryGet(int agent, out float force) => Men.TryGetStrength(agent, out force);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void AskLanded()
        {
            // Fails here, and not in a battle, when the contracts module doesn't know it yet.
            GC.KeepAlive(typeof(ILandedBlows));
            Hooks.LastBlow = LastBlow;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static Landing? LastBlow(int attacker, int victim) =>
            Services.TryGet(out ILandedBlows blows) && blows.TryGetLast(attacker, victim, out bool stopped, out float damage) ? new Landing(stopped, damage) : (Landing?)null;

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void AskRiderDrag()
        {
            // Fails here, and not in a battle, when the contracts module doesn't know IRiderDrag yet.
            GC.KeepAlive(typeof(IRiderDrag));
            Hooks.DragRider = PullRider;
            Hooks.AskRiderDrag = QueryRider;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static DragAnswer? PullRider(int attacker, int rider, float seconds, float strength) =>
            Services.TryGet(out IRiderDrag drag) ? new DragAnswer(Ours(drag.Pull(attacker, rider, seconds, strength, out float progress)), progress) : (DragAnswer?)null;

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static DragAnswer? QueryRider(int attacker, int rider, float strength) =>
            Services.TryGet(out IRiderDrag drag) ? new DragAnswer(Ours(drag.Ask(attacker, rider, strength, out float progress)), progress) : (DragAnswer?)null;

        private static DragOutcome Ours(Overhaul.Contracts.RiderPull pull) =>
            pull == Overhaul.Contracts.RiderPull.NotPossible ? DragOutcome.NotPossible
            : pull == Overhaul.Contracts.RiderPull.TooFast ? DragOutcome.TooFast
            : pull == Overhaul.Contracts.RiderPull.HoldsOn ? DragOutcome.HoldsOn
            : pull == Overhaul.Contracts.RiderPull.NeedsHelp ? DragOutcome.NeedsHelp
            : pull == Overhaul.Contracts.RiderPull.Off ? DragOutcome.Off
            : DragOutcome.NotPossible;

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void AskHitsNeeded()
        {
            GC.KeepAlive(typeof(IHitsNeeded));
            Hooks.HitsNeeded = QueryHitsNeeded;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static float? QueryHitsNeeded(int attacker, int victim)
        {
            if (!Services.TryGet(out IHitsNeeded needed)) return null;
            HitsAnswer answer = needed.TryGet(attacker, victim, out float hits);
            return answer == HitsAnswer.Known ? hits : answer == HitsAnswer.NoWeapon ? float.PositiveInfinity : (float?)null;
        }

        private sealed class PublishedAim : IAim
        {
            public bool TryGetSpread(int agent, out float radians) => Aiming.TryGetSpread(agent, out radians);
        }

        /// <summary>The names are the same on both sides; the numbers needn't be.</summary>
        private sealed class PublishedIntent : IGuardIntent
        {
            public bool Set(int agent, Overhaul.Contracts.GuardIntent intent, float seconds) => SoldierGuards.Wish(agent, Ours(intent), seconds);
        }

        private static GuardIntent Ours(Overhaul.Contracts.GuardIntent intent) =>
            intent == Overhaul.Contracts.GuardIntent.DefendFirst ? GuardIntent.DefendFirst : intent == Overhaul.Contracts.GuardIntent.Threaten ? GuardIntent.Threaten
            : intent == Overhaul.Contracts.GuardIntent.Attack ? GuardIntent.Attack : GuardIntent.None;

        private sealed class PublishedFocus : IFocus
        {
            public bool Set(int agent, int enemy, Overhaul.Contracts.GuardIntent intent, bool face, float seconds) => SoldierGuards.Focus(agent, enemy, Ours(intent), face, seconds);
            public void Clear(int agent) => SoldierGuards.Unfocus(agent);
        }

        /// <summary>Silent while stamina is turned down.</summary>
        private sealed class PublishedBursts : IBursts
        {
            private readonly System.Collections.Generic.Dictionary<Action<int, int, BlowEnd>, Action<int, int, BlowEnding>> _passed = new System.Collections.Generic.Dictionary<Action<int, int, BlowEnd>, Action<int, int, BlowEnding>>();

            public bool TryGetGuardWear(int agent, out float wear) => Blows.TryGetGuardWear(agent, out wear);
            public bool TryGetBlowWear(int attacker, int victim, out float wear) => Blows.TryGetBlowWear(attacker, victim, out wear);
            public bool TryGetGoodBlows(int agent, out int blows) => Blows.TryGetGoodBlows(agent, out blows);

            public event Action<int, int, BlowEnd> BlowEnded
            {
                add
                {
                    if (value == null) return;
                    lock (_passed)
                    {
                        if (_passed.ContainsKey(value)) return;
                        Blows.BlowEnded += _passed[value] = (attacker, victim, how) => value(attacker, victim, (BlowEnd)(int)how);
                    }
                }
                remove
                {
                    if (value == null) return;
                    lock (_passed)
                    {
                        if (!_passed.TryGetValue(value, out var passed)) return;
                        _passed.Remove(value);
                        Blows.BlowEnded -= passed;
                    }
                }
            }
        }

        private sealed class PublishedStepIn : IStepIn
        {
            public bool TryGet(int agent, out float stepM, out float endsAtM) => StepAttacks.TryGet(agent, out stepM, out endsAtM);
        }

        /// <summary>Refuses everything while Choices.SoldiersStepAttack is off.</summary>
        private sealed class PublishedStepAttack : IStepAttack
        {
            public bool TryStart(int agent, int enemy) => StepAttacks.TryStart(agent, enemy);
        }

        private sealed class PublishedSprint : ISprint
        {
            public bool TryStart(int agent, float seconds) => Sprints.TryStart(agent, seconds);
            public void Stop(int agent) => Sprints.Stop(agent);
        }

        private sealed class PublishedDefence : IHitDefence
        {
            public bool TryGetDefence(int attackerAgent, int victimAgent, out HitDefence defence)
            {
                bool known = Guards.TryGet(attackerAgent, victimAgent, out Defence ours, out _);
                defence = (HitDefence)(int)ours;
                return known;
            }

            public bool TryGetStrain(int attackerAgent, int victimAgent, out float strain) => Guards.TryGet(attackerAgent, victimAgent, out _, out strain);
        }

        /// <summary>Silent while stamina is turned down.</summary>
        private sealed class PublishedReadiness : IReadiness
        {
            public event Action<int, float> Opened { add => Men.OpenedHimself += value; remove => Men.OpenedHimself -= value; }

            public bool TryGet(int agent, out Readiness state)
            {
                bool known = Men.TryGetOpening(agent, out float open, out float guard);
                Men.TryGetStamina(agent, out float breath, out _, out _);
                state = new Readiness(open, guard, breath);
                return known;
            }
        }

        /// <summary>Silent while stamina is turned down.</summary>
        private sealed class PublishedExhaustion : IExhaustion
        {
            public bool TryGet(int agent, out Overhaul.Contracts.Exhaustion state)
            {
                bool known = Men.TryGetStamina(agent, out float breath, out float cap, out float tired);
                state = new Overhaul.Contracts.Exhaustion(breath, cap, tired);
                return known;
            }
        }

        /// <summary>Refuses everything while grapples are turned off.</summary>
        private sealed class PublishedGrapples : IGrapples
        {
            public event Action<int, int> Disarmed { add => Grappling.Disarmed += value; remove => Grappling.Disarmed -= value; }
            public float ReachM => Grabs.From(Choices.SoldiersLunge);
            public bool TryStart(int agent, int enemy) => Grappling.TryStart(agent, enemy);
            public bool TryGetPartner(int agent, out int partner) => Grappling.TryGetPartner(agent, out partner);
            public float ThrowChance(int agent, int enemy) => Grappling.ThrowChance(agent, enemy);
            public float DisarmChance(int agent, int enemy) => Grappling.DisarmChance(agent, enemy);
            public bool IsStriking(int agent) => Grappling.IsStriking(agent);
            public bool IsSeizer(int agent) => Grappling.IsSeizer(agent);

            public bool TryMove(int agent, HoldMove move)
            {
                switch (move)
                {
                    case HoldMove.PushOff: return Grappling.TryMove(agent, HoldAct.Push);
                    case HoldMove.PullIn: return Grappling.TryMove(agent, HoldAct.Pull);
                    case HoldMove.Throw: return Grappling.TryMove(agent, HoldAct.Throw);
                    case HoldMove.Attack: return Grappling.TryMove(agent, HoldAct.Blow);
                    case HoldMove.LetGo: return Grappling.TryMove(agent, HoldAct.LetGo);
                    case HoldMove.Defend: return Grappling.TryMove(agent, HoldAct.None);
                    default: return false;
                }
            }
        }

        private sealed class PublishedCommitment : ICommitment
        {
            public bool TryGet(int agent, out AttackTimes times)
            {
                bool known = Men.TryGetTimes(agent, out float windUpSwing, out float windUpStab, out float lockedSwing, out float lockedStab);
                times = new AttackTimes(windUpSwing, windUpStab, lockedSwing, lockedStab);
                return known;
            }
        }

        private sealed class PublishedPace : ICombatPace
        {
            public bool TryGet(int agent, out CombatPace pace)
            {
                bool changed = Exertion.TryGetPace(agent, out Pace ours);
                pace = changed ? new CombatPace(ours.Move, ours.Swing, ours.Guard) : new CombatPace(1f, 1f, 1f);
                return changed;
            }
        }
    }
}
