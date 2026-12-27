using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Overhaul.Contracts;
using OverhaulGear.Rules;

namespace OverhaulGear.Contracts
{
    /// <summary>The only code that touches the contracts library. Loaded by reflection when that library is there.</summary>
    public static class Bridge
    {
        /// <summary>
        /// Takes the place of Damage's stopgap, whichever of the two came first. Each part is offered by a method of its own: an older contracts
        /// library may lack its types, which only shows when that method is first run, and must not cost us the others.
        /// </summary>
        /// <returns>The parts left out, or null when all are there.</returns>
        public static string Connect()
        {
            GearLogic.Wanted = true;
            var missing = new List<string>();
            Offer("weapon stats", OfferWeapons, missing);
            Offer("armour materials", OfferMaterials, missing);
            Offer("ranged weapons", OfferRanged, missing);
            Offer("ranged pace", OfferPace, missing);
            Offer("armour toughness", OfferToughness, missing);
            Offer("report of worn armour", Wear.Connect, missing);
            return missing.Count == 0 ? null : string.Join(", ", missing);
        }

        private static void Offer(string part, Action offer, List<string> missing)
        {
            try { offer(); }
            catch (TypeLoadException) { missing.Add(part); }
            catch (MissingMemberException) { missing.Add(part); }
        }

        // Never merged into Connect, or a missing type would stop that.
        [MethodImpl(MethodImplOptions.NoInlining)] private static void OfferWeapons() => Services.Register<IWeaponPhysics>(new Published());
        [MethodImpl(MethodImplOptions.NoInlining)] private static void OfferMaterials() => Services.Register<IArmourMaterials>(new Materials());
        [MethodImpl(MethodImplOptions.NoInlining)] private static void OfferRanged() => Services.Register<IRangedWeapons>(new Ranged());
        [MethodImpl(MethodImplOptions.NoInlining)] private static void OfferPace() => Services.Register<IRangedPace>(new Pace());
        [MethodImpl(MethodImplOptions.NoInlining)] private static void OfferToughness() => Services.Register<IArmourToughness>(new Toughness());

        /// <summary>Damage's report of worn armour. A class of its own, because its field needs the type too.</summary>
        private static class Wear
        {
            private static IArmourWorn _heard;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Connect()
            {
                Listen(); // also shows at once whether the types are there
                GearLogic.BattleStarts = Listen;
            }

            /// <summary>Once for each service, however many battles there are.</summary>
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Listen()
            {
                Services.TryGet(out IArmourWorn worn);
                if (ReferenceEquals(worn, _heard)) return;
                if (_heard != null) _heard.Worn -= Heard;
                if (worn != null) worn.Worn += Heard;
                _heard = worn;
            }

            private static void Heard(int agent, IReadOnlyList<ArmourCondition> spots)
            {
                if (spots != null) GearLogic.Worn(agent, spots.Select(s => (s.Slot, s.ItemId, (int)s.Spot, s.Condition)).ToList());
            }
        }

        private sealed class Toughness : IArmourToughness
        {
            public bool TryGet(int agent, int slot, string itemId, ArmourSpot spot, out Overhaul.Contracts.ArmourToughness toughness)
            {
                toughness = default;
                if (!BattleArmour.TryToughness(agent, slot, itemId, (BattleArmour.Spot)(int)spot, out OverhaulGear.Rules.ArmourToughness ours)) return false;
                toughness = new Overhaul.Contracts.ArmourToughness(Limit(ours.Edge), Limit(ours.Point), Limit(ours.Blunt), (ArmourFailure)(int)ours.Fails, ours.Keeps,
                    BattleArmour.Start(agent, slot, itemId, (BattleArmour.Spot)(int)spot)); // both enums have the same order
                GearLogic.AskedToughness();
                return true;
            }

            private static Overhaul.Contracts.ArmourLimit Limit(OverhaulGear.Rules.ArmourLimit limit) => new Overhaul.Contracts.ArmourLimit(limit.StartsAtJ, limit.TakesJ);
        }

        private sealed class Ranged : IRangedWeapons
        {
            public bool TryGet(string itemId, int usage, out float drawKg, out Overhaul.Contracts.Spanning spanning, out bool reloadWalking, out bool reloadMounted)
            {
                bool known = Items.TryRanged(itemId, usage, out RangedStats bow);
                drawKg = bow.DrawKg; reloadWalking = bow.ReloadWalking; reloadMounted = bow.ReloadMounted;
                spanning = (Overhaul.Contracts.Spanning)(int)bow.Spanning; // both enums have the same order
                return known;
            }

            public bool TryGetDraw(string itemId, int usage, float skill, float strength, out BowDraw draw)
            {
                draw = default;
                if (!Items.TryRanged(itemId, usage, out RangedStats bow)) return false;
                Draw d = Draw.Of(bow, skill, strength);
                draw = new BowDraw(d.Power, d.ReadySeconds, d.BreathPerShot, d.BreathHolding, d.SteadySeconds, d.Shake, d.ShakeGrowth);
                return true;
            }

            public bool TryGetArrow(string itemId, out float sharpness, out float wound)
            {
                bool known = Items.TryArrow(itemId, out ArrowKind kind);
                ArrowHead head = ArrowHead.Of(kind);
                sharpness = known ? head.Sharpness : 1f; wound = known ? head.Wound : 1f;
                return known;
            }
        }

        private sealed class Pace : IRangedPace
        {
            public bool TryGetPace(string itemId, int usage, float skill, float strength, out float arrowSpeed, out float drawSpeed, out float reloadSpeed)
            {
                bool known = Items.TryRanged(itemId, usage, out RangedStats bow);
                ShotPace pace = known ? ShotPace.Of(bow, skill, strength) : new ShotPace(1f, 1f, 1f);
                arrowSpeed = pace.ArrowSpeed; drawSpeed = pace.DrawSpeed; reloadSpeed = pace.ReloadSpeed;
                return known;
            }
        }

        private sealed class Materials : IArmourMaterials
        {
            public bool TryGet(string itemId, out ArmourKind material)
            {
                bool listed = ArmourTable.TryGet(itemId, out ArmourMade made);
                material = (ArmourKind)(int)made; // both enums have the same order
                if (listed) GearLogic.AskedMaterial();
                return listed;
            }
        }

        private sealed class Published : IWeaponPhysics
        {
            public bool TryGet(string itemId, int usage, out WeaponPhysics stats) => Give(false, Items.TryPlain(itemId, usage, out PieceStats piece), piece, out stats);

            public bool TryGetCarried(int agent, int slot, int usage, out WeaponPhysics stats) =>
                Give(true, BattleArms.Arms.TryGet(agent, slot, usage, out PieceStats piece), piece, out stats);

            private static bool Give(bool own, bool known, PieceStats piece, out WeaponPhysics stats)
            {
                GearLogic.Asked(own, known);
                stats = known ? new WeaponPhysics(piece.WeightKg, piece.LengthM, piece.Balance, piece.Quality, 1f) : default;
                return known;
            }
        }
    }
}
