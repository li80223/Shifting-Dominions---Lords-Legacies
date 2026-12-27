using System;
using System.Collections.Generic;

// Shared shapes only: no game types, no game logic. Owned by the manager session; ask it for changes.
// Draft 3 (2026-12-24). A type here is only a shape: MODULES.md says which are published and read so far. Core modules publish and use these through Services, so each still works when the others are missing.
namespace Overhaul.Contracts
{
    /// <summary>Where a module offers a contract to the others. Always handle "not there": every module must work alone.</summary>
    public static class Services
    {
        private static readonly object Gate = new object();
        private static volatile Dictionary<Type, object> _all = new Dictionary<Type, object>();

        public static void Register<T>(T service) where T : class
        {
            if (service == null) throw new ArgumentNullException(nameof(service));
            lock (Gate) _all = new Dictionary<Type, object>(_all) { [typeof(T)] = service };
        }

        public static void Unregister<T>() where T : class
        {
            lock (Gate) { var next = new Dictionary<Type, object>(_all); next.Remove(typeof(T)); _all = next; }
        }

        /// <summary>Safe on any thread.</summary>
        public static bool TryGet<T>(out T service) where T : class
        {
            service = _all.TryGetValue(typeof(T), out object found) ? (T)found : null;
            return service != null;
        }
    }

    // ---- A hit: Combat -> Damage ----

    public enum HitDefence { Open, Blocked, Parried, Overpowered }

    /// <summary>
    /// What Combat adds to a hit the engine reports. Soldiers are identified by their mission agent index.
    /// Combat decides whether a guard holds; Damage decides what a blow that broke through still does.
    /// Both methods are called from several threads at once, and must forget an attack once it is over.
    /// </summary>
    public interface IHitDefence
    {
        /// <summary>How the victim met the attack now landing; false when Combat has nothing to say about it.</summary>
        bool TryGetDefence(int attackerAgent, int victimAgent, out HitDefence defence);

        /// <summary>The attack's load divided by the guard's strength, for the same attack. 1 = the guard only just holds.</summary>
        bool TryGetStrain(int attackerAgent, int victimAgent, out float strain);
    }

    // ---- Sprint and breath: Combat -> Damage, which owns the soldiers' stats ----

    /// <summary>
    /// What Combat changes about a soldier right now. Damage multiplies its stats by it, after its own injuries.
    /// Read whenever the game works out a soldier's stats, possibly on several threads. Combat asks the game to do so
    /// (Agent.UpdateAgentProperties) after a change.
    /// </summary>
    public interface ICombatPace
    {
        /// <summary>False when the soldier's stats are unchanged.</summary>
        bool TryGet(int agent, out CombatPace pace);
    }

    /// <summary>Multipliers; 1 = unchanged.</summary>
    public readonly struct CombatPace
    {
        public readonly float MoveSpeed, SwingSpeed, GuardSpeed;

        public CombatPace(float moveSpeed, float swingSpeed, float guardSpeed)
        {
            MoveSpeed = moveSpeed; SwingSpeed = swingSpeed; GuardSpeed = guardSpeed;
        }
    }

    // ---- A knock-down without a wound: Damage, for Combat's pushes ----

    /// <summary>Damage makes the man fall, so that it is never mistaken for a hit. Main thread only.</summary>
    public interface IKnockDowns
    {
        /// <summary>False, and nothing happens, when he can't fall now: already down, disabled, mounted or out of the fight.</summary>
        bool TryKnockDown(int victimAgent, int byAgent, float seconds);
    }

    /// <summary>Why a man is on the ground. More reasons may come: treat an unknown one like KnockedDown.</summary>
    public enum FallReason
    {
        /// <summary>He isn't, or he is out of the fight.</summary>
        None,
        /// <summary>Run into, kicked or ridden down: a light fall, soon over.</summary>
        Pushed,
        /// <summary>Thrown in a grapple or pulled off his horse.</summary>
        Thrown,
        /// <summary>By a blow.</summary>
        KnockedDown,
        /// <summary>Held down by another man, or hurt inside: he can't get up by himself.</summary>
        Helpless
    }

    /// <summary>A man on the ground at this moment.</summary>
    public readonly struct Fallen
    {
        public readonly FallReason Reason;
        /// <summary>Seconds until he starts to get up by himself; while he rises, seconds until he can act again (an estimate). For a man who is held down this is only his own time; the hold may last longer.</summary>
        public readonly float SecondsLeft;
        /// <summary>He is getting up, by himself or early. Early, he is wide open until he stands.</summary>
        public readonly bool Rising;
        /// <summary>He may get up early now, and later cover himself or roll. False while he is still falling, helpless, or getting up.</summary>
        public readonly bool MayAct;
        public bool IsDown => Reason != FallReason.None;

        public Fallen(FallReason reason, float secondsLeft, bool rising, bool mayAct)
        {
            Reason = reason; SecondsLeft = secondsLeft; Rising = rising; MayAct = mayAct;
        }
    }

    /// <summary>Damage -> Combat, Battle AI. The same for the player and soldiers. Of from any thread, everything else on the main thread.</summary>
    public interface IFallen
    {
        /// <summary>Cheap and without garbage: fine for every man several times a second. The default value, not down, for a man nothing has happened to.</summary>
        Fallen Of(int agent);

        /// <summary>Makes a man fall without a wound, like IKnockDowns, and Damage knows why and decides how long. False, and nothing happens, when he can't fall now: down already, mounted, out of the fight, or safe for a moment after two falls in a row.</summary>
        /// <param name="reason">Pushed or Thrown.</param>
        bool TryBringDown(int victimAgent, int byAgent, FallReason reason);

        /// <summary>He gets up now. Combat takes the breath only when this returns true. False: he can't now (MayAct is false).</summary>
        bool TryRise(int agent);
    }

    /// <summary>Combat -> Damage. Can this man get up early by a choice of his own? Only then he lies for the new, longer time. Nobody registers this, or it says no: the times stay as they are today. Main thread only.</summary>
    public interface IFallenChoices
    {
        bool Has(int agent);
    }

    public enum HitsAnswer
    {
        /// <summary>One of the two is unknown, out of the fight or can't be hurt now, or the attacker rides: then his speed decides.</summary>
        CannotSay,
        /// <summary>His hand is empty, or holds nothing to strike with, such as a bow.</summary>
        NoWeapon,
        Known
    }

