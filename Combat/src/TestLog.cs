using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace OverhaulCombat
{
    /// <summary>
    /// The prototype's findings: messages on screen and Reports\combat-test.txt, written when the battle ends.
    /// Safe on any thread; messages are shown from the main thread.
    /// </summary>
    public static class TestLog
    {
        private const int MaxLines = 20000;
        private static readonly object Gate = new object();
        private static readonly List<string> Lines = new List<string>();
        private static readonly Queue<string> Messages = new Queue<string>();
        private static readonly HashSet<string> Weapons = new HashSet<string>();
        private static string _last = "";
        private static readonly HashSet<string> Errors = new HashSet<string>();
        private static bool _errorShown;

        public static void Write(string line)
        {
            Mission mission = Mission.Current;
            string time = mission == null ? "     - " : mission.CurrentTime.ToString("0.000").PadLeft(8);
            lock (Gate) if (Lines.Count < MaxLines) Lines.Add(time + "  " + line);
        }

        public static void Show(string text)
        {
            Write(text);
            lock (Gate) Messages.Enqueue(text);
        }

        public static void Error(Exception e)
        {
            string whole = e.ToString();
            // The same one each tick would fill the log.
            lock (Gate) if (!Errors.Add(whole)) return;
            Write(whole);
            if (_errorShown) return;
            _errorShown = true;
            Show("an error happened in the combat rules (see Reports\\combat-test.txt)");
        }

        /// <summary>One line whenever what we ask for or what the engine plays changes.</summary>
        public static void Player(Agent player, Agent.MovementControlFlag before, Agent.MovementControlFlag after, ControlOutput output, bool ownGuard)
        {
            const Agent.MovementControlFlag Fight = Agent.MovementControlFlag.AttackMask | Agent.MovementControlFlag.DefendMask | Agent.MovementControlFlag.DefendBlock;
            string line = "game wanted " + (before & Fight) + ", we set " + (after & Fight) + (ownGuard ? " (own guard)" : "")
                + ", rules: " + (output.Bash ? "bash" : output.Guard ? "guard " + GuardDirection.Describe() : output.Attack.ToString())
                + " | engine plays " + player.GetCurrentActionType(Fighter.UpperBody) + "/" + player.GetCurrentActionStage(Fighter.UpperBody)
                + "/" + player.GetCurrentActionDirection(Fighter.UpperBody) + ", guard " + player.CurrentGuardMode;
            if (line == _last) return;
            _last = line;
            Write(line);
        }

        public static void Weapon(WeaponComponentData usage, Weapon ours)
        {
            if (usage == null) return;
            string line = "weapon " + usage.WeaponClass + " usage " + usage.ItemUsage + ": length " + usage.WeaponLength + ", swing speed " + usage.SwingSpeed
                + ", thrust speed " + usage.ThrustSpeed + ", balance " + usage.WeaponBalance + ", centre of mass " + usage.CenterOfMass
                + ", inertia " + usage.TotalInertia + ", handling " + usage.Handling + " -> " + ours.WeightKg.ToString("0.00") + " kg, balance " + ours.Balance.ToString("0.00");
            lock (Gate) if (!Weapons.Add(line)) return;
            Write(line);
        }

        /// <summary>Main thread.</summary>
        public static void ShowMessages()
        {
            lock (Gate)
                while (Messages.Count > 0)
                    InformationManager.DisplayMessage(new InformationMessage("Combat: " + Messages.Dequeue(), Color.FromUint(0xFFF0E0A0)));
        }

        public static void Save()
        {
            string text;
            lock (Gate)
            {
                if (Lines.Count == 0) return;
                text = string.Join(Environment.NewLine, Lines);
                Lines.Clear();
                Weapons.Clear();
                Errors.Clear();
                _last = "";
            }
            SaveFile("combat-test.txt", "Overhaul Combat " + SubModule.Version + ", " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + (Hooks.DamageIsThere ? ", with Damage" : ", on its own") + Environment.NewLine + text
                + Environment.NewLine + Environment.NewLine, append: true);
        }

        public static void SaveFile(string name, string text, bool append)
        {
            try
            {
                string folder = System.IO.Path.Combine(System.IO.Path.GetFullPath(System.IO.Path.Combine(BasePath.Name, "Modules")), "OverhaulCombat", "Reports");
                Directory.CreateDirectory(folder);
                string path = System.IO.Path.Combine(folder, name);
                if (append) File.AppendAllText(path, text, Encoding.UTF8);
                else File.WriteAllText(path, text, Encoding.UTF8);
            }
            catch (Exception)
            {
                // The messages on screen already told the player what matters.
            }
        }
    }
}
