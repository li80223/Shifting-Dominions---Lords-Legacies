using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OverhaulDamage.Rules;
using TaleWorlds.Core;
using Skeleton = TaleWorlds.Engine.Skeleton;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace OverhaulDamage
{
    /// <summary>
    /// Every hit our rules worked out and what else happened to the men, for tuning, and the first error of a battle. During the
    /// battle this only fills lists; text and files are made when it is over.
    /// </summary>
    internal static class HitLog
    {
        private static readonly object Gate = new object();
        private static readonly List<HitRecord> HitList = new List<HitRecord>();
        private static readonly List<EventRecord> EventList = new List<EventRecord>();
        private static bool _failed;

        // The game finishes one hit completely, on one thread, before the next: force, then our rules, then the blow, then what is left.
        [ThreadStatic] private static Force _force;
        [ThreadStatic] private static HitRecord _last;
        [ThreadStatic] private static float? _given, _afterGuard, _next;

        /// <summary>The game's steps before our rules see the hit.</summary>
        private struct Force
        {
            public Agent Victim;
            public float Progress, Spot;
            public int Asked;
            public float Game, Held, GameFactor, OurFactor;
        }

        private static float Now => Mission.Current?.CurrentTime ?? 0f;

        /// <summary>
        /// The game asks for the force of up to five spots and keeps the strongest, then may ask all again without the men's
        /// movement, which it only shows. A stab, a missile or a lance is asked for once.
        /// </summary>
        internal static void Magnitude(in AttackInformation attack, in AttackCollisionData hit, float game, float held, int spots)
        {
            if (!Tuning.LogHits && Tuning.GameWindUpForce) return;
            ref Force f = ref _force;
            if (!ReferenceEquals(f.Victim, attack.VictimAgent) || f.Asked == 0 || f.Progress != hit.AttackProgress || f.Spot != hit.CollisionDistanceOnWeapon)
                f = new Force { Victim = attack.VictimAgent, Progress = hit.AttackProgress, Spot = hit.CollisionDistanceOnWeapon, GameFactor = 1f, OurFactor = 1f };
            if (f.Asked++ >= spots) return;
            f.Game = Math.Max(f.Game, game);
            f.Held = Math.Max(f.Held, held);
        }

        /// <summary>The game's factor for skill and perks, asked for last of all, and what we left of it.</summary>
        internal static void Factor(float game, float ours) { _force.GameFactor = game; _force.OurFactor = ours; }

        /// <summary>The force of the whole attack on this man as we gave it to the game, before the game counts what is left of it. 0 = not known.</summary>
        internal static float Whole(Agent victim) => ReferenceEquals(_force.Victim, victim) && _force.Asked > 0 ? _force.Held * _force.OurFactor : 0f;

        /// <summary>The next hit must not find the last one's figures.</summary>
        internal static void ForgetForce() => _force = default;

        /// <summary>What is known when the hit begins. Null when nothing is written down.</summary>
        internal static HitRecord Begin(in AttackInformation attack, in AttackCollisionData hit, float joulesPerMagnitude, float factor, float stabShare)
        {
            Force force = _force;
            _force = default;
            if (!Tuning.LogHits) return null;
            try { return Known(in attack, in hit, in force, joulesPerMagnitude, factor, stabShare); }
            catch (Exception e) { Error(e); return null; }
        }

        private static HitRecord Known(in AttackInformation attack, in AttackCollisionData hit, in Force force, float joulesPerMagnitude, float factor, float stabShare)
        {
            Agent by = attack.AttackerAgent, victim = attack.VictimAgent;
            var h = new HitRecord
            {
                Time = Now, Attacker = by?.Index ?? -1, Victim = victim.Index, AttackerTroop = by?.Character?.StringId, VictimTroop = victim.Character?.StringId,
                AttackerMounted = attack.DoesAttackerHaveMountAgent, VictimMounted = attack.DoesVictimHaveMountAgent, AttackerPlayer = by != null && Soldiers.IsPlayer(by), VictimPlayer = Soldiers.IsPlayer(victim),
                Friend = attack.IsFriendlyFire, Weapon = attack.AttackerWeapon.Item?.StringId, Missile = hit.IsMissile, ShieldOnBack = hit.CollidedWithShieldOnBack,
                DistanceM = (attack.AttackerAgentPosition - attack.VictimAgentPosition).Length, Progress = hit.AttackProgress,
                Remark = hit.CollisionHitResultFlags == CombatHitResultFlags.NormalHit ? null : hit.CollisionHitResultFlags.ToString().Replace(", ", "+"), VictimHealth = attack.VictimAgentHealth,
                Difficulty = attack.CombatDifficultyMultiplier
            };
            if (ReferenceEquals(force.Victim, victim) && force.Asked > 0)
            {
                // The rule for hands and weight is in our figure per magnitude; here it is a step of its own.
                float plain = joulesPerMagnitude * factor / stabShare;
                h.Force.GameJ = force.Game * plain; h.Force.SpotJ = force.Held * plain;
                h.Force.GameFactor = force.GameFactor; h.Force.OurFactor = force.OurFactor;
            }
            h.Force.StabShare = stabShare;
            return h;
        }

        internal static void Add(HitRecord h, in Strike s, HitResult r, in Contact c, float strength, IReadOnlyList<ArmourPiece> armour)
        {
            if (h == null) return;
            h.Strike = s; h.Contact = c; h.ArmourStrength = strength; h.Force.UsedJ = s.EnergyJ;
            h.Wound = r.Wound; h.Bruise = r.Bruise; h.Blow = r.Blow; h.KnockDownPower = r.KnockDownPower; h.Internal = r.Internal; h.FoundGap = r.FoundGap; h.StoppedBy = r.StoppedBy;
            if (HitRules.WearOf(r, armour) is (float lost, float left)) { h.ArmourLost = lost; h.ArmourLeft = left; }
            if (armour != null) for (int i = 0; i < armour.Count; i++) h.ArmourPoints += armour[i].Value;
            if (Soldiers.TryGet(h.Victim, out Soldier he)) h.Down = he.Body.IsHelpless ? "lying" : he.Body.RisesEarly ? "rising early" : he.Rising ? "rising" : null;
            h.DamageRules = r.Damage;
            _last = h;
            lock (Gate) if (HitList.Count < Tuning.MostLogged) HitList.Add(h);
        }

        /// <summary>The game asks how much of the attack is left: once when a guard breaks, and once after every contact.</summary>
        internal static void Share(float before, float after, bool guard)
        {
            if (guard) { _given = before; _afterGuard = after; _next = null; return; }
            if (_afterGuard == null) _given = before;
            _next = after;
        }

        /// <summary>The blow has landed: what the game took, after everything.</summary>
        internal static void Landed(Agent attacker, Agent victim, int damage, bool down, in AttackCollisionData hit)
        {
            HitRecord h = LastOf(attacker, victim);
            if (h == null) return;
            h.Damage = damage; h.KnockedDown = down;
            h.Fatal = damage > 0 && h.VictimHealth - damage < 1f;
            if (_measures && !h.Missile && !h.AttackerMounted && !h.VictimMounted) Measure(h, attacker, in hit);
        }

        private static bool _measures = true;

        /// <summary>Where the hand was when the weapon touched, as the skeleton stands in this frame. Only for the report, and never tried again after an error.</summary>
        private static void Measure(HitRecord h, Agent attacker, in AttackCollisionData hit)
        {
            try
            {
                MBAgentVisuals visuals = attacker?.AgentVisuals;
                Skeleton bones = visuals?.GetSkeleton();
                sbyte hand = attacker?.Monster?.MainHandItemBoneIndex ?? -1;
                if (bones is null || hand < 0) return;
                Vec3 at = visuals.GetGlobalFrame().TransformToParent(bones.GetBoneEntitialFrameWithIndex(hand)).origin, spot = hit.CollisionGlobalPosition - at;
                h.HandShoulderM = (at - (attacker.Position + Vec3.Up * Tuning.ShoulderM)).Length;
                h.HandSpotM = spot.Length;
                h.HandAlongM = Vec3.DotProduct(spot, hit.WeaponRotUp);
            }
            catch (Exception e) { _measures = false; Error(e); }
        }

        /// <summary>The last step of every melee contact, also of those our rules never saw: blocked, parried, a friend, a kick, a wall.</summary>
        internal static void Met(Agent attacker, Agent victim, bool cancelled, in AttackCollisionData hit)
        {
            float? given = _given, afterGuard = _afterGuard, next = _next;
            _given = _afterGuard = _next = null;
            if (!Tuning.LogHits) return;
            HitRecord h = LastOf(attacker, victim);
            _last = null;
            if (h != null) { h.Force.ShareGiven = given; h.Force.ShareAfterGuard = afterGuard; h.Force.ShareNext = next; return; }
            // The weapon got past a guard and hasn't met a body yet. The damage the game shows here is never taken: the hit itself follows, or none.
            bool pastGuard = afterGuard != null && next == null;
            string what = pastGuard ? "past guard" : hit.AttackBlockedWithShield ? "shield" : hit.CollisionResult == CombatCollisionResult.Parried ? "parried" : hit.CollisionResult == CombatCollisionResult.Blocked ? "blocked"
                : hit.CollisionResult == CombatCollisionResult.ChamberBlocked ? "chamber" : victim == null ? "object" : cancelled && attacker != null && attacker.IsFriendOf(victim) ? "friend"
                : hit.IsAlternativeAttack ? "kick" : victim.IsMount ? "horse" : "other";
            Add(new EventRecord { What = what, Thrust = hit.StrikeType == (int)StrikeType.Thrust, Part = victim == null || pastGuard ? null : hit.VictimHitBodyPart.ToString(), Progress = hit.AttackProgress, ShareGiven = given, ShareNext = pastGuard ? afterGuard : next, Damage = pastGuard ? (int?)null : hit.InflictedDamage }, attacker, victim);
        }

        /// <summary>Something that happened to a man: down, up, killed, unconscious...</summary>
        internal static void Man(string what, Agent by, Agent man, string note = null)
        {
            if (Tuning.LogHits) Add(new EventRecord { What = what, Note = note }, by, man);
        }

        private static void Add(EventRecord e, Agent attacker, Agent victim)
        {
            e.Time = Now;
            e.Attacker = attacker?.Index ?? -1; e.Victim = victim?.Index ?? -1;
            e.AttackerTroop = attacker?.Character?.StringId; e.VictimTroop = victim?.Character?.StringId;
            lock (Gate) if (EventList.Count < Tuning.MostLogged) EventList.Add(e);
        }

        private static HitRecord LastOf(Agent attacker, Agent victim)
        {
            HitRecord h = _last;
            return h != null && victim != null && h.Victim == victim.Index && h.Attacker == (attacker?.Index ?? -1) && h.Time == Now ? h : null;
        }

        /// <summary>After the battle. Every battle gets its own files; the oldest go once there are too many.</summary>
        internal static void Save()
        {
            HitRecord[] hits; EventRecord[] events;
            lock (Gate)
            {
                hits = HitList.ToArray(); events = EventList.ToArray();
                HitList.Clear(); EventList.Clear();
                _failed = false;
            }
            _last = null; _force = default; _given = _afterGuard = _next = null;
            if (hits.Length == 0) return;
            try
            {
                DateTime now = DateTime.Now;
                Write(BattleReport.NameFor(BattleReport.HitsName, now), BattleReport.Hits(hits));
                Write(BattleReport.NameFor(BattleReport.EventsName, now), BattleReport.Events(events));
                foreach (string kind in new[] { BattleReport.HitsName, BattleReport.EventsName })
                    foreach (string old in BattleReport.TooMany(kind, Directory.GetFiles(Folder).Select(Path.GetFileName), Tuning.BattlesKept)) File.Delete(Path.Combine(Folder, old));
            }
            catch (Exception)
            {
                // A report is never worth an error in the game.
            }
        }

        /// <summary>A mistake in this module must not end the battle: the game's own rules take that hit instead.</summary>
        internal static void Error(Exception e)
        {
            lock (Gate)
            {
                if (_failed) return;
                _failed = true;
            }
            Write("error.txt", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + Environment.NewLine + e);
            InformationManager.DisplayMessage(new InformationMessage("Damage: an error happened; the game's own rules are used where needed (see Reports\\error.txt)", Colors.Red));
        }

        private static string Folder => Path.Combine(BasePath.Name, "Modules", "OverhaulDamage", "Reports");

        private static void Write(string name, string text)
        {
            try
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllText(Path.Combine(Folder, name), text);
            }
            catch (Exception)
            {
                // Nothing more can be done about a report that can't be written.
            }
        }
    }
}