    /// <summary>Damage -> Combat, Battle AI. Before a blow: can this man hurt that one at all, as he stands now? The same for player and soldiers. Changes nothing. Main thread only.</summary>
    public interface IHitsNeeded
    {
        /// <param name="hits">About how many clean hits with all their force he needs to put him down or out, with the better of his weapon's swing and stab as he holds it now: 1 to 100, and 100 means as good as never. Armour and its damage, health, wounds, lying down, how open he is at this moment and the distance count. Tiredness of the attacker, shields, guards, perks and difficulty don't. 0 unless the answer is Known.</param>
        HitsAnswer TryGet(int attackerAgent, int victimAgent, out float hits);
    }

    /// <summary>What came of a moment of pulling at a rider.</summary>
    public enum RiderPull
    {
        /// <summary>Never as things are: he is no rider, one of the two is out of the fight or can't be hurt, or the man who pulls sits on a horse himself or has no strength. Let go.</summary>
        NotPossible,
        /// <summary>His horse is too fast now; nothing was pulled. When it is slow again it can go on.</summary>
        TooFast,
        /// <summary>He still sits, and those who pull at him now will get him off if they go on.</summary>
        HoldsOn,
        /// <summary>He still sits, and those who pull at him now are too weak for him however long they go on. More men can do it.</summary>
        NeedsHelp,
        /// <summary>He comes off with this pull and lies on the ground.</summary>
        Off
    }

    /// <summary>Damage -> Combat, Battle AI. A man on foot pulls a rider down with his hands. The same for player and soldiers. Main thread only.</summary>
    public interface IRiderDrag
    {
        /// <summary>
        /// Call it at every tick while he holds on. Several men at one rider add up. The rider resists by his riding and the weight of his armour,
        /// and settles again when nobody pulls. Letting go, also after a hit on the man who pulls, is the caller's: he just stops calling.
        /// </summary>
        /// <param name="seconds">Since the last call for this man. More than 0.25 counts as 0.25.</param>
        /// <param name="strength">How hard he pulls: 1 = an average man with all his breath, at most 2. The caller counts his strength and breath; Damage counts his wounds.</param>
        /// <param name="progress">How near the rider is to falling: 0 = firm, 1 = he is off. Blows that shook him count too, and it can fall again.</param>
        RiderPull Pull(int attackerAgent, int riderAgent, float seconds, float strength, out float progress);

        /// <summary>Whether it is worth beginning, without pulling. HoldsOn or NeedsHelp: he can take hold. Never Off.</summary>
        RiderPull Ask(int attackerAgent, int riderAgent, float strength, out float progress);
    }

    // ---- Archery: Combat -> Damage, which owns the soldiers' stats ----

    /// <summary>How far a soldier's shots stray. Any thread. For the player it says 0 while his visible aim already moves.</summary>
    public interface IAim
    {
        /// <summary>
        /// Skill, draw weight, riding and wounds are all in it, so Damage drops its own rise for a weak arm.
        /// False: keep the game's own aim.
        /// </summary>
        bool TryGetSpread(int agent, out float radians);
    }

    // ---- Stabs in a hold: Damage, for Combat's grapples ----

    public enum HoldTarget { Face, Neck, Chest, Belly, Arm }

    /// <summary>
    /// A stab that got through in a hold. Combat says that it landed and where, Damage alone what it does, with the weapon in the
    /// attacker's hand. Main thread only. Only needed if the engine's own quick stab doesn't work that close.
    /// </summary>
    public interface IHoldHits
    {
        /// <summary>False, and nothing happens, when the weapon is too long to stab with here or the man can't be hurt.</summary>
        bool TryStab(int victimAgent, int attackerAgent, HoldTarget target);
    }

    /// <summary>
    /// The same for a short swing in a hold. Like TryStab a fallback, unused if the engine's own attack works at 0.5 m. Main thread only.
    /// </summary>
    public interface IHoldSwings
    {
        /// <summary>False when nothing happened.</summary>
        bool TrySwing(int victimAgent, int attackerAgent, HoldTarget target);
    }

    // ---- An injury state: Damage -> Combat, Battle AI, Auto-resolve ----

    [Flags]
    public enum Injury { None = 0, KnockedDown = 1, Bleeding = 2, WeakArm = 4, WeakLeg = 8, Internal = 16, Unconscious = 32 }

    public interface IInjuries
    {
        /// <summary>Still answers for a man who fell, until the mission ends.</summary>
        Injury Of(int agent);

        /// <summary>1 = unhurt, 0 = can't fight. For movement and weapon handling.</summary>
        float Fitness(int agent);

        /// <summary>Agent, what it had, what it has now. Raised on the mission's main thread.</summary>
        event Action<int, Injury, Injury> Changed;
    }

    // ---- A weapon's physical stats: Gear -> Damage, Combat, Auto-resolve ----

    /// <summary>Until Gear exists, Damage registers an implementation worked out from the game's own items.</summary>
    public interface IWeaponPhysics
    {
        /// <summary>A plain piece, as new. usage: which of the item's uses, in the game's order; the first is 0.</summary>
        bool TryGet(string itemId, int usage, out WeaponPhysics stats);

        /// <summary>
        /// The piece this man carries in this slot (the game's EquipmentIndex, 0 to 4), with its workmanship, which shows in Quality
        /// only and can take it outside 0 to 1. Condition is 1 until wear exists. Any thread. False when the man, slot or use is
        /// unknown, also from the moment he picks up, drops or loses a weapon until the next step of the battle: fall back on
        /// TryGet then.
        /// </summary>
        bool TryGetCarried(int agent, int slot, int usage, out WeaponPhysics stats);
    }

    public readonly struct WeaponPhysics
    {
        public readonly float WeightKg, LengthM;
        /// <summary>0 = all the weight in the hand, 1 = all of it at the tip.</summary>
        public readonly float Balance;
        /// <summary>0 = crude, 1 = the best plain work. TryGet stays within that; a carried piece can lie below 0 or above 1.</summary>
        public readonly float Quality;
        /// <summary>1 = as new, 0 = broken.</summary>
        public readonly float Condition;

        public WeaponPhysics(float weightKg, float lengthM, float balance, float quality, float condition)
        {
            WeightKg = weightKg; LengthM = lengthM; Balance = balance; Quality = quality; Condition = condition;
        }
    }

    // ---- Bows, crossbows and arrows: Gear -> Combat, Damage ----
    // First version, 2026-12-24: Combat and Damage haven't confirmed it.

