using System;
using System.Collections.Generic;
using System.Linq;

namespace OverhaulBattleAI.Rules
{
    /// <summary>One man on the field, as pairing sees him. Leave out whoever is down. Ids are never negative; -1 means nobody.</summary>
    public struct PairMan
    {
        public int Id, Side;
        public float X, Y;
        /// <summary>We choose his opponent. False for the player, riders, archers and whoever is left to the game: they only count.</summary>
        public bool Decides;
        /// <summary>He runs away: nobody's opponent any more.</summary>
        public bool Flees;
        /// <summary>How far he hits, from middle to middle, his quick step included.</summary>
        public float ReachM;
        /// <summary>Health times breath, 0 to 1.</summary>
        public float Fit;
        /// <summary>He has a place in a formation that isn't charging, where it is, and how far he may leave it.</summary>
        public bool HasPlace;
        public float PlaceX, PlaceY, LeashM;
        /// <summary>The enemy who struck at him within the last second, or strikes now. If several, any other than his opponent.</summary>
        public int AttackedBy;
        /// <summary>Only for those we don't decide for: whom he fights, as far as one can tell.</summary>
        public int Fights;
    }

    public enum PairRole
    {
        /// <summary>No opponent. He keeps his place or waits, and guards against <see cref="Paired.Watches"/>.</summary>
        Free,
        /// <summary>This enemy is his.</summary>
        Main,
        /// <summary>The enemy is a friend's, and he helps.</summary>
        Helper
    }

    /// <summary>Why a man got his opponent, or lost the last one.</summary>
    public enum PairCause
    {
        None,
        // Got one.
        Met, HelpsFriend, TakesOver, FoundOwn, Attacked, Nearer,
        // Lost one.
        Down, Fled, TooFar, PlaceForbids, LetGo
    }

    /// <summary>The answer for one man.</summary>
    public struct Paired
    {
        public int Man, Opponent;
        public PairRole Role;
        /// <summary>The friend he helps, or -1.</summary>
        public int Helps;
        /// <summary>Whom to face: his opponent, or for a free man whoever attacks him or is nearest. -1 = nobody near.</summary>
        public int Watches;
        /// <summary>Opponent or role changed with this update; why the old one ended, and why he has this one.</summary>
        public bool Changed;
        public PairCause Ended, Began;
        /// <summary>Seconds he has had this opponent.</summary>
        public float For;
    }

    /// <summary>
    /// Who fights whom. Everyone keeps his opponent until there is a reason to change; who has none helps a friend, if his place in the
    /// formation allows it. It says nothing about how they fight. One for the whole battle, both sides, asked a few times a second. The order
    /// of the men doesn't matter.
    /// </summary>
    public sealed class Pairing
    {
        private sealed class Bond
        {
            public int Foe = -1;
            public PairRole Role;
            public PairCause Ended, Began;
            public float Since, Turned = float.NegativeInfinity, Good, Near;
        }

        /// <summary>Who is at one enemy.</summary>
        private sealed class Around { public int Main = -1, Helpers; }

        private readonly Dictionary<int, Bond> _bonds = new Dictionary<int, Bond>();
        private readonly Dictionary<int, PairMan> _men = new Dictionary<int, PairMan>();
        private readonly Dictionary<int, Around> _around = new Dictionary<int, Around>();
        private readonly Dictionary<int, int> _foesOn = new Dictionary<int, int>();
        private List<PairMan> _all = new List<PairMan>();
        /// <summary>Everyone near a man, worked out once per update for those who ask.</summary>
        private readonly Dictionary<int, List<PairMan>> _near = new Dictionary<int, List<PairMan>>();
        private float _now;

        /// <summary>Ends a man's bond, for a new order. The next update gives him a new one, perhaps the same.</summary>
        public void LetGo(int man) { if (_bonds.TryGetValue(man, out Bond b) && b.Foe >= 0) Drop(b, PairCause.LetGo); }

