using System;

namespace OverhaulTechnology.Rules
{
    public enum SettlementKind { Village, Castle, Town }

    public enum Blow
    {
        /// <summary>This village was raided to the end.</summary>
        Raided,
        /// <summary>A village belonging to this town or castle was raided.</summary>
        VillageRaided,
        /// <summary>Besieged, but it held.</summary>
        Besieged,
        TakenMercy, TakenPillaged, TakenDevastated,
        Rebellion,
        /// <summary>One day without food.</summary>
        Starved,
        /// <summary>One day with hardly any trade.</summary>
        CutOff,
        /// <summary>One day in heavy ruins: people leave.</summary>
        LeftInRuins
    }

    /// <summary>What a settlement can be good at. Building covers siege engines and walls.</summary>
    public enum CraftField { Smithing, Armour, Bows, Horses, Building }

    /// <summary>What a day was like for a settlement.</summary>
    public readonly struct DayOfLife
    {
        /// <summary>No enemy, siege or raid near it lately.</summary>
        public readonly bool Safe;
        public readonly bool Starving;
        /// <summary>Its trade lately, as a share of what is usual for it. 1 when unknown.</summary>
        public readonly float Trade;
        public DayOfLife(bool safe, bool starving = false, float trade = 1f) { Safe = safe; Starving = starving; Trade = trade; }
    }

    public readonly struct Harm
    {
        public readonly float Devastation, CraftLost;
        public Harm(float devastation, float craftLost) { Devastation = devastation; CraftLost = craftLost; }
    }

    /// <summary>What the game has no place for: a settlement's know-how, how much of it can come back, and the scars of war.</summary>
    public sealed class SettlementState
    {
        public const int Fields = 5;
        private readonly float[] _craft = new float[Fields], _ceiling = new float[Fields], _origin = new float[Fields];

        public string Id { get; }
        public SettlementKind Kind { get; }
        /// <summary>0 = whole, 1 = in ruins.</summary>
        public float Devastation { get; private set; }
        /// <summary>Safe days in a row.</summary>
        public int PeaceDays { get; private set; }

        public SettlementState(string id, SettlementKind kind, float craft, float ceiling, float devastation)
            : this(id, kind, Same(craft), Same(ceiling), Same(ceiling), devastation, 0) { }

        /// <summary>Five numbers each, in the order of <see cref="CraftField"/>. Origin is what was known at the start of the campaign.</summary>
        public SettlementState(string id, SettlementKind kind, float[] craft, float[] ceiling, float[] origin, float devastation, int peaceDays)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            Kind = kind;
            for (int i = 0; i < Fields; i++)
            {
                _ceiling[i] = Clamp(ceiling[i], Tuning.MaxCraft);
                _craft[i] = Clamp(craft[i], _ceiling[i]);
                _origin[i] = Math.Max(_ceiling[i], Clamp(origin[i], Tuning.MaxCraft));
            }
            Devastation = Clamp(devastation, 1f);
            PeaceDays = Math.Max(0, peaceDays);
        }

        /// <summary>The state at the start of a campaign, from prosperity (towns and castles) or hearths (villages).</summary>
        public static SettlementState AtStart(string id, SettlementKind kind, float wealth, CraftField? speciality = null)
        {
            StartCraft start = kind == SettlementKind.Town ? Tuning.TownStart : kind == SettlementKind.Castle ? Tuning.CastleStart : Tuning.VillageStart;
            float[] craft = Same(start.At(wealth));
            if (speciality.HasValue && Tuning.Choice.SplitCrafts) craft[(int)speciality.Value] += Tuning.SpecialityBonus;
            return new SettlementState(id, kind, craft, craft, craft, 0f, 0);
        }

        /// <summary>The gear tier its people know how to make in this craft, 0 to 6.</summary>
        public float CraftOf(CraftField field) => _craft[(int)field];
        /// <summary>The most it can learn again by itself. Only falls, unless story, trade or a master gives something back.</summary>
        public float CeilingOf(CraftField field) => _ceiling[(int)field];
        public float OriginOf(CraftField field) => _origin[(int)field];

        /// <summary>The average over all crafts.</summary>
        public float Craft => Mean(_craft);
        public float Ceiling => Mean(_ceiling);
        public float Origin => Mean(_origin);

        /// <summary>The highest tier it can make now in one craft. Ruined workshops can't use all their makers know.</summary>
        public int MakeTier(CraftField field) => (int)(_craft[(int)field] * (1f - Devastation) + 0.0001f);

        /// <summary>The highest tier it can mend now in one craft. A place that makes nothing mends nothing.</summary>
        public int MendTier(CraftField field) => Mend(MakeTier(field));