    /// <summary>How a crossbow is spanned. None = a bow, drawn by the arm.</summary>
    public enum Spanning { None, Hand, Lever, Windlass }

    /// <summary>Bows, crossbows and arrows. Any thread. False for anything else.</summary>
    public interface IRangedWeapons
    {
        /// <summary>What the weapon is, whoever holds it. drawKg: force at full draw.</summary>
        bool TryGet(string itemId, int usage, out float drawKg, out Spanning spanning, out bool reloadWalking, out bool reloadMounted);
        /// <summary>
        /// What a man makes of it. skill: 0 to about 330 with that weapon, as in FighterSkill; strength: his branch, 0 to 1. The result already includes it, so
        /// nobody applies strength to bows a second time.
        /// </summary>
        bool TryGetDraw(string itemId, int usage, float skill, float strength, out BowDraw draw);
        /// <summary>Multipliers for an arrow or bolt; 1 = plain. On sharpness, and on the wound of what gets through.</summary>
        bool TryGetArrow(string itemId, out float sharpness, out float wound);
    }

    /// <summary>Factors on the game's own speeds for a man with a bow or crossbow; 1 = unchanged. Any thread. False for anything else.</summary>
    public interface IRangedPace
    {
        /// <summary>
        /// skill: 0 to 330 with that weapon; strength: his branch, 0 to 1 (0 if unknown). arrowSpeed already includes BowDraw.Power, so
        /// never apply both. reloadSpeed leaves skill out, because the game already counts it.
        /// </summary>
        bool TryGetPace(string itemId, int usage, float skill, float strength, out float arrowSpeed, out float drawSpeed, out float reloadSpeed);
    }

    public readonly struct BowDraw
    {
        /// <summary>Share of the full energy his arrows get, 0 to 1.</summary>
        public readonly float Power;
        /// <summary>From one shot until the next is ready, without aiming.</summary>
        public readonly float ReadySeconds;
        /// <summary>Of 100: for getting ready once, and for each second at full draw.</summary>
        public readonly float BreathPerShot, BreathHolding;
        /// <summary>How long the steady moment lasts. Shake: a factor for how well the bow fits the man (1 = at the limit of his strength), not the size of his shake; whoever aims sets that by skill and multiplies. ShakeGrowth: after the steady moment the factor is Shake * (1 + ShakeGrowth * seconds), at most 5.</summary>
        public readonly float SteadySeconds, Shake, ShakeGrowth;

        public BowDraw(float power, float readySeconds, float breathPerShot, float breathHolding, float steadySeconds, float shake, float shakeGrowth)
        {
            Power = power; ReadySeconds = readySeconds; BreathPerShot = breathPerShot; BreathHolding = breathHolding;
            SteadySeconds = steadySeconds; Shake = shake; ShakeGrowth = shakeGrowth;
        }
    }

    // ---- What a piece of armour is made of: Gear -> Damage, Auto-resolve ----

    /// <summary>
    /// What Gear says a piece is made of. Scale covers lamellar and brigandine; Plate is solid; ScaleOverMail is both layers.
    /// New kinds go at the end. Treat one you don't know as not listed.
    /// </summary>
    public enum ArmourKind { Cloth, Leather, Mail, Scale, Plate, ScaleOverMail }

    /// <summary>Corrections to the material in the game's files, for a few clearly misjudged pieces.</summary>
    public interface IArmourMaterials
    {
        /// <summary>
        /// True only for a listed piece; for all others go by the game's material. The answer is final: Plate means solid plate, on
        /// body and shoulders too, and isn't to be taken for scale. itemId is the plain item's id, without a modifier. Any thread.
        /// </summary>
        bool TryGet(string itemId, out ArmourKind material);
    }

    /// <summary>The spots of a man's armour. Same order as Damage's body parts.</summary>
    public enum ArmourSpot { Head, Neck, Chest, Abdomen, Shoulders, Arms, Legs }

    /// <summary>How a piece gives way. Damage decides from it what a broken spot still does.</summary>
    public enum ArmourFailure { Cuts, RingsTorn, PlatesLost, Dents }

    /// <summary>What one kind of force does to a spot. Loss from one blow = (force - StartsAtJ) / TakesJ, never below 0.</summary>
    public readonly struct ArmourLimit
    {
        /// <summary>Joules that do nothing, however often.</summary>
        public readonly float StartsAtJ;
        /// <summary>Joules above that, added up over all blows, that ruin the spot. Above 0; float.PositiveInfinity = never.</summary>
        public readonly float TakesJ;
        public ArmourLimit(float startsAtJ, float takesJ) { StartsAtJ = startsAtJ; TakesJ = takesJ; }
    }

    /// <summary>One spot of one piece, quality and weight included. Fixed for the battle.</summary>
    public readonly struct ArmourToughness
    {
        public readonly ArmourLimit Edge, Point, Blunt;
        public readonly ArmourFailure Fails;
        /// <summary>Share of its protection a ruined spot keeps, 0 to 1. The mail under lost scales, for example.</summary>
        public readonly float Keeps;
        /// <summary>1 = as new, 0 = ruined.</summary>
        public readonly float StartCondition;

        public ArmourToughness(ArmourLimit edge, ArmourLimit point, ArmourLimit blunt, ArmourFailure fails, float keeps, float startCondition = 1)
        {
            Edge = edge; Point = point; Blunt = blunt; Fails = fails; Keeps = keeps; StartCondition = startCondition;
        }
    }

    /// <summary>One spot of one piece on one man.</summary>
    public readonly struct ArmourCondition
    {
        /// <summary>The game's EquipmentIndex of the piece.</summary>
        public readonly int Slot;
        public readonly string ItemId;
        public readonly ArmourSpot Spot;
        /// <summary>1 = as new, 0 = ruined.</summary>
        public readonly float Condition;
        public ArmourCondition(int slot, string itemId, ArmourSpot spot, float condition)
        {
            Slot = slot; ItemId = itemId; Spot = spot; Condition = condition;
        }
    }

    /// <summary>Gear -> Damage.</summary>
    public interface IArmourToughness
    {
        /// <summary>Asked once per man, piece and spot, when Damage first needs his armour. False: Damage uses its own table. Any thread.</summary>
        bool TryGet(int agent, int slot, string itemId, ArmourSpot spot, out ArmourToughness toughness);
    }