        /// <summary>One answer for each man with <see cref="PairMan.Decides"/>, by id.</summary>
        public List<Paired> Update(IEnumerable<PairMan> men, float now)
        {
            _now = now;
            _all = men.OrderBy(m => m.Id).ToList();
            _men.Clear(); _around.Clear(); _foesOn.Clear(); _near.Clear();
            foreach (PairMan m in _all) _men[m.Id] = m;
            foreach (int gone in _bonds.Keys.Where(i => !_men.TryGetValue(i, out PairMan m) || !m.Decides).ToList()) _bonds.Remove(gone);
            List<PairMan> deciding = _all.Where(m => m.Decides).ToList();
            var before = new Dictionary<int, (int Foe, PairRole Role)>();
            foreach (PairMan m in deciding)
            {
                if (!_bonds.TryGetValue(m.Id, out Bond b)) _bonds[m.Id] = b = new Bond();
                before[m.Id] = (b.Foe, b.Role);
                Check(m, b);
            }

            foreach (PairMan m in deciding) if (_bonds[m.Id].Role == PairRole.Main) At(_bonds[m.Id].Foe).Main = m.Id;
            // Those left to the game count where they really fight, not where they are only heading.
            foreach (PairMan m in _all)
                if (!m.Decides && !m.Flees && _men.TryGetValue(m.Fights, out PairMan foe) && foe.Side != m.Side && Gap(m, foe) <= PairingTuning.ContactM)
                {
                    if (At(foe.Id).Main < 0) At(foe.Id).Main = m.Id; else At(foe.Id).Helpers++;
                    Count(foe.Id);
                }
            foreach (PairMan m in deciding)
            {
                Bond b = _bonds[m.Id];
                if (b.Role == PairRole.Helper) At(b.Foe).Helpers++;
                if (b.Foe >= 0) Count(b.Foe);
            }

            foreach (PairMan m in deciding) TurnsToAttacker(m, _bonds[m.Id]);
            TakeOver(deciding);
            FindOpponents(deciding);
            if (PairingTuning.HelpsFriends) FindFriends(deciding);
            return deciding.Select(m => Answer(m, before[m.Id])).ToList();
        }

        // ---- Keeping ----

        private void Check(in PairMan m, Bond b)
        {
            if (b.Foe < 0) return;
            if (!_men.TryGetValue(b.Foe, out PairMan foe)) { Drop(b, PairCause.Down); return; }
            if (foe.Flees || m.Flees || foe.Side == m.Side) { Drop(b, PairCause.Fled); return; }
            float gap = Gap(m, foe);
            bool allowed = Allows(m, foe, PairingTuning.PlaceSlackM);
            if (gap <= PairingTuning.KeepsM && allowed) b.Good = _now;
            else if (_now - b.Good >= PairingTuning.LostAfter) { Drop(b, allowed ? PairCause.TooFar : PairCause.PlaceForbids); return; }
            if (gap <= PairingTuning.ContactM) b.Near = _now;
        }

        /// <summary>Someone else strikes at him: he turns to him, unless his own opponent could hit him now.</summary>
        private void TurnsToAttacker(in PairMan m, Bond b)
        {
            if (m.Flees || m.AttackedBy == b.Foe || !_men.TryGetValue(m.AttackedBy, out PairMan by) || !Fair(m, by, PairingTuning.KeepsM)) return;
            if (b.Role == PairRole.Main)
            {
                if (_now - b.Turned < PairingTuning.TurnsApart) return;
                PairMan foe = _men[b.Foe];
                if (Gap(m, foe) <= foe.ReachM + PairingTuning.OutOfHisReachM) return;
            }
            // Also in defence no more men on one than allowed: then he only guards against him.
            Around on = At(by.Id);
            if (on.Main >= 0 && on.Helpers >= PairingTuning.HelpersMost) return;
            Take(m, b, by.Id, on.Main < 0 ? PairRole.Main : PairRole.Helper, PairCause.Attacked);
        }

