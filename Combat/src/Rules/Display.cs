using System;

namespace OverhaulCombat
{
    /// <summary>What the player's last block was, in one word.</summary>
    public enum BlockWord { None, Parried, Blocked, Early, Late, WrongSide, Broken }

    /// <summary>What the small display on foot says and when. Numbers UNDECIDED. The drawing is in StatusView.cs.</summary>
    public static class Display
    {
        /// <summary>1 = as designed. Bigger or smaller, all of it.</summary>
        public static float Size = 1f;
        /// <summary>A bar that is full for so many seconds fades to this much.</summary>
        public static float FadesAfter = 1.5f, Faded = 0.25f;
        /// <summary>Seconds that a word about a block stays, and "You can move".</summary>
        public static float WordStays = 1f, MovesStays = 1.5f;
        /// <summary>Shorter openings aren't shown: after every blow that lands there is one of 0.3 s, and the mark would never rest.</summary>
        public static float OpenLeast = 0.35f;
        /// <summary>Longest time that "Getting up" waits for the game's fall to end.</summary>
        public const float RisesMost = 3f;

        /// <param name="ours">What our rules made of it.</param>
        /// <param name="broke">This blow broke his guard.</param>
        /// <param name="block">His short block; null with a shield, or when he didn't try.</param>
        /// <param name="brief">He has short blocks.</param>
        /// <param name="share">The part of a block's time that is left up close.</param>
        /// <param name="covers">With a shield: it was up.</param>
        public static BlockWord Of(Defence ours, bool broke, bool brief, ShortBlock block, float share, bool stab, bool rightSide, bool covers, float now)
        {
            if (broke) return BlockWord.Broken;
            if (ours == Defence.Parried) return BlockWord.Parried;
            if (ours == Defence.Blocked) return BlockWord.Blocked;
            if (!brief) return covers && !rightSide && !stab ? BlockWord.WrongSide : BlockWord.None;
            if (block == null || block.GivenUp) return BlockWord.None;
            if (now < block.Up) return BlockWord.Late;
            if (stab ? !block.Parries(now, share * Choices.BlockStabs) : !block.Covers(now, share)) return BlockWord.Early;
            return (stab ? block.Side != Side.Left && block.Side != Side.Right : !rightSide) ? BlockWord.WrongSide : ours == Defence.Overpowered ? BlockWord.Broken : BlockWord.None;
        }

        public static string Say(BlockWord word) =>
            word == BlockWord.Parried ? "parried" : word == BlockWord.Blocked ? "blocked" : word == BlockWord.Early ? "too early" : word == BlockWord.Late ? "too late"
            : word == BlockWord.WrongSide ? "wrong side" : word == BlockWord.Broken ? "guard broken" : "";

        /// <summary>He did it right.</summary>
        public static bool Good(BlockWord word) => word == BlockWord.Parried || word == BlockWord.Blocked;

        /// <summary>The name of a key as one reads it on the keyboard, from the engine's name for it.</summary>
        public static string KeyName(string engine)
        {
            if (string.IsNullOrEmpty(engine) || engine == "Invalid") return "";
            switch (engine)
            {
                case "LeftMouseButton": return "Left mouse";
                case "RightMouseButton": return "Right mouse";
                case "MiddleMouseButton": return "Middle mouse";
                case "MouseScrollUp": return "Wheel up";
                case "MouseScrollDown": return "Wheel down";
            }
            if (engine.Length == 2 && engine[0] == 'D' && char.IsDigit(engine[1])) return engine.Substring(1);
            string words = "";
            for (int i = 0; i < engine.Length; i++)
                words += i > 0 && char.IsUpper(engine[i]) && char.IsLower(engine[i - 1]) ? " " + char.ToLowerInvariant(engine[i]) : engine[i].ToString();
            return words;
        }
    }

    /// <summary>The mark that says he can do nothing, and how much of that is left.</summary>
    public sealed class OpenMark
    {
        private float _from, _until = float.NegativeInfinity;

        /// <param name="until">When he can act again, as far as we know now.</param>
        /// <returns>1 at first, 0 when it is over or too short to show.</returns>
        public float Left(float until, float now)
        {
            if (_until < now || _until > now + 60f) { _from = now; _until = until; }
            // Something new on top of it: the bar begins again from full.
            else if (until > _until + 0.1f) { _from = now; _until = until; }
            else _until = until;
            if (!(until > now) || _until - _from < Display.OpenLeast) return 0f;
            return Blocking.Clamp01((until - now) / (_until - _from));
        }
    }

    /// <summary>A bar that is full doesn't need to be looked at.</summary>
    public sealed class Fade
    {
        private float _full, _alpha = 1f;

        public float Update(float share, float dt)
        {
            _full = share >= 0.985f ? _full + dt : 0f;
            float wants = _full > Display.FadesAfter ? Display.Faded : 1f;
            // Back at once, away slowly.
            _alpha = wants > _alpha ? wants : Math.Max(wants, _alpha - dt);
            return _alpha;
        }
    }

    /// <summary>Lying on the ground, getting up, and the moment when he has his body back.</summary>
    public sealed class GroundLine
    {
        private bool _down, _rises;
        private float _since, _movesAt = float.NegativeInfinity, _ends = float.NaN;

        /// <summary>Combat threw or pushed him down for so many seconds. A fall by a blow has no time that we know.</summary>
        public void Fell(float seconds, float now) => _ends = now + seconds;

        /// <param name="key">What gets him up now; empty when nothing does.</param>
        public string Say(in GroundState state, bool falls, string key, float now)
        {
            string plain = Say(state.Down, falls, now);
            if (!state.Down) return plain;
            if (state.Helpless) return "Down, you can't get up";
            string left = ": " + Math.Max(0f, state.Seconds).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " s";
            return state.Rising ? "Getting up" + left : "Down" + left + (state.MayAct && !string.IsNullOrEmpty(key) ? "   " + key + ": get up now" : "");
        }

        /// <param name="down">Damage says that he lies there.</param>
        /// <param name="falls">The game still plays his fall, the second half of which is getting up.</param>
        public string Say(bool down, bool falls, float now)
        {
            if (now < _since) { _down = _rises = false; _since = now; _movesAt = float.NegativeInfinity; _ends = float.NaN; }
            if (down)
            {
                if (!_down) { _down = true; _since = now; if (_ends < now) _ends = float.NaN; }
                _movesAt = float.NegativeInfinity;
                return _ends > now ? "Down: " + (_ends - now).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " s" : "Down";
            }
            if (_down) { _down = false; _rises = true; _since = now; _ends = float.NaN; }
            if (_rises)
            {
                if (falls && now - _since < Display.RisesMost) return "Getting up";
                _rises = false;
                _movesAt = now;
            }
            return now - _movesAt < Display.MovesStays ? "You can move" : "";
        }
    }
}