    /// <summary>Damage -> Gear.</summary>
    public interface IArmourWorn
    {
        /// <summary>
        /// Once per man, when he falls, leaves or the battle ends, while his agent is still known. Only spots that lost something in this battle; no call when none did. Main thread.
        /// </summary>
        event System.Action<int, System.Collections.Generic.IReadOnlyList<ArmourCondition>> Worn;
    }

    // ---- A unit: Units -> Battle AI, Auto-resolve, Gear, Technology ----

    /// <summary>A lasting body of men inside a party, with its own identity. The game itself only counts men per troop type.</summary>
    public interface IUnitInfo
    {
        string Id { get; }
        string Name { get; }
        string PartyId { get; }
        string CultureId { get; }
        string TroopId { get; }
        int Men { get; }
        int FullStrength { get; }
        /// <summary>0 = raw, 1 = the best trained. Better units keep to the plan.</summary>
        float Training { get; }
        int GearTier { get; }
    }

    public interface IUnits
    {
        IReadOnlyList<IUnitInfo> InParty(string partyId);
        /// <summary>The unit a soldier in the current battle belongs to, or null.</summary>
        IUnitInfo OfAgent(int agent);
    }

    /// <summary>What IUnits leaves out. Published beside it, by the same module. Main thread.</summary>
    public interface IUnitChanges
    {
        /// <summary>
        /// From unit, to unit, men: at a split, a merge, a promotion of part of a unit, or when men of a unit turn up in another party.
        /// Not when a whole unit moves or is promoted: it keeps its id. Raised after the change, so Men is already the new count; one
        /// change can bring several moves, all told once all are done, so keep your own count of arms per unit. After a merge the first
        /// unit may be gone. If both units are there and their TroopId differs, it was a promotion: the men have what
        /// TryEquip(from unit, new troop, men) gave them just before. If nobody asked TryEquip (the game promotes lords' troops itself),
        /// or the troop is the same, they take an even share.
        /// </summary>
        event Action<string, string, int> MenMoved;
        /// <summary>How many of the unit's men are wounded. False when the unit isn't known.</summary>
        bool TryGetWounded(string unitId, out int wounded);
    }

    // ---- What a fighter can do right now: Combat -> Battle AI ----

    /// <summary>How well a soldier can answer right now. Any thread.</summary>
    public interface IReadiness
    {
        /// <summary>False when Combat has nothing to say about him.</summary>
        bool TryGet(int agent, out Readiness state);
        /// <summary>
        /// A man opens himself, and for about how many seconds: he lets go of an attack, misses, times a parry badly, is parried or is
        /// hit. Seconds he still counts as open to a harder hit. After a failed block this can run up to 0.75 s longer than he is
        /// helpless, so he may already block again. Main thread, at most one tick late.
        /// </summary>
        event Action<int, float> Opened;
    }

    public readonly struct Readiness
    {
        /// <summary>
        /// Seconds he still counts as open to a harder hit. After a failed block this can run up to 0.75 s longer than he is helpless,
        /// so he may already block again. Causes: locked in a swing or stab, after a badly timed parry, staggered, or his guard is
        /// moving. 0 = ready. An estimate during a swing or after a hit.
        /// </summary>
        public readonly float OpenSeconds;
        /// <summary>Seconds his weapon in hand needs from one guard to another.</summary>
        public readonly float GuardSeconds;
        /// <summary>0 = winded, 1 = fresh. Soldiers tire too.</summary>
        public readonly float Breath;

        public Readiness(float openSeconds, float guardSeconds, float breath)
        {
            OpenSeconds = openSeconds; GuardSeconds = guardSeconds; Breath = breath;
        }
    }

    /// <summary>How tired a man is, in this battle. Any thread.</summary>
    public interface IExhaustion
    {
        /// <summary>False when Combat has nothing to say about him.</summary>
        bool TryGet(int agent, out Exhaustion state);
    }

    public readonly struct Exhaustion
    {
        /// <summary>0 to 1 of a fresh man. Cap is how far his breath can still come back in this battle.</summary>
        public readonly float Breath, Cap;
        /// <summary>0 = not exhausted, 1 = completely.</summary>
        public readonly float Tired;

        public Exhaustion(float breath, float cap, float tired)
        {
            Breath = breath; Cap = cap; Tired = tired;
        }
    }

    /// <summary>The step a man takes with his blow when he moves towards an enemy just out of reach. Main thread.</summary>
    public interface IStepIn
    {
        /// <summary>
        /// False: no step for him now (level too low, setting off, mounted, no melee weapon). stepM: the longest step he can take now,
        /// shorter when exhausted. endsAtM: middle to middle, where the step ends with the weapon in his hand; he never steps closer.
        /// A blow started from up to endsAtM + stepM gets the step.
        /// </summary>
        bool TryGet(int agent, out float stepM, out float endsAtM);
    }

    /// <summary>What an attack costs a soldier in time, with the weapon in his hand. Any thread.</summary>
    public interface ICommitment
    {
        /// <summary>False when Combat has nothing to say about him.</summary>
        bool TryGet(int agent, out AttackTimes times);
    }

    /// <summary>Seconds. An attack his weapon can't make has 0 in both of its figures.</summary>
    public readonly struct AttackTimes
    {
        /// <summary>Until the attack can be let go. His aim can still move.</summary>
        public readonly float WindUpSwing, WindUpStab;
        /// <summary>Recovery after a miss. The swing or stab itself comes on top; its length is the engine's.</summary>
        public readonly float LockedSwing, LockedStab;

        public AttackTimes(float windUpSwing, float windUpStab, float lockedSwing, float lockedStab)
        {
            WindUpSwing = windUpSwing; WindUpStab = windUpStab; LockedSwing = lockedSwing; LockedStab = lockedStab;
        }
    }

    // ---- Orders to a fighter's body: Battle AI says when, Combat does it ----

    /// <summary>Main thread only.</summary>
    public interface ISprint
    {
        /// <summary>
        /// Renew every 0.25 to 0.5 s; it runs out by itself. False: level too low, mounted, down, or held by Combat. Exhaustion is no
        /// reason to refuse; he just gains less.
        /// </summary>
        bool TryStart(int agent, float seconds);
        void Stop(int agent);
    }

    /// <summary>Combat starts a soldier's blow and carries him into reach with it. Main thread.</summary>
    public interface IStepAttack
    {
        /// <summary>False: refused, or switched off. The blow comes after his usual wind-up.</summary>
        bool TryStart(int agent, int enemy);
    }