        /// <summary>A friend is gone from the fight: his helper takes the enemy on.</summary>
        private void TakeOver(List<PairMan> deciding)
        {
            foreach (PairMan m in deciding.Where(m => _bonds[m.Id].Role == PairRole.Helper).OrderBy(m => Gap(m, _men[_bonds[m.Id].Foe])).ThenBy(m => m.Id).ToList())
                if (At(_bonds[m.Id].Foe).Main < 0) Take(m, _bonds[m.Id], _bonds[m.Id].Foe, PairRole.Main, PairCause.TakesOver);
        }

        // ---- Finding ----

        /// <summary>Both sides at once, the best match on the field first, so that two who meet take each other.</summary>
        private void FindOpponents(List<PairMan> deciding)
        {
            var pairs = new List<(float Cost, int Low, int High, int Man, int Foe)>();
            foreach (PairMan m in deciding)
            {
                if (m.Flees) continue;
                Bond b = _bonds[m.Id];
                bool never = b.Role == PairRole.Main && _now - b.Near >= PairingTuning.NeverMetAfter;
                if (b.Role == PairRole.Main && !never) continue;
                if (b.Role == PairRole.Helper && _now - b.Since < PairingTuning.HelpsAtLeast) continue;
                foreach (PairMan foe in Near(m))
                {
                    if (foe.Id == b.Foe || !Fair(m, foe, PairingTuning.SeeksM) || At(foe.Id).Main >= 0) continue;
                    float gap = Gap(m, foe);
                    if (never && gap > Gap(m, _men[b.Foe]) - PairingTuning.NearerByM) continue;
                    bool blocked = InTheWay(m, foe);
                    if (blocked && m.HasPlace) continue;
                    float cost = gap + (blocked ? PairingTuning.CostsInTheWay : 0);
                    if (m.AttackedBy == foe.Id) cost -= PairingTuning.WorthAttacksMe;
                    int his = FoeOf(foe);
                    if (his == m.Id) cost -= PairingTuning.WorthFacesMe;
                    else if (_men.TryGetValue(his, out PairMan friend) && friend.Side == m.Side && FoeOf(friend) >= 0 && FoeOf(friend) != foe.Id) cost -= PairingTuning.WorthSavesFriend;
                    pairs.Add((cost, Math.Min(m.Id, foe.Id), Math.Max(m.Id, foe.Id), m.Id, foe.Id));
                }
            }
            pairs.Sort();
            var done = new HashSet<int>();
            foreach (var p in pairs)
            {
                if (done.Contains(p.Man) || At(p.Foe).Main >= 0) continue;
                Bond b = _bonds[p.Man];
                Take(_men[p.Man], b, p.Foe, PairRole.Main, b.Role == PairRole.Main ? PairCause.Nearer : b.Role == PairRole.Helper ? PairCause.FoundOwn : PairCause.Met);
                done.Add(p.Man);
            }
        }

        /// <summary>Whoever is left helps the friend who needs it most, as far as his place lets him.</summary>
        private void FindFriends(List<PairMan> deciding)
        {
            var joins = new List<(float Cost, int Man, int Foe)>();
            foreach (PairMan m in deciding)
            {
                if (m.Flees || _bonds[m.Id].Foe >= 0 || m.Fit < PairingTuning.HelpsFromFit) continue;
                foreach (PairMan foe in Near(m))
                {
                    if (!Fair(m, foe, PairingTuning.SeeksM) || !_men.TryGetValue(At(foe.Id).Main, out PairMan friend)) continue;
                    bool blocked = InTheWay(m, foe);
                    if (blocked && m.HasPlace) continue;
                    _foesOn.TryGetValue(friend.Id, out int on);
                    float cost = Gap(m, foe) + (blocked ? PairingTuning.CostsInTheWay : 0)
                        - PairingTuning.WorthPerFoe * Math.Min(PairingTuning.FoesCount, Math.Max(0, on - 1)) - PairingTuning.WorthSpent * (1 - Num.Clamp01(friend.Fit));
                    joins.Add((cost, m.Id, foe.Id));
                }
            }
            joins.Sort();
            foreach (var j in joins)
                if (_bonds[j.Man].Foe < 0 && At(j.Foe).Helpers < PairingTuning.HelpersMost) Take(_men[j.Man], _bonds[j.Man], j.Foe, PairRole.Helper, PairCause.HelpsFriend);
        }

