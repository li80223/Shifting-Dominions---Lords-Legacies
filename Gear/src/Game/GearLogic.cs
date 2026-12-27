using System;
using System.Threading;
using OverhaulGear.Rules;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace OverhaulGear
{
    /// <summary>
    /// Keeps BattleArms up to date during a battle. It only reads; nothing in the battle changes. At the end it writes to the game's log what
    /// was really used, because nothing on the screen tells whether the modules found each other.
    /// </summary>
    public class GearLogic : MissionLogic
    {
        /// <summary>Set by whoever publishes the stats. Without a reader there is no point in following anyone.</summary>
        public static bool Wanted;
        /// <summary>Called when a battle starts: the bridge looks for Damage's report of worn armour then, because Damage may start after us.</summary>
        public static Action BattleStarts;

        /// <summary>
        /// Set in a campaign that keeps heroes' damaged armour. Begin: a battle starts, false = keep nothing of it. Meet: what a man's armour is like
        /// when he appears. Keep: how it stands when his battle is over. Null everywhere else, so custom battles start whole and save nothing.
        /// </summary>
        public static Func<bool> Begin;
        public static Func<Agent, float[][]> Meet;
        public static Action<int, System.Collections.Generic.IEnumerable<(int Slot, string ItemId, int Spot, float Condition)>> Keep;
        private static bool _keeping;

        /// <summary>Damage's report of one man, once per man. Main thread.</summary>
        public static void Worn(int agent, System.Collections.Generic.IReadOnlyCollection<(int Slot, string ItemId, int Spot, float Condition)> spots)
        {
            WornTally.Add(System.Linq.Enumerable.Select(spots, s => (s.ItemId, s.Condition)));
            if (_keeping) Keep?.Invoke(agent, spots);
        }

        private static int _pieces, _plain, _unknown, _materials, _toughness;
        private readonly ShotTimes _shots = new ShotTimes();
        private bool _reported;
        private int _men, _listed;

        /// <summary>Somebody asked for a weapon's stats: by the piece a man carries, or by its kind. Any thread.</summary>
        public static void Asked(bool piece, bool known) { if (!known) Interlocked.Increment(ref _unknown); else if (piece) Interlocked.Increment(ref _pieces); else Interlocked.Increment(ref _plain); }
        /// <summary>Somebody got the real material of a listed piece. Any thread.</summary>
        public static void AskedMaterial() => Interlocked.Increment(ref _materials);

        /// <summary>Somebody got the toughness of a spot. Any thread.</summary>
        public static void AskedToughness() => Interlocked.Increment(ref _toughness);

        public override void OnCreated()
        {
            base.OnCreated();
            BattleArms.Arms.Clear();
            BattleArmour.Clear();
            WornTally.Clear();
            _toughness = 0;
            _keeping = Begin != null && Begin();
            try { BattleStarts?.Invoke(); }
            catch (Exception e) { Report(e); }
            _pieces = _plain = _unknown = _materials = 0;
        }

        /// <summary>The game can give a newcomer the number of a man who is gone; following him replaces that man.</summary>
        public override void OnAgentBuild(Agent agent, Banner banner)
        {
            base.OnAgentBuild(agent, banner);
            try
            {
                if (agent == null) return;
                _shots.Forget(agent.Index);
                if (agent.IsHuman && agent.SpawnEquipment != null) BattleArmour.Follow(agent.Index, agent.SpawnEquipment, _keeping ? Meet?.Invoke(agent) : null);
                else BattleArmour.Forget(agent.Index);
                if (agent.IsHuman && agent.Equipment != null)
                {
                    BattleArms.Follow(agent.Index, agent.Equipment);
                    _men++;
                    if (Listed(agent, EquipmentIndex.Body) || Listed(agent, EquipmentIndex.Cape)) _listed++;
                }
                else BattleArms.Arms.Forget(agent.Index);
            }
            catch (Exception e) { Report(e); }
        }

        private static bool Listed(Agent agent, EquipmentIndex slot) => ArmourTable.TryGet(agent.SpawnEquipment?[slot].Item?.StringId, out _);

        public override void OnAgentShootMissile(Agent shooter, EquipmentIndex slot, Vec3 position, Vec3 velocity, Mat3 orientation, bool hasRigidBody, int forcedMissileIndex)
        {
            base.OnAgentShootMissile(shooter, slot, position, velocity, orientation, hasRigidBody, forcedMissileIndex);
            try
            {
                ItemObject held = shooter?.Equipment?[slot].Item;
                if (held != null) _shots.Shot(shooter.Index, held.StringId, Mission.CurrentTime);
            }
            catch (Exception e) { Report(e); }
        }

        public override void OnMissionTick(float dt)
        {
            base.OnMissionTick(dt);
            BattleArms.Arms.Reread();
            if (BattleArms.Arms.LastError != null) Report(BattleArms.Arms.LastError);
        }

        public override void OnAgentRemoved(Agent affectedAgent, Agent affectorAgent, AgentState agentState, KillingBlow blow)
        {
            base.OnAgentRemoved(affectedAgent, affectorAgent, agentState, blow);
            if (affectedAgent != null) BattleArms.Arms.Forget(affectedAgent.Index);
        }

        public override void OnRemoveBehavior()
        {
            base.OnRemoveBehavior();
            BattleArms.Arms.Clear();
            BattleArmour.Clear();
            Debug.Print($"[OverhaulGear] battle over: {_men} men, {_listed} in armour with a corrected material ({_materials} times asked for). Weapon stats given: {_pieces} of a man's own piece, {_plain} of its kind, {_unknown} unknown.");
            Debug.Print($"[OverhaulGear] toughness given for {_toughness} spots; {WornTally.Line()}");
            foreach (string line in _shots.Lines()) Debug.Print("[OverhaulGear] " + line);
        }

        /// <summary>An error must not end a battle, and one line per battle is enough.</summary>
        private void Report(Exception e)
        {
            if (_reported) return;
            _reported = true;
            Debug.Print("[OverhaulGear] " + e);
        }
    }
}
