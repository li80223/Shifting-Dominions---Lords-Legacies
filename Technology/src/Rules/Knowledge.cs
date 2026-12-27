using System;

namespace OverhaulTechnology.Rules
{
    /// <summary>How craft travels from one settlement to another. It never makes a place better than its best teacher.</summary>
    public static class Knowledge
    {
        /// <summary>
        /// One day of trade between two places; share is 0 to 1 of a busy road. Each brings the other's lost knowledge within reach
        /// again, very slowly. The pupils must still learn it in peace, and trade alone never takes them beyond what they once knew.
        /// </summary>
        public static void Trade(SettlementState a, SettlementState b, float share)
        {
            if (!Tuning.Choice.TradeTeaches || !(share > 0f)) return;
            float step = Tuning.TradeTeachesPerDay * Math.Min(1f, share);
            for (int i = 0; i < SettlementState.Fields; i++)
            {
                var field = (CraftField)i;
                float knowsA = a.CraftOf(field), knowsB = b.CraftOf(field);
                if (knowsA > knowsB) Teach(b, field, knowsA, step); else Teach(a, field, knowsB, step);
            }
        }

        private static void Teach(SettlementState pupil, CraftField field, float teacherKnows, float step)
        {
            float reach = Math.Min(teacherKnows - Tuning.TradeTeachesBelow, pupil.OriginOf(field)) - pupil.CeilingOf(field);
            if (reach > 0f) pupil.Rediscover(field, Math.Min(step, reach));
        }

        public enum MasterRefusal { None, NotOffered, KnowsTooLittle, TooRuined, NothingToLearn, TooPoor }

        /// <summary>
        /// What a master from one place asks to teach another, and why he may refuse. The price is 0 unless only gold is missing.
        /// </summary>
        public static MasterRefusal AskMaster(SettlementState from, SettlementState to, CraftField field, float gold, out int price)
        {
            price = 0;
            if (!Tuning.Choice.MastersForHire) return MasterRefusal.NotOffered;
            if (to.Devastation >= Tuning.RelearnBelowDevastation) return MasterRefusal.TooRuined;
            if (to.CeilingOf(field) >= Tuning.MaxCraft) return MasterRefusal.NothingToLearn;
            if (from.CraftOf(field) < to.CeilingOf(field) + Tuning.MasterMustLead) return MasterRefusal.KnowsTooLittle;
            double tier = Math.Min(Tuning.MaxCraft, to.CeilingOf(field) + Tuning.MasterTeaches);
            int asks = (int)Math.Round(Tuning.MasterPrice * tier * tier);
            if (gold < asks) { price = asks; return MasterRefusal.TooPoor; }
            price = asks;
            return MasterRefusal.None;
        }

        /// <summary>Pays nothing itself: take the price first. False, and nothing happens, when he refuses.</summary>
        public static bool HireMaster(SettlementState from, SettlementState to, CraftField field, float gold, out int price)
        {
            if (AskMaster(from, to, field, gold, out price) != MasterRefusal.None) return false;
            to.Rediscover(field, Tuning.MasterTeaches);
            to.Learn(field, Tuning.MasterTeachesAtOnce);
            return true;
        }
    }
}
