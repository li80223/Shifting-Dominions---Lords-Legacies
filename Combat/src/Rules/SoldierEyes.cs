using System;

namespace OverhaulCombat
{
    /// <summary>What somebody, such as Battle AI, wants of a soldier's guard for a moment.</summary>
    public enum GuardIntent
    {
        /// <summary>Combat decides alone.</summary>
        None,
        /// <summary>He guards when threatened, and begins no blows.</summary>
        DefendFirst,
        /// <summary>He guards, and strikes only when his enemy stands open.</summary>
        Threaten,
        /// <summary>A blow comes before his guard.</summary>
        Attack
    }

    /// <summary>
    /// How a soldier picks the side of his guard. He watches one attack at a time, needs time to see which side it comes from, and may
    /// be wrong; then he notices a little later. Until he has answered, his guard stays where it was. Nobody knows a side at once.
    /// </summary>
    public sealed class SoldierEyes
    {
        private int _watched = int.MinValue;
        private Side _attack = Side.None, _next;
        private float _answers, _corrects, _lastSeen = float.NegativeInfinity;
        private bool _stab, _answered;

        /// <summary>Where he holds his guard, or would raise it. He keeps it between attacks.</summary>
        public Side Side { get; private set; } = Side.Up;

        /// <summary>He has seen the attack coming and wants his guard up.</summary>
        public bool Alert(float now) => _answered && now - _lastSeen <= Tuning.EyesLinger;

        /// <summary>He has seen that it is a stab: no side of the guard stops it.</summary>
        public bool SeesStab(float now) => Alert(now) && _stab;

        /// <summary>How often he sees the right side.</summary>
        public static float Right(float skill, float tired, int foes) =>
            (Tuning.EyesRight + Tuning.EyesRightSkill * Blocking.Clamp01(skill / 300f)) * (1f - Tuning.EyesTired * Blocking.Clamp01(tired))
            / (1f + Tuning.EyesFoesWrong * Math.Max(0, foes - 1));

        /// <summary>Seconds until he answers. A side changed under his eyes, and more than one enemy, cost him more.</summary>
        public static float Reaction(float skill, float tired, int foes, bool changed, float roll) =>
            SoldierGuard.Reaction(skill, tired) * (Tuning.EyesQuickest + (Tuning.EyesSlowest - Tuning.EyesQuickest) * Blocking.Clamp01(roll))
            * (1f + Tuning.EyesFoesSlow * Math.Max(0, foes - 1)) * (changed ? Tuning.EyesFooled : 1f);

        /// <param name="attack">The side the attack comes from; the engine's "down" is always a stab.</param>
        /// <param name="foes">Enemies near enough to strike him.</param>
        /// <param name="how">0 to 1: how quick he is this time.</param>
        /// <param name="which">0 to 1: whether he sees it right.</param>
        public void See(int attacker, Side attack, bool stab, float skill, float tired, int foes, float how, float which, float now)
        {
            if (attack == Side.None) return;
            bool same = attacker == _watched && now - _lastSeen <= Tuning.EyesLinger;
            _lastSeen = now;
            if (!same || attack != _attack || stab != _stab)
            {
                float reaction = Reaction(skill, tired, foes, same, how), right = Right(skill, tired, foes);
                _watched = attacker;
                _attack = attack;
                _stab = stab;
                // Fooled by a change, he keeps his guard up on the old side.
                _answered &= same;
                _answers = now + reaction;
                bool sees = which < right;
                _next = stab ? Side.None : sees ? GuardTurn.Against(attack) : Other(GuardTurn.Against(attack), (which - right) / Math.Max(0.001f, 1f - right) < 0.5f);
                _corrects = sees || stab ? float.PositiveInfinity : _answers + reaction * Tuning.EyesCorrects;
            }
            if (now >= _corrects) { _next = GuardTurn.Against(_attack); _corrects = float.PositiveInfinity; }
            if (now < _answers) return;
            _answered = true;
            if (_next != Side.None) Side = _next;
        }

        /// <summary>One of the two sides that are wrong.</summary>
        private static Side Other(Side right, bool first) =>
            right == Side.Up ? (first ? Side.Left : Side.Right) : right == Side.Left ? (first ? Side.Up : Side.Right) : first ? Side.Up : Side.Left;
    }

    /// <summary>How often the engine and our rules agreed about a blow, and what we made of it when they didn't.</summary>
    public sealed class BlockCount
    {
        private readonly object _gate = new object();
        private readonly System.Collections.Generic.SortedDictionary<string, int> _why = new System.Collections.Generic.SortedDictionary<string, int>();
        private int _agreed;

        /// <returns>True when the two disagreed.</returns>
        public bool Add(bool gameStops, Defence ours, string why)
        {
            bool stops = !Blocking.Passes(ours);
            lock (_gate)
            {
                if (stops == gameStops) { _agreed++; return false; }
                string what = (gameStops ? "block made a hit" : "hit made a block") + (why == "" ? "" : " (" + why + ")");
                _why.TryGetValue(what, out int n);
                _why[what] = n + 1;
                return true;
            }
        }

        public void Clear() { lock (_gate) { _why.Clear(); _agreed = 0; } }

        public override string ToString()
        {
            lock (_gate)
            {
                if (_agreed + _why.Count == 0) return "";
                string line = "the game and our rules agreed on " + _agreed + " blows that met a guard";
                foreach (var one in _why) line += "; " + one.Key + ": " + one.Value;
                return line;
            }
        }
    }
}