    public enum BlowEnd { Missed, Hit, Blocked, Parried, GuardBroken }

    /// <summary>
    /// What a man needs to know to choose a burst of blows. The questions: any thread, false below the test level or for an unknown man.
    /// The event: main thread.
    /// </summary>
    public interface IBursts
    {
        /// <summary>How worn his guard is: 0 fresh, 1 it breaks. Falls again when nobody strikes it for a while.</summary>
        bool TryGetGuardWear(int agent, out float wear);
        /// <summary>What one full blow of the attacker, stopped by the victim's held guard, would add now. 1 or more goes straight through.</summary>
        bool TryGetBlowWear(int attacker, int victim, out float wear);
        /// <summary>Blows he can still let go, with the weapon in his hand, before he is clearly slower.</summary>
        bool TryGetGoodBlows(int agent, out int blows);
        /// <summary>Attacker, victim or -1, and how his blow ended. Told in the tick after it happened.</summary>
        event Action<int, int, BlowEnd> BlowEnded;
    }

    /// <summary>What a soldier should lean towards for the next moments.</summary>
    public enum GuardIntent
    {
        /// <summary>Combat decides alone.</summary>
        None,
        /// <summary>Guards when threatened, starts no attack.</summary>
        DefendFirst,
        /// <summary>Guards, attacks only at an opening.</summary>
        Threaten,
        /// <summary>A blow comes before his guard.</summary>
        Attack
    }

    /// <summary>
    /// A hint for how a soldier should fight for the next moments. Main thread. It runs out after the given seconds, 2 at most.
    /// False: Combat can't steer him now. A blow he has already begun is finished.
    /// </summary>
    public interface IGuardIntent
    {
        bool Set(int agent, GuardIntent intent, float seconds);
    }

    /// <summary>Whom a soldier fights for the next moments, and how. Main thread. While it runs, its intent replaces the one from IGuardIntent.</summary>
    public interface IFocus
    {
        /// <summary>
        /// Runs out after the given seconds, 2 at most. False: he can't be steered now. Attack: he may swing at that enemy only.
        /// Threaten: the same, and only when that enemy is open. DefendFirst: no swing. Kicks and bashes are off with DefendFirst, and
        /// with Threaten until the enemy is open. face: turn to him, except in a blow, in a hold, or against a blow from the side.
        /// </summary>
        bool Set(int agent, int enemy, GuardIntent intent, bool face, float seconds);
        /// <summary>Ends it at once.</summary>
        void Clear(int agent);
    }

    /// <summary>Who may act first after a stopped blow. Any thread.</summary>
    public interface IInitiative
    {
        /// <summary>False: nobody has it over anybody here, or Combat has nothing to say about him.</summary>
        bool TryGet(int agent, out Initiative state);
    }

    public readonly struct Initiative
    {
        /// <summary>The other man of the two.</summary>
        public readonly int Opponent;
        /// <summary>True: this man has it. False: his own blow was stopped, and he can't begin another yet. He can still block.</summary>
        public readonly bool Has;
        /// <summary>Seconds until the man whose blow was stopped can begin one.</summary>
        public readonly float Seconds;
        /// <summary>It was a parry, not a plain timed block.</summary>
        public readonly bool Parried;

        public Initiative(int opponent, bool has, float seconds, bool parried)
        {
            Opponent = opponent; Has = has; Seconds = seconds; Parried = parried;
        }
    }

    /// <summary>
    /// How strong the blow is that this man has let go: a share of its energy, 0 to 1. Fixed at the release, from the breath he had
    /// before paying for it. Damage multiplies melee swings and stabs by it once, before armour; not shots or couched lances.
    /// False: count it as 1. Any thread.
    /// </summary>
    public interface IBlowStrength
    {
        bool TryGet(int agent, out float force);
    }

    /// <summary>
    /// What the blow by hand that has just landed did, by Damage's own rules. Ask in OnMeleeHit or OnAgentHit of that same blow: the
    /// answer is there from before either of them, and holds only for that moment of the battle, so an earlier blow is never mistaken for it.
    /// Any thread.
    /// </summary>
    public interface ILandedBlows
    {
        /// <summary>
        /// False: Damage didn't work this blow out (a shot, couched lance, kick, bash, horse, a guard or shield that held), or its moment is over.
        /// </summary>
        /// <param name="stopped">Armour kept the edge or point from making any wound, whatever the bruise. Never for a blunt weapon or a hit with the shaft.</param>
        /// <param name="damage">Health the blow takes before the game's difficulty setting and its rounding.</param>
        bool TryGetLast(int attackerAgent, int victimAgent, out bool stopped, out float damage);
    }

    public enum HoldMove
    {
        /// <summary>Gives him ground, and gets free of him when kept up.</summary>
        PushOff,
        /// <summary>Keeps him close and pulls him along.</summary>
        PullIn,
        Throw,
        /// <summary>The weapon's own attack in a hold: a stab or a short swing.</summary>
        Attack,
        /// <summary>Only for the man who took hold.</summary>
        LetGo,
        /// <summary>Stops pushing, pulling or striking and only parries.</summary>
        Defend
    }

    /// <summary>
    /// Grapples between two men on foot. Combat decides how they go, and counters for a soldier who is seized. Main thread only.
    /// </summary>
    public interface IGrapples
    {
        /// <summary>How far a man can seize, in metres from middle to middle.</summary>
        float ReachM { get; }
        /// <summary>He reaches for this enemy, a committed attack. False, and nothing happens, when he can't now.</summary>
        bool TryStart(int agent, int enemy);
        /// <summary>The other man of a hold. True from the moment the hands close, also while the other can still slip out.</summary>
        bool TryGetPartner(int agent, out int partner);
        /// <summary>
        /// His next move in a hold. PushOff, PullIn and Attack go on until his next move or the end of the hold; Throw happens once.
        /// False when he is in none, while the hands are still closing, when he can't make it now, and for LetGo from the man who is held.
        /// </summary>
        bool TryMove(int agent, HoldMove move);
        /// <summary>
        /// 0 to 1: the chance that he would throw this enemy now, in a hold or not. For soldiers outside a hold, breath counts as
        /// full, less when wounded.
        /// </summary>
        float ThrowChance(int agent, int enemy);
        /// <summary>
        /// 0 to 1: the chance that agent loses his weapon to enemy when a parry can take it: today only the parry that breaks the hold.
        /// For the chance that enemy loses his, swap the two. 0 when disarming is off. Outside a hold, breath counts as in ThrowChance.
        /// </summary>
        float DisarmChance(int agent, int enemy);
        /// <summary>A blow of his is on its way: from its start until it lands, not between two blows. False during a throw.</summary>
        bool IsStriking(int agent);
        /// <summary>He is the one who took hold. True from the moment the hands close, like TryGetPartner. False for the man who is held, and outside a hold.</summary>
        bool IsSeizer(int agent);
        /// <summary>
        /// Who lost his weapon, and to whom. Only in a hold. Raised on the main thread once the weapon has left his hand. The hold may be
        /// over by then, so don't ask TryGetPartner.
        /// </summary>
        event Action<int, int> Disarmed;
    }