        // ---- Small things ----

        private void Take(in PairMan m, Bond b, int foe, PairRole role, PairCause why)
        {
            if (b.Foe >= 0)
            {
                Around old = At(b.Foe);
                if (b.Role == PairRole.Main) old.Main = -1; else old.Helpers--;
                _foesOn[b.Foe]--;
            }
            if (b.Foe != foe) { b.Since = b.Good = b.Near = _now; if (b.Foe >= 0) b.Turned = _now; }
            b.Foe = foe; b.Role = role; b.Began = why;
            if (role == PairRole.Main) At(foe).Main = m.Id; else At(foe).Helpers++;
            Count(foe);
        }

        private static void Drop(Bond b, PairCause why) { b.Foe = -1; b.Role = PairRole.Free; b.Ended = why; b.Began = PairCause.None; }

        private Paired Answer(in PairMan m, (int Foe, PairRole Role) before)
        {
            Bond b = _bonds[m.Id];
            var a = new Paired { Man = m.Id, Opponent = b.Foe, Role = b.Role, Helps = -1, Watches = b.Foe, Began = b.Began, Ended = b.Ended, Changed = b.Foe != before.Foe || b.Role != before.Role, For = b.Foe < 0 ? 0 : _now - b.Since };
            b.Ended = PairCause.None;
            if (b.Role == PairRole.Helper) a.Helps = At(b.Foe).Main;
            if (b.Foe >= 0) return a;
            if (_men.TryGetValue(m.AttackedBy, out PairMan by) && by.Side != m.Side) { a.Watches = by.Id; return a; }
            float least = PairingTuning.SeeksM;
            foreach (PairMan foe in Near(m))
                if (foe.Side != m.Side && !foe.Flees && Gap(m, foe) < least) { least = Gap(m, foe); a.Watches = foe.Id; }
            return a;
        }

        private List<PairMan> Near(in PairMan m)
        {
            if (_near.TryGetValue(m.Id, out List<PairMan> near)) return near;
            _near[m.Id] = near = new List<PairMan>();
            for (int i = 0; i < _all.Count; i++) if (Gap(m, _all[i]) <= PairingTuning.SeeksM) near.Add(_all[i]);
            return near;
        }

        private int FoeOf(in PairMan m) => m.Decides ? _bonds[m.Id].Foe : m.Fights;

        private Around At(int foe)
        {
            if (!_around.TryGetValue(foe, out Around a)) _around[foe] = a = new Around();
            return a;
        }

        private void Count(int foe) { _foesOn.TryGetValue(foe, out int n); _foesOn[foe] = n + 1; }

        private static float Gap(in PairMan a, in PairMan b) => Length(a.X - b.X, a.Y - b.Y);

        private static float Length(float x, float y) => (float)Math.Sqrt(x * x + y * y);

        private static bool Fair(in PairMan m, in PairMan foe, float within) => foe.Side != m.Side && !foe.Flees && Gap(m, foe) <= within && Allows(m, foe, 0);

        /// <summary>He can hit him without going farther from his place than he may.</summary>
        private static bool Allows(in PairMan m, in PairMan foe, float slack) => !m.HasPlace || Length(foe.X - m.PlaceX, foe.Y - m.PlaceY) <= m.LeashM + m.ReachM + slack;

        private bool InTheWay(in PairMan m, in PairMan foe)
        {
            float gap = Gap(m, foe);
            if (gap < 0.01f) return false;
            float x = (foe.X - m.X) / gap, y = (foe.Y - m.Y) / gap;
            foreach (PairMan f in Near(m))
            {
                if (f.Side != m.Side || f.Id == m.Id || f.Flees) continue;
                float dx = f.X - m.X, dy = f.Y - m.Y, ahead = dx * x + dy * y;
                if (ahead > 0 && ahead < gap && Math.Abs(dx * y - dy * x) < PairingTuning.InTheWayM) return true;
            }
            return false;
        }
    }
}
