using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using OverhaulDamage.Rules;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace OverhaulDamage
{
    /// <summary>What this module knows about one soldier in the current battle.</summary>
    public sealed class Soldier
    {
        public readonly Agent Agent;
        public readonly BodyState Body = new BodyState();
        /// <summary>How firmly he sits, if he rides.</summary>
        public readonly Seat Seat = new Seat();
        /// <summary>By BodyPart, outermost piece first.</summary>
        public readonly List<ArmourPiece>[] Armour = new List<ArmourPiece>[7];
        /// <summary>Armour value the game counts for the part, before perks.</summary>
        public readonly float[] PlainArmour = new float[7];

        /// <summary>The hit being worked out right now. The game finishes one hit completely before the next.</summary>
        internal HitResult Pending;
        internal int PendingAttacker = -1;
        internal float PendingTime;
        /// <summary>The last blow by hand our rules worked out on him, for whoever asks at that moment. Never changed, only replaced.</summary>
        internal volatile LandedBlow LastBlow;
        /// <summary>He is to be knocked out, not killed.</summary>
        internal bool Faint;
        /// <summary>He is out because of his wounds, not of the last hit. For the report.</summary>
        internal bool Bled;
        /// <summary>Whoever opened his last wound gets the credit if he bleeds out.</summary>
        internal int LastWounder = -1;
        internal float Owed;
        internal AgentFlag TakenFlags;
        internal bool Held, Slowed;
        /// <summary>Pushed over a moment ago: seconds since then, or -1 once he is falling.</summary>
        internal float SincePush = -1f;
        internal string PushedFall;
        /// <summary>Dead, unconscious or fled: the agent must not be touched any more.</summary>
        internal bool Gone;
        internal float KnownArm = 1f, KnownLeg = 1f;

        // Lying and getting up; see InjuryLogic (Fallen.cs).
        private long _fallen;
        internal FallenNow Fallen
        {
            get => FallenNow.From(System.Threading.Interlocked.Read(ref _fallen));
            set => System.Threading.Interlocked.Exchange(ref _fallen, value.Packed);
        }
        internal bool Rising;
        internal FallReason FellBy;
        internal Vec3 FellAt;
        internal float DownFor, RisingFor, RiseLeft, RiseTakes;
        internal float? Jump;
        internal string Note;

        /// <summary>Asked when he falls: whether he may choose how he gets up.</summary>
        internal void AskChoices() { try { Body.Choices = Hooks.FallenChoices?.Invoke(Agent.Index) ?? false; } catch (Exception e) { HitLog.Error(e); Body.Choices = false; } }

        internal Soldier(Agent agent)
        {
            Agent = agent;
            for (int i = 0; i < Armour.Length; i++) Armour[i] = new List<ArmourPiece>(3);
            if (agent.SpawnEquipment != null) Dress(agent.SpawnEquipment, Armour, PlainArmour, agent.Index);
        }

        /// <summary>Puts the pieces over the body parts, outermost first.</summary>
        internal static void Dress(Equipment worn, List<ArmourPiece>[] over, float[] plain, int agent = -1)
        {
            void Wear(EquipmentIndex index, ArmourSlot slot) => Soldier.Wear(worn[index], index, slot, over, plain, agent);
            Wear(EquipmentIndex.Head, ArmourSlot.Head);
            Wear(EquipmentIndex.Cape, ArmourSlot.Cape);
            Wear(EquipmentIndex.Gloves, ArmourSlot.Gloves);
            Wear(EquipmentIndex.Leg, ArmourSlot.Boots);
            Wear(EquipmentIndex.Body, ArmourSlot.Body);
        }

        private static void Wear(EquipmentElement element, EquipmentIndex index, ArmourSlot slot, List<ArmourPiece>[] over, float[] plain, int agent)
        {
            ArmorComponent armour = element.Item?.ArmorComponent;
            if (armour == null) return;
            ArmourMaterial? known = Hooks.Material?.Invoke(element.Item.StringId)
                ?? (Array.IndexOf(Tuning.ScaleOverMailItems, element.Item.StringId) >= 0 ? ArmourMaterial.ScaleOverMail : (ArmourMaterial?)null);
            bool listed = known > ArmourMaterial.None && known <= ArmourMaterial.ScaleOverMail;
            ArmourMaterial material = listed ? known.Value : (ArmourMaterial)(int)armour.MaterialType;
            float head = element.GetModifiedHeadArmor(), body = element.GetModifiedBodyArmor();
            float arms = element.GetModifiedArmArmor(), legs = element.GetModifiedLegArmor();
            Put(BodyPart.Head, head);
            Put(BodyPart.Neck, slot == ArmourSlot.Head ? head : body);
            foreach (BodyPart part in Torso) Put(part, body);
            Put(BodyPart.Arms, arms);
            Put(BodyPart.Legs, legs);

            void Put(BodyPart part, float value)
            {
                if (value <= 0f || material == ArmourMaterial.None || Tuning.SlotCover[(int)slot, (int)part] <= 0f) return;
                var piece = new ArmourPiece(slot, part, material, value, listed) { Slot = (int)index, Item = element.Item.StringId };
                if (Hooks.Toughness?.Invoke(agent, piece.Slot, piece.Item, part) is (ArmourToughness toughness, float condition))
                {
                    piece.Toughness = toughness;
                    piece.Wear = piece.WornBefore = 1f - Math.Max(0f, Math.Min(1f, condition));
                }
                over[(int)part].Add(piece);
            }

            plain[(int)BodyPart.Head] += head;
            plain[(int)BodyPart.Neck] += head;
            foreach (BodyPart part in Torso) plain[(int)part] += body;
            plain[(int)BodyPart.Arms] += arms;
            plain[(int)BodyPart.Legs] += legs;
        }

        private List<ArmourPiece>[] _guess;

        /// <summary>His armour as it is now, to wear down in thought. Made once per man, then only brought up to date. Main thread only.</summary>
        internal List<ArmourPiece>[] ForGuess()
        {
            if (_guess == null)
            {
                _guess = new List<ArmourPiece>[Armour.Length];
                for (int part = 0; part < Armour.Length; part++)
                {
                    _guess[part] = new List<ArmourPiece>(Armour[part].Count);
                    foreach (ArmourPiece piece in Armour[part]) _guess[part].Add(piece.AsNew());
                }
            }
            for (int part = 0; part < Armour.Length; part++)
                for (int i = 0; i < Armour[part].Count; i++) _guess[part][i].Wear = _guess[part][i].WornBefore = Armour[part][i].Wear;
            return _guess;
        }

        private static readonly BodyPart[] Torso = { BodyPart.Chest, BodyPart.Abdomen, BodyPart.Shoulders };

        private bool _told;

        /// <summary>Tells once what his armour has lost in this battle: when he falls or leaves, or when it ends.</summary>
        internal void TellWear()
        {
            if (_told) return;
            _told = true;
            var worn = new List<WornSpot>();
            for (int part = 0; part < Armour.Length; part++)
                foreach (ArmourPiece piece in Armour[part])
                    if (piece.Wear > piece.WornBefore) worn.Add(new WornSpot(piece.Slot, piece.Item, (BodyPart)part, 1f - piece.Wear));
            if (worn.Count > 0) Soldiers.TellWorn(Agent.Index, worn);
        }

        /// <summary>Whether he is held down on the ground at this moment. Asked anew at every hit: a mount can end at any time.</summary>
        internal bool IsPinned() => Body.Pinned = Body.IsHelpless && Tuning.Mounted == MountedRule.StrongBlow && (Hooks.InHold?.Invoke(Agent.Index) ?? false);

        /// <summary>The result our rules gave for the hit the game is now deciding about, if they handled it.</summary>
        internal HitResult Current(Agent attacker) =>
            Pending != null && PendingAttacker == (attacker?.Index ?? -1) && PendingTime == (Mission.Current?.CurrentTime ?? 0f) ? Pending : null;
    }

    /// <summary>One spot of one piece after the battle: 1 = as new, 0 = ruined.</summary>
    public readonly struct WornSpot
    {
        public readonly int Slot;
        public readonly string Item;
        public readonly BodyPart Part;
        public readonly float Condition;
        public WornSpot(int slot, string item, BodyPart part, float condition) { Slot = slot; Item = item; Part = part; Condition = condition; }
    }

    /// <summary>What a blow by hand did, before the game's difficulty setting and its rounding.</summary>
    internal sealed class LandedBlow
    {
        public readonly int Attacker;
        public readonly float Time, Damage;
        public readonly bool Stopped;
        public LandedBlow(int attacker, float time, HitResult hit) { Attacker = attacker; Time = time; Damage = hit.Damage; Stopped = hit.Stopped; }
    }

    /// <summary>The soldiers of the current battle, by agent index.</summary>
    public static class Soldiers
    {
        private static readonly ConcurrentDictionary<int, Soldier> All = new ConcurrentDictionary<int, Soldier>();

        /// <summary>Agent, what it had, what it has now. Raised on the mission's main thread.</summary>
        public static event Action<int, Injuries, Injuries> Changed;

        /// <summary>Agent, and every spot of his armour that lost something in this battle. Once per man, on the main thread. Nothing here outlasts the battle: that is for whoever listens.</summary>
        public static event Action<int, IReadOnlyList<WornSpot>> Worn;
        internal static void TellWorn(int agent, IReadOnlyList<WornSpot> spots) => Worn?.Invoke(agent, spots);

        public static Soldier Of(Agent agent)
        {
            if (agent == null || !agent.IsHuman) return null;
            if (All.TryGetValue(agent.Index, out Soldier known) && ReferenceEquals(known.Agent, agent)) { known.Body.IsPlayer = IsPlayer(agent); return known; }
            var made = new Soldier(agent);
            made.Body.IsPlayer = IsPlayer(agent);
            All[agent.Index] = made;
            return made;
        }

        /// <summary>He can take over another man during a battle, so this is asked at every hit.</summary>
        internal static bool IsPlayer(Agent agent) => Mission.Current != null && ReferenceEquals(Mission.Current.MainAgent, agent);

        /// <summary>Only soldiers that something has happened to. Safe on any thread.</summary>
        public static bool TryGet(int agent, out Soldier soldier) => All.TryGetValue(agent, out soldier);

        public static Injuries InjuriesOf(int agent) => All.TryGetValue(agent, out Soldier s) ? s.Body.Injuries : Injuries.None;

        /// <summary>What this man's blow on that one has just done. False once its moment is over, so an earlier blow is never taken for it. Safe on any thread.</summary>
        public static bool TryGetLastBlow(int attacker, int victim, out bool stopped, out float damage)
        {
            LandedBlow blow = All.TryGetValue(victim, out Soldier s) ? s.LastBlow : null;
            bool known = blow != null && blow.Attacker == attacker && blow.Time == (Mission.Current?.CurrentTime ?? 0f);
            stopped = known && blow.Stopped;
            damage = known ? blow.Damage : 0f;
            return known;
        }

        public static float FitnessOf(int agent) => All.TryGetValue(agent, out Soldier s) ? s.Body.Fitness : 1f;

        internal static IEnumerable<KeyValuePair<int, Soldier>> Everyone => All;

        /// <summary>False in conversations, cut scenes and for characters the game keeps alive: they take no injuries.</summary>
        internal static bool CanBeInjured(Agent agent)
        {
            Mission mission = Mission.Current;
            return mission != null && !mission.DisableDying && mission.Mode != MissionMode.Conversation && mission.Mode != MissionMode.CutScene
                && agent.CurrentMortalityState == Agent.MortalityState.Mortal;
        }

        internal static void Forget(Agent agent) { All.TryRemove(agent.Index, out _); }
        internal static void Clear() { All.Clear(); StatModel.ForgetAll(); Openings.Clear(); }

        internal static void Report(Soldier soldier, Injuries before)
        {
            Injuries after = soldier.Body.Injuries;
            if (after != before) Changed?.Invoke(soldier.Agent.Index, before, after);
        }
    }
}