    // ---- Where and how a battle is fought: Map -> Battle AI, Auto-resolve, Combat ----

    public enum BattleGround { Open, Forest, Crossing, Village }

    /// <summary>In a pursuit one side flees and no longer strikes; the game decides which.</summary>
    public enum BattleStage { Skirmish, Main, Pursuit }

    public enum BattleSide { None, Defender, Attacker }

    /// <summary>For played and simulated battles. Any thread. Without it: open ground, the main fight, nobody surprised, all men ready.</summary>
    public interface IBattleSettings
    {
        /// <summary>
        /// The battle this party is in now. Use the setting only when this returns true. False when Map has nothing to say: then both
        /// sides are fully ready, which an empty BattleSetting does not say.
        /// </summary>
        bool TryGet(string partyId, out BattleSetting setting);
    }

    /// <summary>Never work out rounds, morale or ready shares from the level in Surprise: each has its own field.</summary>
    public readonly struct BattleSetting
    {
        /// <summary>Never null. The same through all stages, also in a pursuit into the next block: count one battle once.</summary>
        public readonly string BattleId;
        public readonly BattleGround Ground;
        public readonly BattleStage Stage;
        /// <summary>Who was caught unprepared.</summary>
        public readonly BattleSide Surprised;
        /// <summary>How badly: 0 = not at all, 1 = completely.</summary>
        public readonly float Surprise;
        /// <summary>How long it lasts, in rounds of 30 game minutes from the start of the battle. 0 when nobody is surprised.</summary>
        public readonly int SurpriseRounds;
        /// <summary>
        /// Party morale the surprised side loses, 0 to 100. Whoever runs the battle takes it off once, at the start of the battle, and
        /// never again at a later stage.
        /// </summary>
        public readonly float SurpriseMorale;
        /// <summary>
        /// Share of that side's men ready when the battle starts: above 0, 1 = all. Independent of Surprised: a long column or a
        /// landing party can be partly unready without surprise.
        /// </summary>
        public readonly float DefenderReady, AttackerReady;
        /// <summary>Who flees, in a pursuit; None there means ask the game. Always None in the other stages.</summary>
        public readonly BattleSide Fleeing;
        /// <summary>
        /// Rounds of 30 game minutes, from the start of the battle, until all of that side's men are ready; fractions allowed. 0 exactly
        /// when its Ready is 1. **Ready below 1 with 0 here means "not known":** check that first and use your own rule.
        /// Otherwise, with r = rounds already fought (0 in the first round) and start = max(0, SurpriseRounds - 1) for the Surprised
        /// side, 0 for the other, the share ready is: 1 if r >= AllReady; Ready if r is at most start; else
        /// Ready + (1 - Ready) * (r - start) / (AllReady - start).
        /// </summary>
        public readonly float DefenderAllReady, AttackerAllReady;

        /// <summary>Leaves DefenderAllReady and AttackerAllReady at 0.</summary>
        public BattleSetting(string battleId, BattleGround ground, BattleStage stage, BattleSide surprised, float surprise, int surpriseRounds,
            float surpriseMorale, float defenderReady, float attackerReady, BattleSide fleeing)
            : this(battleId, ground, stage, surprised, surprise, surpriseRounds, surpriseMorale, defenderReady, attackerReady, fleeing, 0f, 0f) { }

        public BattleSetting(string battleId, BattleGround ground, BattleStage stage, BattleSide surprised, float surprise, int surpriseRounds,
            float surpriseMorale, float defenderReady, float attackerReady, BattleSide fleeing, float defenderAllReady, float attackerAllReady)
        {
            BattleId = battleId ?? throw new ArgumentNullException(nameof(battleId));
            Ground = ground; Stage = stage; Surprised = surprised; Surprise = surprise; SurpriseRounds = surpriseRounds;
            SurpriseMorale = surpriseMorale; DefenderReady = defenderReady; AttackerReady = attackerReady; Fleeing = fleeing;
            DefenderAllReady = defenderAllReady; AttackerAllReady = attackerAllReady;
        }
    }

    // ---- One troop against another: Damage -> Auto-resolve ----

    /// <summary>
    /// What Damage's own rules give on average, for battles nobody plays, so that played and simulated losses agree. Ids are the
    /// game's troop ids. Any thread.
    /// </summary>
    public interface ITroopBlows
    {
        /// <summary>shot: with bow, crossbow or thrown weapon; otherwise hand to hand. Never waits. False when it can't say, he has no such weapon, or the figures aren't ready yet: use your own rule then and ask again later. The first question about a pair starts the work.</summary>
        bool TryGet(string strikerTroopId, string struckTroopId, bool shot, out TroopBlows blows);
    }

    /// <summary>Armour included. Hits that a guard or shield stopped don't count.</summary>
    public readonly struct TroopBlows
    {
        /// <summary>Hits it takes on average until a man is out of the fight for any reason, killed, knocked out or bled dry; at least 1, infinite when he never is.</summary>
        public readonly float ToFell;
        /// <summary>How much that differs from man to man: standard deviation / mean.</summary>
        public readonly float Spread;
        /// <summary>Always 0 from Damage 0.20.1 on: blows add up until a man goes down, so no fixed chance per hit describes it; it is in ToFell.</summary>
        public readonly float KnockOut;
        /// <summary>Share of all who fall that survive for certain: knocked out, fainted, or felled by a blunt blow.</summary>
        public readonly float Spared;

        public TroopBlows(float toFell, float spread, float knockOut, float spared)
        {
            ToFell = toFell; Spread = spread; KnockOut = knockOut; Spared = spared;
        }
    }

