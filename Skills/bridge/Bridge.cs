using Overhaul.Contracts;

namespace OverhaulSkills.Contracts
{
    /// <summary>The only code that touches the contracts library. Loaded by reflection when that library is there.</summary>
    public static class Bridge
    {
        public static void Connect() => Services.Register<IFighterSkills>(new Published());

        /// <summary>So far a man's skill and his strength. The other branches, knacks and everything Change gives come later, and are 0 until then.</summary>
        private sealed class Published : IFighterSkills
        {
            public bool OfAgent(int agent, out FighterSkill skill)
            {
                bool known = Fighters.TryGet(agent, out Rules.WeaponSkill group, out float points, out float strength);
                skill = known ? new FighterSkill((SkillGroup)(int)group, points, strength, 0f, 0f, 0f, Knack.None) : default; // both enums have the same order
                return known;
            }

            /// <summary>For the map, where we do nothing yet.</summary>
            public bool OfTroop(string characterId, out FighterSkill skill) { skill = default; return false; }

            public SkillGroup OfItem(string itemId) => (SkillGroup)(int)Fighters.OfItem(itemId);

            public float Change(int agent, SkillEffect effect, SkillMoment moment) => 0f;

            /// <summary>Nothing to hand over yet: the game's perks stay as they are.</summary>
            public void Claim(SkillEffect effects) { }
        }
    }
}
