using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace OverhaulDamage.Rules
{
    /// <summary>One hit our rules worked out, as hits-(time).csv shows it. Everything is kept as it is; text is made after the battle.</summary>
    public sealed class HitRecord
    {
        public Strike Strike;
        public Contact Contact;
        public float Wound, Bruise, Blow, KnockDownPower, ArmourStrength;
        public bool Internal, FoundGap;
        public ArmourMaterial StoppedBy;

        /// <summary>Seconds into the battle.</summary>
        public float Time;
        public int Attacker = -1, Victim = -1;
        public string AttackerTroop, VictimTroop, Weapon;
        public bool AttackerMounted, VictimMounted, AttackerPlayer, VictimPlayer, Friend, ShieldOnBack, Missile;
        /// <summary>Metres between the two men.</summary>
        public float DistanceM;
        /// <summary>How far through its movement the attack was, 0 to 1, and the engine's own remark about the hit.</summary>
        public float Progress;
        public string Remark;
        public float VictimHealth;

        /// <summary>How open the victim was as Combat told us, 0 to 1. Null = nobody knew, or it doesn't count for this hit.</summary>
        public float? Open;

        /// <summary>Condition the hit took off the armour of this spot, and what was left after it; see HitRules.WearOf. Null = no armour there.</summary>
        public float? ArmourLost, ArmourLeft;

        /// <summary>"lying", "rising" or "rising early" when he wasn't on his feet, and the armour points on this spot, all pieces together.</summary>
        public string Down;
        public float ArmourPoints;

        /// <summary>What our rules worked out, before perks, the difficulty setting and rounding, and that setting's share for this victim.</summary>
        public float DamageRules;
        public float? Difficulty;

        /// <summary>
        /// Melee on foot, only to measure where the weapon was: metres from the attacker's shoulder to the hand, from the hand to the spot that was hit, and how
        /// much of that runs along the weapon by the engine's own direction. Null when it couldn't be read.
        /// </summary>
        public float? HandShoulderM, HandSpotM, HandAlongM;

        public readonly ForceTrace Force = new ForceTrace();

        /// <summary>Health the game really took, or null when it never told us. Known a moment later than the rest.</summary>
        public int? Damage;
        public bool KnockedDown, Fatal;
    }

    /// <summary>
    /// The force of one hit, step by step, in joules. The game works out the force of the spot, multiplies it by what is left of
    /// the attack, by 0.15 for a hit with the arm or the shaft, and by its factor for skill and perks.
    /// </summary>
    public sealed class ForceTrace
    {
        /// <summary>The game's own force for a whole attack, and what it is once held to the spot that hit.</summary>
        public float GameJ, SpotJ;
        /// <summary>For a stab: what our rule for the weight and the hands behind it makes of the force. Above 1 it adds.</summary>
        public float StabShare = 1f;
        /// <summary>The game's factor for skill and perks, and the same without its flat rise with skill.</summary>
        public float GameFactor = 1f, OurFactor = 1f;
        /// <summary>Share of the attack left as the game gave it, after a broken guard, and for the next body. Null = not told.</summary>
        public float? ShareGiven, ShareAfterGuard, ShareNext;
        /// <summary>1, or less when we took out the game's bonus for a full wind-up.</summary>
        public float WindUp = 1f;
        /// <summary>Share of its force the blow had by the man's breath; 1 when rested or not known.</summary>
        public float Breath = 1f;
        /// <summary>What our rules worked with.</summary>
        public float UsedJ;

        /// <summary>What the whole attack would have had after our own cuts.</summary>
        public float WholeJ => SpotJ * StabShare * OurFactor;
        /// <summary>Share of it that arrived, or null when there was none. For a hit with the shaft or arm the game's 0.15 is in it.</summary>
        public float? ShareUsed => WholeJ > 0f ? UsedJ / WholeJ : (float?)null;

        /// <summary>Everything that took force away, ours and the game's.</summary>
        public string Cuts(float angleLoss, bool shaft)
        {
            const float clear = 0.995f;
            var cuts = new List<string>(4);
            if (SpotJ < GameJ * clear) cuts.Add("spot");
            if (StabShare < clear) cuts.Add("light");
            if (OurFactor < GameFactor * clear) cuts.Add("skill");
            if (ShareAfterGuard < (ShareGiven ?? 1f) * clear) cuts.Add("guard");
            if (ShareGiven < clear) cuts.Add("spent");
            if (WindUp < clear) cuts.Add("windup");
            if (Breath < clear) cuts.Add("tired");
            if (ShareUsed < (ShareAfterGuard ?? ShareGiven ?? 1f) * WindUp * Breath * clear) cuts.Add("game");
            if (shaft) cuts.Add("shaft");
            if (angleLoss > 0.005f) cuts.Add("angle");
            return string.Join("+", cuts);
        }
    }

    /// <summary>Anything else worth knowing: contacts that never reach our rules, and men who go down, get up or fall for good.</summary>
    public sealed class EventRecord
    {
        public float Time;
        public string What;
        public int Attacker = -1, Victim = -1;
        public string AttackerTroop, VictimTroop, Part, Note;
        public bool Thrust;
        public float? Progress, ShareGiven, ShareNext;
        public int? Damage;
    }

    /// <summary>Text and names of the battle reports. The same on every PC, whatever its language.</summary>
    public static class BattleReport
    {
        /// <summary>Other modules' tools read these by name: new columns go at the end.</summary>
        public const string HitHeader = "kind,part,thrust,joules,mass,sharpness,skill,toughness,wound,bruise,blow,knockdown,internal,gap,stopped_by,armour_strength,along_m,reported_m,length_m,edge_from_m,point,room_m,angle_loss,shaft"
            + ",time,attacker,victim,attacker_troop,victim_troop,attacker_mounted,victim_mounted,attacker_player,victim_player,friend,weapon,missile,shield_on_back,distance_m,progress,remark,health,damage,knocked_down,fatal"
            + ",share_given,share_after_guard,share_used,share_next,force_game,force_spot,stab_share,factor_game,factor_ours,force_whole,force_used,cuts,blow_strength,open,armour_lost,armour_left,down,armour_points,damage_rules,difficulty,hand_shoulder_m,hand_spot_m,hand_along_m";
        public const string EventHeader = "time,what,attacker,victim,attacker_troop,victim_troop,part,thrust,progress,share_given,share_next,damage,note";

        public static string Hits(IEnumerable<HitRecord> hits) => Table(HitHeader, hits, Line);
        public static string Events(IEnumerable<EventRecord> events) => Table(EventHeader, events, Line);

        private static string Table<T>(string header, IEnumerable<T> rows, Func<T, string> line)
        {
            var text = new StringBuilder(header).AppendLine();
            foreach (T row in rows) text.AppendLine(line(row));
            return text.ToString();
        }

        public static string Line(HitRecord h)
        {
            Strike s = h.Strike; Contact c = h.Contact; ForceTrace f = h.Force;
            return string.Join(",",
                s.Kind, s.Part, s.Thrust, N(s.EnergyJ, "0"), N(s.MassKg), N(s.Sharpness), N(s.Skill), N(s.Toughness), N(h.Wound, "0.0"), N(h.Bruise, "0.0"), N(h.Blow, "0"), N(h.KnockDownPower),
                h.Internal, h.FoundGap, h.StoppedBy, N(h.ArmourStrength), N(c.AlongM), N(c.ReportedM), N(c.LengthM), N(c.EdgeFromM), c.Point, N(c.RoomM), N(s.AngleLoss), s.Shaft,
                N(h.Time), I(h.Attacker), I(h.Victim), T(h.AttackerTroop), T(h.VictimTroop), h.AttackerMounted, h.VictimMounted, h.AttackerPlayer, h.VictimPlayer, h.Friend, T(h.Weapon), h.Missile, h.ShieldOnBack,
                N(h.DistanceM), N(h.Progress, "0.000"), T(h.Remark), N(h.VictimHealth, "0"), I(h.Damage), h.KnockedDown, h.Fatal,
                N(f.ShareGiven, "0.000"), N(f.ShareAfterGuard, "0.000"), N(f.ShareUsed, "0.000"), N(f.ShareNext, "0.000"), N(f.GameJ, "0.0"), N(f.SpotJ, "0.0"), N(f.StabShare, "0.000"), N(f.GameFactor, "0.000"), N(f.OurFactor, "0.000"), N(f.WholeJ, "0.0"), N(f.UsedJ, "0.0"), f.Cuts(s.AngleLoss, s.Shaft), N(f.Breath, "0.000"), N(h.Open), N(h.ArmourLost, "0.000"), N(h.ArmourLeft, "0.000"), T(h.Down), N(h.ArmourPoints, "0"), N(h.DamageRules, "0.0"), N(h.Difficulty, "0.000"), N(h.HandShoulderM), N(h.HandSpotM), N(h.HandAlongM));
        }

        public static string Line(EventRecord e) => string.Join(",", N(e.Time), T(e.What), I(e.Attacker), I(e.Victim), T(e.AttackerTroop), T(e.VictimTroop), T(e.Part), e.Thrust,
            N(e.Progress, "0.000"), N(e.ShareGiven, "0.000"), N(e.ShareNext, "0.000"), I(e.Damage), T(e.Note));

        /// <summary>Empty when nobody knows. A minus sign or a decimal comma of the PC's own language would break the file.</summary>
        private static string N(float? value, string form = "0.00") => value?.ToString(form, CultureInfo.InvariantCulture) ?? "";
        private static string I(int? value) => value?.ToString(CultureInfo.InvariantCulture) ?? "";
        private static string T(string text) => text?.Replace(',', ' ').Replace('\r', ' ').Replace('\n', ' ') ?? "";

        private const string Form = "yyyy-MM-dd_HH-mm-ss", End = ".csv";
        public const string HitsName = "hits-", EventsName = "events-";

        public static string NameFor(string kind, DateTime when) => kind + when.ToString(Form, CultureInfo.InvariantCulture) + End;

        /// <summary>All but the newest of this kind. Only names we make ourselves: anything else in the folder is never ours to delete.</summary>
        public static IReadOnlyList<string> TooMany(string kind, IEnumerable<string> names, int keep) =>
            names.Where(n => IsOurs(kind, n)).OrderByDescending(n => n, StringComparer.Ordinal).Skip(Math.Max(1, keep)).ToList();

        private static bool IsOurs(string kind, string name) =>
            name.Length == kind.Length + Form.Length + End.Length && name.StartsWith(kind, StringComparison.Ordinal) && name.EndsWith(End, StringComparison.Ordinal)
            && DateTime.TryParseExact(name.Substring(kind.Length, Form.Length), Form, CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
    }
}