    // ---- Who lost the men: Auto-resolve -> Units ----

    /// <summary>How the losses of a party's last simulated battle fell on its units. Main thread.</summary>
    public interface ILossShares
    {
        /// <summary>
        /// 0 to 1: this unit's share of what its party lost of its troop type. The game itself only counts by troop type.
        /// "Lost" means gone from the roster, not wounded. False when the unit wasn't in a simulated battle, when none of its type were
        /// lost, and once the party has fought a played battle since: share them out by size then. Forget everything when a campaign
        /// ends: unit ids look like "u12", are never used twice in a campaign and survive saving, but start again in a new one.
        /// </summary>
        bool TryGet(string unitId, out float share);
    }

    // ---- Between battles: Aftermath ----

    /// <summary>Lasting injuries of heroes. Damage reads them at the start of a battle and applies them to the soldiers' stats. Main thread.</summary>
    public interface IHeroInjuries
    {
        /// <summary>Strength and speed left, 1 = unhurt, never below 0.7. False when he has no lasting injury.</summary>
        bool TryGet(string heroId, out float arms, out float legs);
    }

    /// <summary>How well the wounded are looked after, for Units' depots. Don't add a bonus of your own. Main thread.</summary>
    public interface ICare
    {
        /// <summary>Average days until a wounded man is fit again, in this party or settlement now. At least 1. Infinite while nobody recovers, for example when starving.</summary>
        float DaysToRecover(string partyOrSettlementId, bool serious);
    }

    /// <summary>What became of the wounded in battles nobody played. Published by Auto-resolve, read by Aftermath. Main thread.</summary>
    public interface ISimulatedWounds
    {
        /// <summary>Party, men lightly wounded, men seriously wounded. Once per party and battle, soldiers only, before campaign time moves on.</summary>
        event Action<string, int, int> Wounded;
    }

    /// <summary>Sickness as a state beside wounds. Campaign manager decides where it starts, Aftermath what it does to people. Main thread.</summary>
    public interface ISickness
    {
        /// <summary>severity: 0 to 1. cause is shown to the player, so it must be true. False when refused. Settlements may be refused.</summary>
        bool Start(string partyOrSettlementId, float severity, string cause);
        /// <summary>0 = none, 1 = the worst. Can be 0 while some men are still ill.</summary>
        float Severity(string partyOrSettlementId);
    }

    // ---- A unit's arms: Gear -> Units, Auto-resolve ----

    /// <summary>Needs Gear's stocks per unit, which are put off. Main thread.</summary>
    public interface IUnitArms
    {
        /// <summary>The gear tier the unit really has, and the share of its men who are fully armed, 0 to 1.</summary>
        bool TryGet(string unitId, out float tier, out float shareArmed);
        /// <summary>How many of these men could be armed as this troop now, 0 to men. Takes nothing.</summary>
        int CanEquip(string unitId, string troopId, int men);
        /// <summary>
        /// Units asks before it promotes that many men of the unit. False = not enough arms for all of them, and nothing is taken.
        /// When men is the whole unit, it keeps its id and no MenMoved follows.
        /// </summary>
        bool TryEquip(string unitId, string troopId, int men);
        /// <summary>The unit whose arms changed.</summary>
        event Action<string> Changed;
    }

    // ---- Skill with a weapon, branches and knacks: Skills -> Combat, Damage, Battle AI, Gear ----

    public enum SkillGroup { None, Blades, Blunt, Spears, Bow, Crossbow, Thrown }

    /// <summary>Small gifts from perks. Parry to Breath are applied by Combat, the rest by Damage.</summary>
    [Flags]
    public enum Knack
    {
        None = 0, Parry = 1, Sweep = 2, GuardSpeed = 4, GuardStrength = 8, GuardBreaking = 16, WindUp = 32, Recovery = 64, Breath = 128,
        Edge = 256, Gaps = 512, KnockDown = 1024, CloseReach = 2048, Saddle = 4096
    }

    public readonly struct FighterSkill
    {
        /// <summary>Of the weapon in hand, or his main one.</summary>
        public readonly SkillGroup Group;
        /// <summary>With that weapon, in the game's points, 0 to about 330, as in IRangedWeapons.</summary>
        public readonly float Skill;
        /// <summary>The branches of Athletics and Riding, 0 to 1. They only ever add. For what they do, ask Change.</summary>
        public readonly float Strength, Agility, Shock, Scout;
        /// <summary>All he has with that weapon, whatever the moment: only Change checks the conditions. Soldiers have none.</summary>
        public readonly Knack Knacks;

        public FighterSkill(SkillGroup group, float skill, float strength, float agility, float shock, float scout, Knack knacks)
        {
            Group = group; Skill = skill; Strength = strength; Agility = agility; Shock = shock; Scout = scout; Knacks = knacks;
        }
    }

    /// <summary>
    /// Everything a branch or a knack can change. Each has one owner, who alone applies it: ParryWindow to BreakFree and SaddleAim Combat,
    /// but DrawWeight Gear; the rest Damage. Names and values are those of Skills' own list.
    /// </summary>
    [Flags]
    public enum SkillEffect
    {
        None = 0,
        ParryWindow = 1, SweepWindow = 2, GuardSpeed = 4, GuardStrength = 8, GuardBreaking = 16, WindUp = 32, Recovery = 64, AttackBreath = 128,
        PushForce = 1 << 8, HoldForce = 1 << 9, ArmourBurden = 1 << 10, DrawWeight = 1 << 11, SprintSpeed = 1 << 12, StepReach = 1 << 13,
        BreathReturn = 1 << 14, BreakFree = 1 << 15, SaddleAim = 1 << 16,
        EdgeLoss = 1 << 17, GapChance = 1 << 18, KnockDown = 1 << 19, CloseLoss = 1 << 20, ThrownPower = 1 << 21,
        HorseSpeed = 1 << 22, ChargeForce = 1 << 23, Manoeuvre = 1 << 24, SaddleStrike = 1 << 25, SaddleReload = 1 << 26
    }

    /// <summary>
    /// What only the caller knows about the moment. Skills sees the rest for itself: weapon in hand, shield, horse, running, health.
    /// Swing and Stab mean a blow with the weapon in hand; a couched lance is a stab. Arrows, thrown weapons, kicks and horse charges
    /// pass neither.
    /// </summary>
    [Flags]
    public enum SkillMoment { None = 0, Swing = 1, Stab = 2, HeadHit = 4 }

