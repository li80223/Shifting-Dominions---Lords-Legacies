using System;

namespace OverhaulAftermath.Rules
{
    /// <summary>Where the wounded are. Town: also a castle.</summary>
    public enum Place { March, Camp, Village, Town }

    /// <summary>
    /// The game heals a fixed number of men a day, so a big party takes far longer than a small one. We read its number as
    /// how well the men are looked after: surgeon, perks, settlements and War Sails are all in it already. How many recover
    /// then follows from how many are wounded, and how badly.
    /// </summary>
    public static class Healing
    {
        /// <summary>1 = ordinary care on the march, without a surgeon. 0 when the party starves.</summary>
        public static float Care(float gamePerDay, bool prisoners) => gamePerDay <= 0f ? 0f
            : prisoners ? gamePerDay / Tuning.GamePrisonersPerDay * Tuning.PrisonerCare
            : gamePerDay / Tuning.GameMenPerDay;

        /// <param name="captive">The game heals captives faster than free heroes, but only up to its limit for the wounded. That isn't care.</param>
        public static float HeroCare(float gameHealthPerDay, Place place = Place.March, bool captive = false) => captive
            ? (gameHealthPerDay > 0f ? Tuning.PrisonerCare : 0f)
            : Math.Max(0f, gameHealthPerDay / Tuning.GameHeroHealthPerDay) * Rest(place);

        /// <summary>What the place adds that the game's number doesn't hold.</summary>
        public static float Rest(Place place) => !Choices.Now.RestHelps ? 1f
            : place == Place.Camp ? Tuning.CampCare : place == Place.Village ? Tuning.VillageCare : 1f;

        /// <summary>The care each wounded man gets, everything counted.</summary>
        /// <param name="tired">0 = rested, 1 = worn out; see Tiredness.</param>
        public static float CareFor(int wounded, float gamePerDay, bool prisoners = false, Place place = Place.March, float tired = 0f)
        {
            float care = Care(gamePerDay, prisoners);
            if (prisoners) return care;
            if (Choices.Now.SurgeonHasLimits && care > 1f && wounded > Tuning.SurgeonMen)
                care = 1f + (care - 1f) * Tuning.SurgeonMen / wounded;
            care *= Rest(place);
            if (Choices.Now.PartiesTire) care *= 1f - Tuning.TiredCare * tired;
            return Choices.Now.CareHasLimit ? Math.Min(Tuning.MostCare, care) : care;
        }

        /// <summary>Share of such men who are fit again each day. For Units' depots, among others.</summary>
        public static float ShareFitPerDay(float care, bool serious) => Math.Min(1f, Math.Max(0f, care) / (serious ? Tuning.SeriousDays : Tuning.LightDays));

        /// <summary>Men who recover in a day; it may be more than there are, and the game stops at that. Only answers: the game also asks this to show it, so it must never change anything.</summary>
        /// <param name="gamePerDay">The game's own answer. Below zero the party starves and more men fall ill; that stays as it is.</param>
        public static float MenPerDay(WoundedMen wounded, float gamePerDay, bool prisoners = false, Place place = Place.March, float tired = 0f)
        {
            if (gamePerDay <= 0f || wounded.Total == 0 || !Choices.Now.HealByNumber) return gamePerDay;
            float care = CareFor(wounded.Total, gamePerDay, prisoners, place, tired);
            float men = wounded.Light * ShareFitPerDay(care, false) + wounded.Serious * ShareFitPerDay(care, true);
            return Math.Max(men, gamePerDay * (prisoners ? Tuning.LeastOfGamePrisoners : Tuning.LeastOfGame * Rest(place)));
        }
    }
}