        /// <summary>One tier for all gear: the average of smithing, armour and bows. For those who don't ask by craft.</summary>
        public int GearTier => (int)((_craft[0] + _craft[1] + _craft[2]) / 3f * (1f - Devastation) + 0.0001f);
        public int RepairTier => Mend(GearTier);

        /// <summary>The highest troop tier it can equip: a soldier needs both weapon and armour. There are always men with their own spear.</summary>
        public int TroopTier => Math.Max(1, Math.Min(MakeTier(CraftField.Smithing), MakeTier(CraftField.Armour)));

        /// <summary>Whether a culture's better (noble) troops can be raised here.</summary>
        public bool NobleTroops => TroopTier >= Tuning.NobleTroopsTier;

        /// <summary>Takes effect once for each event. Repeated blows hurt less, because less is left to ruin.</summary>
        public void Suffer(Blow blow)
        {
            Harm harm = Tuning.Of(blow);
            Devastation = Clamp(Devastation + (1f - Devastation) * harm.Devastation, 1f);
            if (harm.CraftLost <= 0f) return;
            bool slow = blow == Blow.Starved || blow == Blow.CutOff || blow == Blow.LeftInRuins;
            for (int i = 0; i < Fields; i++)
            {
                float lost = harm.CraftLost * Tuning.Share(blow, (CraftField)i);
                Lose(i, slow ? Math.Min(lost, Math.Max(0f, _craft[i] - Tuning.SlowLossFloor)) : lost);
            }
        }

        /// <summary>A story event ends a tradition. Obeys the same rule: part of it is gone for good.</summary>
        public void Forget(CraftField field, float tiers) => Lose((int)field, Math.Max(0f, tiers));

        /// <summary>Damage that isn't one of the blows of war: plague, fire, raiders.</summary>
        public void Devastate(float share) => Devastation = Clamp(Devastation + (1f - Devastation) * Clamp(share, 1f), 1f);

        /// <summary>One whole day: what hunger, ruins and lost trade cost, then what is rebuilt and learned.</summary>
        public void Live(DayOfLife day, Branch branch)
        {
            if (day.Starving) Suffer(Blow.Starved);
            if (Devastation > Tuning.RuinsDevastation) Suffer(Blow.LeftInRuins);
            bool cutOff = day.Trade < Tuning.CutOffTrade;
            if (cutOff) Suffer(Blow.CutOff);
            Recover(day.Safe && !day.Starving, branch, !cutOff);
        }

        /// <summary>One day of rebuilding, and of learning after enough days of peace.</summary>
        public void Recover(bool safe, Branch branch) => Recover(safe, branch, true);

        private void Recover(bool safe, Branch branch, bool learns)
        {
            float speed = Tuning.Recovery(branch);
            PeaceDays = safe ? PeaceDays + 1 : 0;
            Devastation = Clamp(Devastation - Tuning.RepairPerDay * speed * (safe ? 1f : Tuning.RepairInDanger), 1f);
            if (!learns || PeaceDays <= Tuning.PeaceBeforeLearning || Devastation >= Tuning.RelearnBelowDevastation) return;
            for (int i = 0; i < Fields; i++) _craft[i] = Clamp(_craft[i] + Tuning.RelearnPerDay * speed, _ceiling[i]);
        }

        /// <summary>The story gives lost knowledge back, for example when a realm is united. The people still have to learn it.</summary>
        public void Rediscover(float tiers) { for (int i = 0; i < Fields; i++) Rediscover((CraftField)i, tiers); }

        public void Rediscover(CraftField field, float tiers) =>
            _ceiling[(int)field] = Clamp(_ceiling[(int)field] + Math.Max(0f, tiers), Tuning.MaxCraft);

        /// <summary>Teaches at once, as far as the ceiling allows.</summary>
        public void Learn(CraftField field, float tiers) =>
            _craft[(int)field] = Clamp(_craft[(int)field] + Math.Max(0f, tiers), _ceiling[(int)field]);

        private void Lose(int field, float tiers)
        {
            float lost = Math.Min(_craft[field], tiers);
            _craft[field] -= lost;
            _ceiling[field] = Math.Max(_craft[field], _ceiling[field] - lost * Tuning.LostForGood);
        }

        private static int Mend(int makes) => makes == 0 ? 0 : Math.Min((int)Tuning.MaxCraft, makes + Tuning.RepairAhead);
        private static float[] Same(float value) { var all = new float[Fields]; for (int i = 0; i < Fields; i++) all[i] = value; return all; }
        private static float Mean(float[] all) { float sum = 0f; foreach (float one in all) sum += one; return sum / all.Length; }
        private static float Clamp(float value, float max) => value > 0f ? Math.Min(value, max) : 0f; // also turns "not a number" into 0
    }
}