    /// <summary>Weapon skill alone needs no contract: ask the game. Without Skills, every branch is 0 and there are no knacks.</summary>
    public interface IFighterSkills
    {
        /// <summary>In a battle. Any thread.</summary>
        bool OfAgent(int agent, out FighterSkill skill);
        /// <summary>On the map. Main thread.</summary>
        bool OfTroop(string characterId, out FighterSkill skill);
        /// <summary>None for anything that isn't a weapon.</summary>
        SkillGroup OfItem(string itemId);
        /// <summary>
        /// What his branches and knacks together change about this one effect now, conditions included. 0 = no change, also for a man it
        /// doesn't know. A share: the owner's own figure * (1 + share); below 0 means less of a time, a cost or a loss. The parry and sweep
        /// windows are seconds to add. Branch and knack are already added together: the owner applies one number, once.
        /// Ask for ThrownPower only when a thrown weapon hits. Any thread.
        /// </summary>
        float Change(int agent, SkillEffect effect, SkillMoment moment);
        /// <summary>
        /// "I apply these effects from now on." Name single effects, only those you own; claims add up. A perk loses the game's own effect
        /// once everything that takes its place is claimed. Claim at start-up, before a game begins.
        /// </summary>
        void Claim(SkillEffect effects);
    }

    // ---- What a settlement can make: Technology -> Units, Gear ----

    public interface ISettlementTechnology
    {
        /// <summary>The highest gear tier the settlement can make now. For mending, ask ISettlementSupply.RepairTier.</summary>
        int GearTier(string settlementId);
    }

    /// <summary>
    /// The rest of what Technology knows about a settlement. Published beside ISettlementTechnology, by the same module.
    /// All answers are lookups in memory. Any thread.
    /// </summary>
    public interface ISettlementSupply
    {
        /// <summary>The highest gear tier it can mend. -1 = this settlement isn't known: use your own rule for all of these.</summary>
        int RepairTier(string settlementId);
        /// <summary>The highest troop tier it can equip. -1 = not known.</summary>
        int TroopTier(string settlementId);
        /// <summary>Whether it can raise the noble troop tree. False also when not known.</summary>
        bool NobleTroops(string settlementId);
        /// <summary>Whether horses are to be had there. False also when not known.</summary>
        bool Horses(string settlementId);
        /// <summary>0 = whole, 1 = in ruins. 0 also when not known.</summary>
        float Devastation(string settlementId);
        /// <summary>The settlement whose answers changed. Main thread.</summary>
        event Action<string> Changed;
    }

    // ---- Changes to a settlement from outside: Campaign manager -> Technology, which owns the models ----

    /// <summary>Main thread. The reason is shown to the player, so it must be true. False when refused.</summary>
    public interface ISettlementPressure
    {
        /// <summary>what: "loyalty", "prosperity" or "output", nothing else. "output" is a share: -0.2 = a fifth less. Ends by itself after the days given.</summary>
        bool Change(string settlementId, string what, float perDay, int days, string reason);

        /// <summary>Adds devastation at once, 0 to 1: plague, fire, raiders.</summary>
        bool Devastate(string settlementId, float amount, string reason);
    }

    // ---- The story of the world: Technology -> Campaign manager ----

    /// <summary>Technology writes the story; only the campaign manager makes realms and parties. Main thread.</summary>
    public interface IStory
    {
        /// <summary>A constant name, never translated.</summary>
        string Branch { get; }
        /// <summary>How many powers the present era calls for.</summary>
        float ExpectedPowers { get; }
        /// <summary>The story still needs this faction or settlement.</summary>
        bool Protects(string factionOrSettlementId);
        /// <summary>The story rules out this tool of the campaign manager for now, for example "Raiders": the names of its Tool list. False for a name you don't know.</summary>
        bool Forbids(string tool);
        /// <summary>The new branch.</summary>
        event Action<string> BranchChosen;
    }

    // ---- Key events, for the campaign manager and for balancing ----

    /// <summary>
    /// One thing that changed the state of the world. Ids are the game's own, never names, which change and are translated.
    /// Whoever keeps the history adds the day. Don't change an event after reporting it.
    /// </summary>
    public sealed class CampaignEvent
    {
        /// <summary>For example "OverhaulUnits".</summary>
        public string Module;
        /// <summary>For example "unit.wiped_out". A constant, never renamed.</summary>
        public string Kind;
        /// <summary>The settlement nearest or concerned, or null.</summary>
        public string Place;
        /// <summary>Who did it, and to whom: a hero, clan, kingdom, party or unit; each kind says which. May be null.</summary>
        public string Actor, Target;
        /// <summary>The one number that matters: men, gold, levels.</summary>
        public float Amount;
        /// <summary>Worth remembering for good.</summary>
        public bool Landmark;
        /// <summary>Text for people. No rule may read it.</summary>
        public string Details;
    }

    /// <summary>
    /// Report what the game has no event for, and what changes the state of the world: nothing per hit, man or hour. Many small
    /// things become one weekly sum. Main thread. Listeners must stop listening when a campaign ends.
    /// </summary>
    public static class CampaignLog
    {
        /// <summary>The first draft: module, kind of event, details. Use EventReported and the other Report instead.</summary>
        public static event Action<string, string, string> Reported;

        /// <summary>The first draft. Not passed on to EventReported.</summary>
        public static void Report(string module, string kind, string details) => Reported?.Invoke(module, kind, details);

        public static event Action<CampaignEvent> EventReported;

        /// <summary>A listener that failed on an event. The others were still told.</summary>
        public static event Action<Exception> ListenerFailed;

        public static void Report(CampaignEvent happened)
        {
            if (happened == null) throw new ArgumentNullException(nameof(happened));
            Action<CampaignEvent> listeners = EventReported;
            if (listeners == null) return;
            foreach (Action<CampaignEvent> listener in listeners.GetInvocationList())
            {
                try { listener(happened); }
                catch (Exception error) { ListenerFailed?.Invoke(error); }
            }
        }
    }

    /// <summary>Published by the campaign manager, which keeps and saves it. Without it nothing is kept. Main thread.</summary>
    public interface ICampaignHistory
    {
        /// <summary>The day and the event, newest last. kind null = all kinds.</summary>
        IReadOnlyList<KeyValuePair<float, CampaignEvent>> Since(float day, string kind = null);
    }
}
