using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using Overhaul.Contracts;
using OverhaulCombat;
using TaleWorlds.MountAndBlade;
using GuardIntent = OverhaulCombat.GuardIntent;

/// <summary>
/// Runs the built module and its bridge against the real game and contracts libraries, without the game: is the right thing
/// published, does it stay silent when switched off, and does it cope with Damage being there or not?
/// </summary>
static class Program
{
    static int _failures;

    static void Check(string what, bool ok)
    {
        if (!ok) _failures++;
        Console.WriteLine((ok ? "PASS " : "FAIL ") + what);
    }

    static int Main()
    {
        string game = Environment.GetEnvironmentVariable("GameFolder") ?? @"C:\Program Files (x86)\Steam\steamapps\common\Mount & Blade II Bannerlord";
        string harmony = Environment.GetEnvironmentVariable("HarmonyBin") ?? game + @"\..\..\workshop\content\261550\2859188632\bin\Win64_Shipping_Client";
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        string[] folders = { game + @"\bin\Win64_Shipping_Client", game + @"\Modules\Native\bin\Win64_Shipping_Client",
            harmony, Path.Combine(root, "Combat", "build"),
            Path.Combine(root, "Contracts", "build"), Path.Combine(root, "Damage", "build") };
        AssemblyLoadContext.Default.Resolving += (context, name) =>
        {
            string path = folders.Select(f => Path.GetFullPath(Path.Combine(f, name.Name + ".dll"))).FirstOrDefault(File.Exists);
            return path == null ? null : context.LoadFromAssemblyPath(path);
        };
        Alone();
        OwnBlock();
        TheOlderWay();
        Connected();
        Tiring();
        Broken();
        WithDamage(Path.Combine(root, "Damage", "build", "OverhaulDamage.Contracts.dll"));
        GuardTurning();
        Holding();
        LastWord();
        Committed();
        Bar(Path.Combine(root, "Combat", "GUI", "Prefabs"));
        Console.WriteLine(_failures == 0 ? "All checks passed" : _failures + " checks FAILED");
        return _failures == 0 ? 0 : 1;
    }

    // Each step is its own method, so that a library is only loaded when the step needs it.

    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Alone()
    {
        Assembly module = typeof(Guards).Assembly;
        Check("the module itself doesn't need the contracts", module.GetReferencedAssemblies().All(a => a.Name != "Overhaul.Contracts"));
        Check("it starts with everything switched on", Features.Level == TestLevel.Everything && Features.OwnBlock && Features.Blocks && Features.GuardSpeed && Features.Stabs && Features.Stance && Features.Commit
            && Features.Breath && Features.Exhaustion && Features.TimedParries && Features.Aim && Features.Sprint && Features.Push && Features.Step && Features.Steps && Features.Pace && Features.Grapple && !Choices.StepPlaced);
        var levels = new System.Collections.Generic.List<TestLevel>();
        var overs = new System.Collections.Generic.List<bool>();
        int count = Enum.GetValues(typeof(TestLevel)).Length;
        for (int i = 0; i < count; i++) { overs.Add(Features.Next()); levels.Add(Features.Level); }
        Check("the first F11 is the newer grappling, the others only turn things down, and it says when it starts over", string.Join(" ", levels) == "NewGrappling NoGrapples NoExtras BlockOnly Off Everything" && overs.Count(o => o) == 1 && overs.Last());
        Check("a battle starts with the older hold", Features.Level == TestLevel.Everything && !Features.Contest && Features.Grapple);
        Features.Level = TestLevel.NewGrappling;
        Check("the newer grappling comes with everything else, and its name is said", Features.Contest && Features.Grapple && Features.Step && Features.Pace && Features.Exhaustion && Features.Describe().StartsWith("NEW GRAPPLING"));
        Features.Contests = false;
        Check("after an error in the newer hold the older one is left, and the player is told", !Features.Contest && Features.Grapple && Features.Describe().Contains("FAILED"));
        Features.Contests = true;
        Features.Level = TestLevel.NoGrapples;
        Check("after it the grapples are gone", !Features.Grapple && Features.Step && Features.Sprint && Features.Pace && Features.Exhaustion);
        Features.Level = TestLevel.NoExtras;
        Check("then what changes how one moves, and the stamina stays", !Features.Step && !Features.Steps && !Features.Sprint && !Features.Push && !Features.Pace && Features.Exhaustion && Features.Commit && Features.Stance && Features.TimedParries);
        Features.Level = TestLevel.BlockOnly;
        Check("then only our block is left", Features.OwnBlock && Features.Blocks && !Features.Stance && !Features.Commit && !Features.Exhaustion && !Features.Aim);
        Features.Level = TestLevel.Off;
        Check("and off means off", !Features.OwnBlock && !Features.Blocks && !Features.GuardSpeed && !Features.Stabs && !Features.Stance && !Features.Breath && !PlayerControls.On);
        Features.Level = TestLevel.NoGrapples;
        Features.QuickStep = false;
        Check("the quick step can be switched off on its own", !Features.Step && Features.Push);
        Features.QuickStep = true;
        Features.Level = TestLevel.Off;
        Check("without the contracts a soldier counts as unhurt", Hooks.FitnessOf(1) == 1f);
        Check("without the contracts a knock-down becomes a stagger", Push.Carry(PushResult.KnockDown, null) == PushResult.Stagger);
        var told = new System.Collections.Generic.List<string>();
        foreach (TestLevel level in Enum.GetValues(typeof(TestLevel))) { Features.Level = level; told.Add(Features.Describe()); }
        Features.Level = TestLevel.Off;
        Check("alone, every level that changes something says what is missing", !Hooks.DamageIsThere && !told[0].Contains("Without") && told.Skip(1).All(t => t.Contains("Without the Damage module")) && told.Distinct().Count() == told.Count);
        Check("no contracts module, no connection and no error", !ContractsLink.Connect(Path.Combine(Path.GetTempPath(), "no-such-folder"), true) && Hooks.KnockDown == null);
    }

    /// <summary>What follows was written for the older way without a stance, with the game's own block while ours is off. It still has to work.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    static void TheOlderWay()
    {
        Features.Level = TestLevel.Off;
        Choices.Stance = false;
        Choices.Block = BlockBy.Game;
        Choices.Guard = GuardTurns.ByItselfOrPlayer;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static void OwnBlock()
    {
        Features.Level = TestLevel.Everything;
        Check("the player is told in words what is on", Features.Describe().StartsWith("EVERYTHING IS ON"));
        bool feature = true;
        for (int i = 1; i < Skips.MostForAll; i++) Features.TurnOff(ref feature, "a thing", new Exception("a test"));
        Check("one error, or a few, turn nothing off", feature && !Features.Describe().Contains("Off after"));
        Features.TurnOff(ref feature, "a thing", new Exception("a test"));
        Check("... after many the player is told what is off", !feature && Features.Describe().Contains("Off after an error: a thing"));
        for (int i = 0; i < Skips.MostForAll; i++) Features.TurnOff(ref Features.GuardedPace, "the guarded pace", new Exception("a test"));
        bool off = !Features.GuardedPace;
        Features.Fresh();
        Check("... and the next battle starts with everything again", off && Features.GuardedPace && !Features.Describe().Contains("Off after") && Features.Failures() == "");

        // The duel of 2026-12-27: the player had just died, so there was no player's man any more, while he still counted as in stance.
        Check("nobody has no weapon, no shield and no hands, and asking is no error", typeof(Fighter).GetMethod("WeaponOf").Invoke(null, new object[] { null }) == null && !Fighter.HasMeleeInHand(null) && !Fighter.HasRangedInHand(null) && !Fighter.HasShield(null));
        var locks = Private(typeof(PlayerControls), "Lock");
        locks.GetType().GetProperty("Ready").GetSetMethod(true).Invoke(locks, new object[] { true });
        bool inStance = PlayerControls.InStance;
        Pacing.Tick(null, 0.02f);
        Check("the guarded pace goes on after the player's death", inStance && Features.GuardedPace && Features.Failures() == "");
        PlayerControls.Reset();

        var aiFlags = Agent.MovementControlFlag.Forward | Agent.MovementControlFlag.StrafeRight;
        var aiMove = new TaleWorlds.Library.Vec2(1f, 1f);
        Committing.StancePace(true, ref aiFlags, ref aiMove);
        var straightFlags = Agent.MovementControlFlag.Forward;
        var straightMove = TaleWorlds.Library.Vec2.Zero;
        Committing.StancePace(true, ref straightFlags, ref straightMove);
        Check("AI soldiers in combat or shooting stance move at reduced guarded pace",
            aiMove.Length > Choices.GuardedSideways && aiMove.Length < Choices.GuardedForward && Math.Abs(straightMove.y - Choices.GuardedForward) < 0.001f);

        const Agent.MovementControlFlag Ahead = Agent.MovementControlFlag.Forward, Swing = Agent.MovementControlFlag.AttackLeft, Guard = Agent.MovementControlFlag.DefendUp;
        bool guards;
        Check("a soldier who sees a blow guards, though the engine didn't want to", SoldierGuards.Shape(Ahead, GuardIntent.None, true, true, out guards) == Ahead && guards);
        Check("... unless he strikes himself", SoldierGuards.Shape(Swing, GuardIntent.None, true, true, out guards) == Swing && !guards);
        Check("defend first: no blow, and a guard only when threatened", SoldierGuards.Shape(Swing | Ahead, GuardIntent.DefendFirst, true, false, out guards) == Ahead && !guards
            && SoldierGuards.Shape(Swing, GuardIntent.DefendFirst, true, true, out guards) == 0 && guards);
        Check("threaten: a blow only at an opening", SoldierGuards.Shape(Swing, GuardIntent.Threaten, false, true, out guards) == 0 && guards && SoldierGuards.Shape(Swing, GuardIntent.Threaten, true, true, out guards) == Swing && !guards);
        Check("attack: he doesn't raise his guard for us, only when the engine wants it", SoldierGuards.Shape(Ahead, GuardIntent.Attack, true, true, out guards) == Ahead && !guards
            && SoldierGuards.Shape(Guard, GuardIntent.Attack, true, true, out guards) == Guard && guards);

        Type type = typeof(GuardDirection);
        var turn = (GuardTurn)Private(type, "Turn");
        const Agent.MovementControlFlag before = Agent.MovementControlFlag.Forward | Agent.MovementControlFlag.DefendUp | Agent.MovementControlFlag.DefendBlock;
        Check("a bow or a horse: his guard is the game's", GuardDirection.Turned(before) == before && GuardDirection.Shown(0f, out _) == Side.None);
        Private(type, "_on", true);
        turn.Hold(true, 0f, 0.2f);
        turn.Choose(Side.Left, 1f, 0.2f, false);
        turn.See(Side.Up, false, 2f, 0.2f, false);
        Check("whatever the game picked, his own side is set, locked on to nobody", GuardDirection.Turned(before) == (Agent.MovementControlFlag.Forward | Agent.MovementControlFlag.DefendBlock | Agent.MovementControlFlag.DefendLeft));
        Check("... and shown at the dot", GuardDirection.Shown(3f, out bool up) == Side.Left && up && GuardDirection.Shown(1.05f, out up) == Side.Left && !up);
        turn.Hold(false, 4f, 0.2f);
        Check("... pale when it is down, on the side it will come up", GuardDirection.Shown(5f, out up) == Side.Left && !up);
        GuardDirection.Release();
        GuardDirection.Reset();
        ShortBlocks(before);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static void ShortBlocks(Agent.MovementControlFlag before)
    {
        const Agent.MovementControlFlag Ahead = Agent.MovementControlFlag.Forward, Swing = Agent.MovementControlFlag.AttackLeft, Guard = Agent.MovementControlFlag.DefendUp | Agent.MovementControlFlag.DefendBlock;
        Check("nobody has a standing guard with a weapon", Features.ShortBlocks);
        Check("... the engine's own is taken from a soldier", SoldierGuards.ShapeShort(Ahead | Guard, GuardIntent.None, true, false, false, false, Side.Left) == Ahead
            && SoldierGuards.ShapeShort(Ahead | Guard, GuardIntent.DefendFirst, true, false, false, false, Side.Left) == Ahead);
        Check("... but not against a rider", SoldierGuards.ShapeShort(Ahead | Guard, GuardIntent.None, true, false, false, true, Side.Left) == (Ahead | Guard));
        Check("... his block shows on its side, and he strikes no blow in it", SoldierGuards.ShapeShort(Ahead | Swing, GuardIntent.None, true, true, false, false, Side.Left) == (Ahead | Agent.MovementControlFlag.DefendLeft));
        Check("... nor just before it, unless he was told to attack", SoldierGuards.ShapeShort(Swing, GuardIntent.None, true, false, true, false, Side.Left) == 0
            && SoldierGuards.ShapeShort(Swing, GuardIntent.Attack, true, false, true, false, Side.Left) == Swing);
        Check("... threaten and defend first hold back his blows as before", SoldierGuards.ShapeShort(Swing, GuardIntent.Threaten, false, false, false, false, Side.Left) == 0
            && SoldierGuards.ShapeShort(Swing, GuardIntent.Threaten, true, false, false, false, Side.Left) == Swing && SoldierGuards.ShapeShort(Swing, GuardIntent.DefendFirst, true, false, false, false, Side.Left) == 0);
        Type type = typeof(GuardDirection);
        Private(type, "_on", true);
        Private(type, "_now", 1.2f);
        var block = new ShortBlock(Side.Left, 1f, 0.1f, 0.1f, 0.35f, 0.35f);
        GuardDirection.Short(true, block, Side.Up);
        Check("the player's block shows on its own side, bright while it counts", GuardDirection.Turned(before) == (Agent.MovementControlFlag.Forward | Agent.MovementControlFlag.DefendBlock | Agent.MovementControlFlag.DefendLeft)
            && GuardDirection.Shown(1.2f, out bool up) == Side.Left && up && GuardDirection.Shown(1.05f, out up) == Side.Left && !up);
        Check("... and afterwards the side of the next one, pale", GuardDirection.Shown(1.6f, out up) == Side.Up && !up);
        GuardDirection.Release();
        GuardDirection.Reset();
        Features.Level = TestLevel.Off;
        Check("off means off for short blocks too", !Features.ShortBlocks && !Features.Close);
        Features.Level = TestLevel.Everything;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Committed()
    {
        const Agent.MovementControlFlag Everything = (Agent.MovementControlFlag)0xFFFFu;
        var events = Agent.EventControlFlag.Kick | Agent.EventControlFlag.Jump | Agent.EventControlFlag.Walk;
        var flags = Everything;
        var move = new TaleWorlds.Library.Vec2(0.7f, 0.7f);
        Committing.Hold(Phase.WindUp, ref events, ref flags, ref move);
        Check("in the wind-up a man may do anything", flags == Everything && move.x == 0.7f && (events & Agent.EventControlFlag.Kick) != 0);
        Committing.Hold(Phase.Release, ref events, ref flags, ref move);
        Check("let go: only forward is left", flags == Agent.MovementControlFlag.Forward && move.x == 0f && move.y == 0.7f && events == Agent.EventControlFlag.Walk);
        Committing.Hold(Phase.Recover, ref events, ref flags, ref move);
        Check("recovering: he stands", flags == Agent.MovementControlFlag.None && move.y == 0f);
        const Agent.MovementControlFlag Stab = Agent.MovementControlFlag.AttackDown, Left = Agent.MovementControlFlag.DefendLeft;
        Check("a soldier can't let go before his weapon is drawn back", Committing.WindUp(Agent.MovementControlFlag.Forward, Stab, true) == (Agent.MovementControlFlag.Forward | Stab)
            && Committing.WindUp(Agent.MovementControlFlag.None, Stab, false) == Agent.MovementControlFlag.None);
        Check("a swing that goes by itself keeps its side and is drawn until its wind-up is over", Committing.GoesByItself(Agent.MovementControlFlag.AttackUp, Stab, true) == Stab
            && Committing.GoesByItself(Agent.MovementControlFlag.Forward, Stab, true) == (Agent.MovementControlFlag.Forward | Stab));
        Check("... then it goes, whatever he would rather do", Committing.GoesByItself(Stab | Agent.MovementControlFlag.Forward, Stab, false) == Agent.MovementControlFlag.Forward
            && Committing.GoesByItself(Agent.MovementControlFlag.DefendLeft, Stab, false) == Agent.MovementControlFlag.None);
        Check("... the engine's wish to guard doesn't take it back, only a reason of ours", Committing.GoesByItself(Agent.MovementControlFlag.DefendLeft, Stab, true) == Stab
            && Committing.GoesByItself(Stab | Agent.MovementControlFlag.Forward, Stab, true, true) == Agent.MovementControlFlag.Forward && SoldierGuards.GuardOf(-7) == Agent.MovementControlFlag.DefendUp);
        Check("a rider we never saw keeps his input", RiderSwings.Input(1, Stab, 0f) == Stab);
        Check("... but he can guard instead, or change sides", Committing.WindUp(Left, Stab, true) == Left && Committing.WindUp(Agent.MovementControlFlag.AttackUp, Stab, true) == Agent.MovementControlFlag.AttackUp);
        Check("a guard on its way gets there before he attacks or turns it back",
            Committing.GuardGoesOn(Agent.MovementControlFlag.AttackUp | Agent.MovementControlFlag.Forward, Side.Left) == (Left | Agent.MovementControlFlag.Forward)
            && Committing.GuardGoesOn(Agent.MovementControlFlag.DefendRight, Side.Left) == Left);
    }

    static HitLedger Ledger => (HitLedger)typeof(Guards).GetField("Ledger", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
    static ConcurrentDictionary<int, float> GuardPaces => (ConcurrentDictionary<int, float>)typeof(GuardMoves).GetField("Paces", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
    static ConcurrentDictionary<int, Pace> Paces => (ConcurrentDictionary<int, Pace>)typeof(Exertion).GetField("Paces", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);

    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Connected()
    {
        Assembly.Load("OverhaulCombat.Bridge").GetType("OverhaulCombat.Bridge", true).GetMethod("Connect").Invoke(null, null);
        Check("blocks, pace and ranged aim are published", Services.TryGet(out IHitDefence defence) & Services.TryGet(out ICombatPace pace) & Services.TryGet(out IAim aim));
        var spreadBook = (SpreadBook)typeof(Aiming).GetField("Book", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
        spreadBook.Player(1, true);
        spreadBook.Soldier(2, new Shooter { Shot = Shot.Bow, Skill = 100, Fitness = 1f, Tired = 0.5f });
        Check("turned down, IAim stays silent", !aim.TryGetSpread(1, out _));
        Features.Level = TestLevel.NoExtras;
        Check("when active, IAim reports 0 for the player and tired spread for AI archers",
            aim.TryGetSpread(1, out float playerSpread) && playerSpread == 0f
            && aim.TryGetSpread(2, out float aiSpread) && aiSpread > Aim.Base(Shot.Bow, 100));
        spreadBook.Clear();
        Features.Level = TestLevel.Off;
        Check("our four answers mean the same as the contract's", Enum.GetNames(typeof(Defence)).Length == Enum.GetNames(typeof(HitDefence)).Length
            && Enum.GetValues(typeof(Defence)).Cast<Defence>().All(d => Enum.GetName(typeof(HitDefence), (HitDefence)(int)d) == d.ToString()));

        Check("nothing to say about an unknown attack", !defence.TryGetDefence(1, 2, out HitDefence met) && !defence.TryGetStrain(1, 2, out _) && met == HitDefence.Open);
        // No battle runs here, so the time is 0.
        Ledger.Record(1, 2, Defence.Overpowered, 1.8f, 0f);
        Check("switched off, it says nothing about what it only watched", !defence.TryGetDefence(1, 2, out _) && !defence.TryGetStrain(1, 2, out _));
        Features.Level = TestLevel.BlockOnly;
        Check("switched on, a broken guard and its strain are told", defence.TryGetDefence(1, 2, out met) && met == HitDefence.Overpowered && defence.TryGetStrain(1, 2, out float strain) && strain == 1.8f);
        Check("attacker and victim are not mixed up", !defence.TryGetDefence(2, 1, out _));
        Ledger.Record(3, 4, Defence.Overpowered, float.PositiveInfinity, 0f);
        Check("no guard at all still gives a usable strain", defence.TryGetStrain(3, 4, out strain) && strain == Tuning.MostStrain);
        Ledger.Record(5, 6, Defence.Open, Tuning.MostStrain, 0f);
        Check("an attack past the guard is told as open, with the highest strain", defence.TryGetDefence(5, 6, out met) && met == HitDefence.Open && defence.TryGetStrain(5, 6, out strain) && strain == Tuning.MostStrain);
        Guards.Clear();
        Check("cleared, nothing is left", !defence.TryGetDefence(1, 2, out _) && Ledger.Count == 0);
        Features.Level = TestLevel.Off;

        Check("an ordinary soldier's pace is unchanged", !pace.TryGet(7, out CombatPace p) && p.MoveSpeed == 1f && p.SwingSpeed == 1f && p.GuardSpeed == 1f);
        Paces[7] = Pace.Of(true, false);
        Check("a sprinter is faster", pace.TryGet(7, out p) && p.MoveSpeed == Tuning.SprintSpeed && p.SwingSpeed == 1f);
        Paces[7] = Pace.Of(true, true);
        Check("a winded man is slower with weapon and guard, and doesn't sprint", pace.TryGet(7, out p) && p.MoveSpeed == 1f && p.SwingSpeed == Tuning.WindedSwing && p.GuardSpeed == Tuning.WindedGuardSpeed);
        GuardPaces[7] = 0.8f; GuardPaces[8] = 0.8f;
        Check("a slow weapon slows any soldier's guard, and only that", pace.TryGet(8, out p) && p.GuardSpeed == 0.8f && p.MoveSpeed == 1f && p.SwingSpeed == 1f);
        Check("... on top of being out of breath", pace.TryGet(7, out p) && Math.Abs(p.GuardSpeed - 0.8f * Tuning.WindedGuardSpeed) < 0.001f && p.SwingSpeed == Tuning.WindedSwing);
        GuardMoves.Reset();
        Exertion.Reset();
        Check("a new battle starts fresh", !pace.TryGet(7, out _));
    }

    static float Now { set => typeof(Men).GetField("_now", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, value); }

    /// <summary>What Battle AI reads about a soldier's breath and openings, and what it costs. Without soldiers, so without the engine's part.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Tiring()
    {
        Check("readiness, attack times and exhaustion are published", Services.TryGet(out IReadiness readiness) & Services.TryGet(out ICommitment attacks) & Services.TryGet(out IExhaustion exhaustion));
        var heard = new System.Collections.Generic.List<string>();
        Action<int, float> fails = (_, _) => throw new InvalidOperationException("a listener that fails"), hears = (agent, seconds) => heard.Add(agent + " for " + seconds.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
        readiness.Opened += fails;
        readiness.Opened += hears;
        Features.Level = TestLevel.BlockOnly;
        Men.Met(3, Defence.Blocked, 1f, true, 0f);
        Check("with only the block nobody tires, and nothing is said", !readiness.TryGet(3, out _) && !attacks.TryGet(3, out _) && !exhaustion.TryGet(3, out _));
        Men.Staggers(3, 1f, 0f); Men.Tell(3, 1f); Men.TellNews();
        Check("... nor that anyone opened himself", heard.Count == 0);
        Features.Level = TestLevel.NoExtras;
                Now = 10f;
        Men.Met(3, Defence.Blocked, 1f, false, 10f);
        Check("a block costs a soldier what it costs the player", readiness.TryGet(3, out Readiness state) && Math.Abs(state.Breath - 0.92f) < 0.001f && state.OpenSeconds == 0f);
        Men.Met(3, Defence.Blocked, 1f, true, 10f);
        Check("a parry he timed badly leaves him open", readiness.TryGet(3, out state) && Math.Abs(state.OpenSeconds - Choices.MissedParryOpens) < 0.001f && Men.IsOpen(3, 10.1f) && !Men.IsOpen(3, 10.15f + Choices.MissedParryOpens));
        Men.Staggers(3, 2f, 10f);
        Now = 11.6f;
        Check("a stagger is told, and counts down", readiness.TryGet(3, out state) && Math.Abs(state.OpenSeconds - 0.4f) < 0.001f && !Men.IsOpen(3, 11.6f));
        Now = 10.6f;
        Check("nobody is told in the middle of a hit, which may be on any thread", heard.Count == 0);
        Men.Opens(6, Choices.MissedBlockOpens, 10.6f, Choices.MissedBlockTells);
        Check("after a block that failed others are told for longer that he is open", readiness.TryGet(6, out state) && Math.Abs(state.OpenSeconds - Choices.MissedBlockTells) < 0.001f && Choices.MissedBlockTells > Choices.MissedBlockOpens);
        Check("... but he can block and strike again as soon as before", Men.IsOpen(6, 10.5f + Choices.MissedBlockOpens) && !Men.IsOpen(6, 10.65f + Choices.MissedBlockOpens));
        Men.TellNews();
        Check("the next tick tells who opened himself, although another listener fails", string.Join(", ", heard) == "3 for 1.10, 3 for 2.00, 6 for 1.75" && Features.Exhaustion);
        Men.TellNews();
        Check("... once", heard.Count == 3);
        readiness.Opened -= hears;
        Men.Tell(3, 1f); Men.TellNews();
        Check("who stops listening hears nothing more", heard.Count == 3);
        readiness.Opened -= fails;
        Check("times are told only once we saw his weapon", !attacks.TryGet(3, out _));
        for (int i = 0; i < 12; i++) Men.Met(4, Defence.Overpowered, 2f, false, 10.6f);
        Check("a man without breath is exhausted, and his stamina is worn", exhaustion.TryGet(4, out Overhaul.Contracts.Exhaustion worn) && worn.Breath == 0f && worn.Cap < 1f && worn.Tired == 1f);

        Check("bursts are published, and our five endings mean the contract's", Services.TryGet(out IBursts bursts) && Enum.GetNames(typeof(BlowEnd)).SequenceEqual(Enum.GetNames(typeof(BlowEnding))));
        Men.TryGetWear(4, out GuardWear guard);
        guard.Takes(5, 0.84f, false, 10.6f);
        Check("a worn guard is told, an unknown man's isn't", bursts.TryGetGuardWear(4, out float wear) && wear > 0.25f && wear < 0.4f && !bursts.TryGetGuardWear(77, out _));
        var ends = new System.Collections.Generic.List<string>();
        Action<int, int, BlowEnd> notes = (a, v, how) => ends.Add(a + ">" + v + " " + how);
        bursts.BlowEnded += notes;
        Blows.End(1, 2, BlowEnding.GuardBroken); Blows.End(1, 2, BlowEnding.Hit); Blows.End(3, -1, BlowEnding.Missed); Blows.End(4, 2, Blows.From(Defence.Open)); Blows.End(4, 6, Blows.From(Defence.Parried));
        Check("blows are told in the next tick, not at once", ends.Count == 0);
        Blows.Tick(20f);
        Blows.End(1, 2, BlowEnding.Hit); Blows.Tick(21f);
        Check("each blow once, and the next one again", string.Join(", ", ends) == "1>2 GuardBroken, 3>-1 Missed, 4>2 Hit, 4>6 Parried, 1>2 Hit");
        bursts.BlowEnded -= notes;
        Blows.End(1, 2, BlowEnding.Parried); Blows.Tick(22f);
        Check("who stops listening hears nothing more of them", ends.Count == 5);
        Features.Level = TestLevel.BlockOnly;
        Blows.End(1, 2, BlowEnding.Hit); Blows.Tick(23f);
        Check("with only the block bursts say nothing", ends.Count == 5 && !bursts.TryGetGuardWear(4, out _) && !bursts.TryGetGoodBlows(4, out _) && !bursts.TryGetBlowWear(4, 3, out _));
        Features.Level = TestLevel.NoExtras;
        // The first blow broke the guard; he swings again before the answer is too old.
        Ledger.Record(8, 9, Defence.Overpowered, 2f, 10.6f);
        Ledger.Sweep(10.8f, _ => false);
        Check("a quick second blow doesn't get the answer to the first", !Ledger.TryGet(8, 9, 10.9f, out _, out _));

        for (int i = 0; i < 1000; i++) Men.Met(i, Defence.Blocked, 1f, false, 10.6f);
        float sum = 0f;
        void Ask(int times) { for (int i = 0; i < times; i++) { readiness.TryGet(i % 1000, out Readiness r); exhaustion.TryGet(i % 1000, out var e); sum += r.OpenSeconds + e.Breath; } }
        Ask(20000);
        long bytes = GC.GetAllocatedBytesForCurrentThread();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        const int Reads = 200000;
        Ask(Reads);
        double each = clock.Elapsed.TotalMilliseconds * 1000 / Reads;
        bytes = GC.GetAllocatedBytesForCurrentThread() - bytes;
        clock.Restart();
        for (int i = 0; i < Reads; i++) Men.Met(i % 1000, Defence.Blocked, 1f, false, 10.6f);
        double met = clock.Elapsed.TotalMilliseconds * 1000 / Reads;
        Console.WriteLine($"  Asking about a man, readiness and stamina: {each:0.00} microseconds. Counting a block: {met:0.00}.");
        Check($"asking makes no garbage ({bytes} bytes for {Reads} times)", bytes < 1000);
        Check("120 men asked about four times a second cost less than 1 ms of each second", each * 480 < 1000);
        // ---- Who may strike first after a stopped blow ----
        var book = (FirstBlow)Private(typeof(Initiatives), "Book");
        TestLevel then = Features.Level;
        Features.Level = TestLevel.Everything;
        float clocked = Men.Clocked;
        Check("the initiative is published, and nobody has it at first", Services.TryGet(out IInitiative initiative) && !initiative.TryGet(2005, out Initiative none) && !none.Has);
        book.Stopped(2005, 2006, 0.6f, false, clocked);
        Check("... the blocker has it, the other can't begin a blow, and he isn't open for it", initiative.TryGet(2006, out Initiative his) && his.Has && his.Opponent == 2005 && !his.Parried && Math.Abs(his.Seconds - 0.6f) < 0.01f
            && initiative.TryGet(2005, out Initiative stopped) && !stopped.Has && stopped.Opponent == 2006 && Committing.Rests(2005, clocked) && !Committing.Rests(2006, clocked) && !Men.IsOpen(2005, clocked)
            && (!readiness.TryGet(2005, out Readiness at) || at.OpenSeconds <= 0f));
        Initiatives.Forget(2006);
        Check("... gone with the man who had it", !initiative.TryGet(2005, out _) && !Committing.Rests(2005, clocked));
        Features.Level = then;

        // ---- How strong a blow is, and what it cost once it is over ----
        Check("the strength of a blow is published, and unknown before one is let go", Services.TryGet(out IBlowStrength strength) && !strength.TryGet(3, out float force) && force == 1f);
        var three = typeof(Men).GetMethod("Of", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { 3 });
        FieldInfo Its(string name) => three.GetType().GetField(name);
        void Lets(float f, float at) => typeof(Men).GetMethod("HasForce", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new[] { three, f, at });
        Now = 30f;
        Lets(0.7f, 30f);
        Check("... then it is there for whoever it meets", strength.TryGet(3, out force) && force == 0.7f && strength.TryGet(3, out force) && force == 0.7f);
        Lets(0.5f, 31f); Now = 31f;
        Check("... until the next one, or until it is long over", strength.TryGet(3, out force) && force == 0.5f && Later() && !strength.TryGet(3, out force) && force == 1f);
        bool Later() { Now = 31f + Tuning.ForceLasts + 0.1f; return true; }
        var tempo = (Tempo)Its("Tempo").GetValue(three);
        var breath = (Breath)Its("Breath").GetValue(three);
        float After(BlowEnding how, bool close = false)
        {
            breath.Reset(); breath.Spend(50f, 40f); tempo.Strikes(20f, 40f);
            Its("TooClose").SetValue(three, close);
            Men.Settle(3, how, 40f); Men.Settle(3, how, 40f);
            return breath.Left;
        }
        float missed = After(BlowEnding.Missed), blocked = After(BlowEnding.Blocked), parried = After(BlowEnding.Parried), hit = After(BlowEnding.Hit), close = After(BlowEnding.Hit, true);
        Check("a miss and a parry cost more once the blow is over, a hit gives back, and each counts once", missed < blocked && parried < missed && hit > blocked);
        Check("a weapon that already touched as the swing began gets nothing back", close == blocked);
        Features.Level = TestLevel.BlockOnly;
        Check("turned down, nothing is said of a blow's strength", !strength.TryGet(3, out force) && force == 1f);
        Features.Level = TestLevel.Off;
        Men.Reset();
        Check("a new battle starts with fresh men", !readiness.TryGet(3, out _) && !exhaustion.TryGet(3, out _));
    }

    sealed class Falls : IKnockDowns
    {
        public bool Can;
        public string Asked = "";
        public bool TryKnockDown(int victimAgent, int byAgent, float seconds) { Asked = victimAgent + " by " + byAgent + " for " + seconds; return Can; }
    }

    /// <summary>Stands in for the Damage that knows who lies on the ground.</summary>
    sealed class Lying : IFallen
    {
        public Fallen State;
        public string Asked = "";
        public Fallen Of(int agent) => agent == 5 ? State : default;
        public bool TryBringDown(int victimAgent, int byAgent, FallReason reason) { Asked = victimAgent + " by " + byAgent + ", " + reason; return !State.IsDown; }
        public bool TryRise(int agent) { if (!State.MayAct) return false; State = new Fallen(State.Reason, 0.6f, true, false); return true; }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static void OnTheGround()
    {
        var falls = new Falls { Can = true };
        Services.Register<IKnockDowns>(falls);
        Check("on the ground: with a Damage that doesn't tell, all is as before", Hooks.Fallen(5) == null && !Hooks.Rise(5) && !Hooks.IsDown(5) && Hooks.KnockDown(5, 6, 2f, true) && falls.Asked == "5 by 6 for 2");
        var lying = new Lying();
        Services.Register<IFallen>(lying);
        falls.Asked = "";
        bool thrown = Hooks.KnockDown(5, 6, 2f, true) && lying.Asked == "5 by 6, Thrown", pushed = Hooks.KnockDown(5, 6, 2f, false) && lying.Asked == "5 by 6, Pushed";
        Check("... one that tells hears why he falls, and the old way isn't asked", thrown && pushed && falls.Asked == "");
        lying.State = new Fallen(FallReason.Thrown, 2.4f, false, true);
        Check("... he is down, for so long, and may get up", Hooks.IsDown(5) && !Hooks.IsDown(6) && Hooks.Fallen(5) is GroundState s && s.Down && s.MayAct && s.Seconds == 2.4f && !Hooks.KnockDown(5, 6, 2f, true));
        Check("... he gets up once, and stays a target while he rises", Hooks.Rise(5) && !Hooks.Rise(5) && Hooks.IsDown(5) && Hooks.Fallen(5) is GroundState r && r.Rising && !r.MayAct);
        lying.State = new Fallen(FallReason.Helpless, 1f, false, false);
        Check("... helpless he can't", Hooks.Fallen(5) is GroundState h && h.Helpless && !Hooks.Rise(5));
        Check("... Damage can ask who may choose; outside a battle nobody", Services.TryGet(out IFallenChoices choices) && !choices.Has(5));
        Services.Unregister<IFallen>();
        Services.Unregister<IKnockDowns>();
        Check("... and when Damage goes, nobody lies there", !Hooks.IsDown(5) && Hooks.Fallen(5) == null);
    }

    sealed class Landed : ILandedBlows
    {
        public bool TryGetLast(int attackerAgent, int victimAgent, out bool stopped, out float damage) { stopped = true; damage = 6f; return attackerAgent == 1; }
    }

    sealed class Hurt : IInjuries
    {
        public Injury Of(int agent) => Injury.WeakArm;
        public float Fitness(int agent) => agent == 9 ? 0.4f : 1f;
        public event Action<int, Injury, Injury> Changed { add { } remove { } }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Broken()
    {
        OnTheGround();
        Check("contracts without Damage: a knock-down becomes a stagger", Push.Carry(PushResult.KnockDown, () => Hooks.KnockDown(5, 6, 2f, true)) == PushResult.Stagger);
        Check("contracts without Damage: that is known", !Hooks.DamageIsThere);
        Check("contracts without Damage: everyone counts as unhurt", Hooks.FitnessOf(9) == 1f);
        var falls = new Falls { Can = true };
        Services.Register<IKnockDowns>(falls);
        Services.Register<IInjuries>(new Hurt());
        Features.Level = TestLevel.NoExtras;
        Check("with Damage, nothing is said to be missing", Hooks.DamageIsThere && !Features.Describe().Contains("Without"));
        Features.Level = TestLevel.Off;
        Check("Damage arriving later is found, and makes him fall", Push.Carry(PushResult.KnockDown, () => Hooks.KnockDown(5, 6, 2f, true)) == PushResult.KnockDown && falls.Asked == "5 by 6 for 2");
        falls.Can = false;
        Check("when he can't fall now, he staggers", Push.Carry(PushResult.KnockDown, () => Hooks.KnockDown(5, 6, 2f, true)) == PushResult.Stagger);
        Check("injuries weaken the guard", Hooks.FitnessOf(9) == 0.4f);
        Services.Unregister<IKnockDowns>();
        Services.Unregister<IInjuries>();
    }

    /// <summary>What a man in a hold may still do, and that nothing happens below the test level. Men themselves need the engine.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Holding()
    {
        Check("sprint, the step with a blow and asked-for blows are published", Services.TryGet(out ISprint sprint) & Services.TryGet(out IStepIn steps) & Services.TryGet(out IStepAttack blows));
        Check("whom a soldier fights is published, and refused where there is no battle", Services.TryGet(out IFocus focus) && !focus.Set(1, 2, Overhaul.Contracts.GuardIntent.Attack, true, 1f));
        focus.Clear(1);
        Check("the wish for a soldier's guard is published, and refused where there is no battle", Services.TryGet(out IGuardIntent lean) && !lean.Set(1, Overhaul.Contracts.GuardIntent.DefendFirst, 1f));
        Features.Level = TestLevel.Everything;
        Choices.SoldiersStepAttack = true;
        Check("... and answer no without a battle", !sprint.TryStart(1, 1f) && !steps.TryGet(1, out _, out _) && !blows.TryStart(1, 2));
        Choices.SoldiersStepAttack = false;
        sprint.Stop(1);
        Features.Level = TestLevel.NoExtras;
        bool before = Features.Steps;
        Features.Level = TestLevel.NoGrapples;
        Check("the step with a blow is a movement extra", !before && Features.Steps);
        var stepEvents = Agent.EventControlFlag.None;
        var stepFlags = Agent.MovementControlFlag.Forward;
        var stepMove = new TaleWorlds.Library.Vec2(0f, 1f);
        Committing.Hold(Phase.Release, ref stepEvents, ref stepFlags, ref stepMove);
        bool walks = stepMove.y == 1f && stepFlags == Agent.MovementControlFlag.Forward;
        Committing.Hold(Phase.Release, ref stepEvents, ref stepFlags, ref stepMove, stands: true);
        Check("a blow may be carried forward, but not on top of the step", walks && stepMove.y == 0f && stepFlags == Agent.MovementControlFlag.None);
        Check("nobody asked: his input stays his own", StepAttacks.Input(1, Agent.MovementControlFlag.DefendLeft, 0f) == Agent.MovementControlFlag.DefendLeft);

        Check("grapples are published", Services.TryGet(out IGrapples grapples) && grapples.ReachM == 1.5f);
        bool Silent() => !grapples.TryStart(1, 2) && !grapples.TryGetPartner(1, out _) && !grapples.TryMove(1, HoldMove.Throw) && !grapples.IsStriking(1) && !grapples.IsSeizer(1)
            && grapples.ThrowChance(1, 2) == 0f && grapples.DisarmChance(1, 2) == 0f;
        bool silent = true;
        foreach (TestLevel level in Enum.GetValues(typeof(TestLevel))) { Features.Level = level; silent &= Silent(); }
        Check("without a battle every question is answered with no, on every level", silent);
        Features.Level = TestLevel.NoGrapples;
        Check("grapples are the first to go", !Features.Grapple);
        Features.Level = TestLevel.NoExtras;
        bool early = Features.Pace;
        Features.Level = TestLevel.NoGrapples;
        Check("the combat walk comes with the sprint that gets the player out of it", !early && Features.Pace);
        Features.Level = TestLevel.Everything;
        Check("everything means everything", Features.Grapple && Features.Exhaustion && Features.Commit && Features.Step);
        Features.Grapples = false;
        Check("... and they can be switched off on their own", !Features.Grapple && Features.Exhaustion);
        Features.Grapples = true;
        var landed = new Landed();
        Check("what a blow did: nobody says it", Hooks.LastBlow(1, 2) == null);
        Services.Register<ILandedBlows>(landed);
        Check("... Damage says it", Hooks.LastBlow(1, 2) is Landing told && told.Stopped && told.Damage == 6f && Hooks.LastBlow(2, 1) == null);
        Services.Unregister<ILandedBlows>();
        Features.Level = TestLevel.Off;

        var bound = (ConcurrentDictionary<int, Agent.MovementControlFlag>)Private(typeof(Grappling), "Bound");
        const Agent.MovementControlFlag Everything = (Agent.MovementControlFlag)0x1FFFFu;
        var events = Agent.EventControlFlag.Kick | Agent.EventControlFlag.Walk;
        var flags = Everything;
        var move = new TaleWorlds.Library.Vec2(1f, 1f);
        Check("a man in no hold does what he likes", !Grappling.Hold(5, ref events, ref flags, ref move) && flags == Everything && move.x == 1f);
        bound[5] = Agent.MovementControlFlag.AttackDown;
        Check("in a hold he does only what the hold asks for", Grappling.Hold(5, ref events, ref flags, ref move) && flags == Agent.MovementControlFlag.AttackDown
            && move.x == 0f && move.y == 0f && events == Agent.EventControlFlag.Walk);
        var contested = (ConcurrentDictionary<int, bool>)Private(typeof(Grappling), "Contested");
        events = Agent.EventControlFlag.Wield1 | Agent.EventControlFlag.Walk;
        Grappling.Hold(5, ref events, ref flags, ref move);
        bool changes = events == (Agent.EventControlFlag.Wield1 | Agent.EventControlFlag.Walk) && !Grappling.InContest(5);
        contested[5] = true;
        events |= Agent.EventControlFlag.Kick | Agent.EventControlFlag.Jump | Agent.EventControlFlag.Sheath0;
        Grappling.Hold(5, ref events, ref flags, ref move);
        Check("in the newer hold he changes no weapon either, nor jumps or kicks", changes && Grappling.InContest(5) && events == Agent.EventControlFlag.Walk);
        Check("nobody in a hold: nothing to show", !Grappling.TrySee(5, out _));
        Private(typeof(Grappling), "_barred", new System.Collections.Generic.HashSet<int> { 6 });
        flags = Agent.MovementControlFlag.Forward | Agent.MovementControlFlag.AttackLeft | Agent.MovementControlFlag.DefendUp;
        Check("a third soldier around a pair may not strike, but moves and guards", !Grappling.Hold(6, ref events, ref flags, ref move)
            && flags == (Agent.MovementControlFlag.Forward | Agent.MovementControlFlag.DefendUp));
        Grappling.Reset();
        Check("after the battle nobody is bound any more", !Grappling.Binds(5) && !Grappling.InContest(5) && !Grappling.Hold(6, ref events, ref flags, ref move));
        Check("without Damage a blow in a hold is refused, not lost in an error", !Hooks.HoldBlow(1, 2, true) && !Hooks.HoldBlow(1, 2, false));
    }

    sealed class Steps : AgentComponent
    {
        public Steps() : base(null) { }
        public override void OnAIInputSet(ref Agent.EventControlFlag events, ref Agent.MovementControlFlag flags, ref TaleWorlds.Library.Vec2 move) => move = new TaleWorlds.Library.Vec2(0f, -1f);
    }

    sealed class Quiet : AgentComponent { public Quiet() : base(null) { } }

    /// <summary>Another module that moves soldiers, like Battle AI, before and after us in the game's order.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    static void LastWord()
    {
        var ours = (AgentComponent)Activator.CreateInstance(typeof(Committing).GetNestedType("Reins", BindingFlags.NonPublic), new object[] { null });
        AgentComponent steps = new Steps(), quiet = new Quiet();
        Check("loaded after the others, Combat has the last word on a step", Committing.After(new[] { steps, ours, quiet }) == "");
        Check("a module after us that changes steps is named", Committing.After(new[] { ours, quiet, steps }) == typeof(Steps).Assembly.GetName().Name);
    }

    static object Private(Type type, string name, object value = null)
    {
        FieldInfo field = type.GetField(name, BindingFlags.Static | BindingFlags.NonPublic);
        if (value != null) field.SetValue(null, value);
        return field.GetValue(null);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static void GuardTurning()
    {
        Type type = typeof(GuardDirection);
        var turn = (GuardTurn)Private(type, "Turn");
        Agent.UsageDirection Ask(Agent.UsageDirection game)
        {
            var arguments = new object[] { game };
            type.GetMethod("Answer", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, arguments);
            return (Agent.UsageDirection)arguments[0];
        }
        turn.See(Side.Left, false, 0f, 0f, true);
        Check("not locked: the game's own guard direction stands", Ask(Agent.UsageDirection.AttackUp) == Agent.UsageDirection.AttackUp
            && GuardDirection.Turned(Agent.MovementControlFlag.DefendUp) == Agent.MovementControlFlag.DefendUp);

        Private(type, "_target", 5);
        Private(type, "_on", true);
        Check("locked: the game hears the locked enemy's attack", Ask(Agent.UsageDirection.AttackUp) == Agent.UsageDirection.AttackLeft);
        const Agent.MovementControlFlag before = Agent.MovementControlFlag.Forward | Agent.MovementControlFlag.DefendUp | Agent.MovementControlFlag.DefendBlock;
        const Agent.MovementControlFlag held = Agent.MovementControlFlag.Forward | Agent.MovementControlFlag.DefendBlock;
        Check("as long as the game asks, its guard is left alone", GuardDirection.Turned(before) == before);

        Check("turned down, the mouse moves the guard, and is no sweep", GuardDirection.Choose(Side.Right) == GuardChoice.Moved);
        Features.Level = TestLevel.BlockOnly;
        Private(type, "_now", 1f); Private(type, "_seconds", 0.3f); Private(type, "_skill", 150f);
        turn.See(Side.Down, true, 1f, 0.3f, false);
        Check("a flick sweeps", GuardDirection.Choose(Side.Left) == GuardChoice.Swept);
        Check("... at once by the side that meets a stab", GuardDirection.Turned(before) == (held | Agent.MovementControlFlag.DefendDown) && Ask(Agent.UsageDirection.AttackUp) == Agent.UsageDirection.AttackDown);
        Private(type, "_now", 1.28f);
        Check("... and on to the other side", GuardDirection.Turned(before) == (held | Agent.MovementControlFlag.DefendLeft) && Ask(Agent.UsageDirection.AttackUp) == Agent.UsageDirection.AttackRight);
        Private(type, "_now", 5f);
        Features.Level = TestLevel.Off;

        Agent.MovementControlFlag after = before;
        for (int i = 0; i < 20; i++) after = GuardDirection.Turned(before);
        Check("if it never asks, we turn the guard and touch nothing else", after == (held | Agent.MovementControlFlag.DefendLeft));
        Features.TurnGuard = false;
        Check("switched off, it does nothing", Ask(Agent.UsageDirection.AttackUp) == Agent.UsageDirection.AttackUp && GuardDirection.Turned(before) == before && GuardDirection.Choose(Side.Right) == GuardChoice.None);
        Features.TurnGuard = true;
        GuardDirection.Release();
        Check("lock released: the game's own guard direction again", Ask(Agent.UsageDirection.AttackUp) == Agent.UsageDirection.AttackUp);

        // The player's own option is put back after each tick; that can't be tried here, because the game's settings need the engine.
        GuardDirection.Reset();
    }

    /// <summary>Compares the breath bar's layout with the real widget classes: every element, attribute and binding must exist.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Layout(string prefabs, string what, string movie, Type model, int bound)
    {
        string path = Path.Combine(prefabs, movie + ".xml");
        Check(what + "'s layout has the name the code asks for", File.Exists(path));
        var widgets = new[] { "TaleWorlds.GauntletUI", "TaleWorlds.GauntletUI.ExtraWidgets", "TaleWorlds.MountAndBlade.GauntletUI.Widgets" }
            .SelectMany(name => { try { return Assembly.Load(name).GetTypes(); } catch (ReflectionTypeLoadException e) { return e.Types.Where(t => t != null); } })
            .GroupBy(t => t.Name).ToDictionary(g => g.Key, g => g.First());
        var wrong = new System.Collections.Generic.List<string>();
        int bindings = 0;
        foreach (var element in System.Xml.Linq.XDocument.Load(path).Descendants().Where(e => e.Name.LocalName.EndsWith("Widget")))
        {
            if (!widgets.TryGetValue(element.Name.LocalName, out Type widget)) { wrong.Add("no widget " + element.Name); continue; }
            foreach (var attribute in element.Attributes())
            {
                // "Brush.FontSize" changes one thing of the widget's brush.
                string[] parts = attribute.Name.LocalName.Split('.');
                PropertyInfo property = attribute.Name.LocalName == "Id" ? null : widget.GetProperties().FirstOrDefault(p => p.Name == parts[0]);
                if (property != null && parts.Length == 2) property = property.PropertyType.GetProperties().FirstOrDefault(p => p.Name == parts[1]);
                if (property == null && attribute.Name.LocalName != "Id") { wrong.Add(element.Name + " has no " + attribute.Name); continue; }
                if (!attribute.Value.StartsWith("@")) continue;
                bindings++;
                PropertyInfo source = model.GetProperty(attribute.Value.Substring(1));
                if (source == null || source.PropertyType != property.PropertyType) wrong.Add("binding " + attribute + " doesn't fit");
            }
        }
        Check("... and fits the real widgets and our data" + (wrong.Count == 0 ? "" : ": " + string.Join("; ", wrong)), wrong.Count == 0 && bindings == bound);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Bar(string prefabs)
    {
        Layout(prefabs, "the bars", BreathBarView.Movie, typeof(BreathBarVM), 12);
        Layout(prefabs, "the display on foot", StatusView.Movie, typeof(StatusVM), 37);
        Layout(prefabs, "the dot", DotView.Movie, typeof(DotVM), 9);
        Layout(prefabs, "the grapple display", Overhaul.GrappleUI.GrappleHudVM.Movie, typeof(Overhaul.GrappleUI.GrappleHudVM), 42);
        var hud = new Overhaul.GrappleUI.GrappleHudVM();
        var sight = new ContestSight { ToFollow = 2, Track = 2, Escape = Dial.None, Control = Tuning.TierOne, Own = Tier.One, Slash = CloseBlow.Slash, Stab = CloseBlow.Stab, CanWrench = true };
        void See() => hud.Show(sight.Mounted, Contest.OnMeter(sight.Control), sight.Breath, sight.ToFollow, sight.Track, sight.Escape, GrappleWords.Title(sight), GrappleWords.Hint(sight), GrappleWords.Follow, GrappleWords.Away);
        See();
        Check("the grapple display shows the real contest: tier I at the first mark, and what he can do", hud.Visible && hud.Leading && Math.Abs(hud.NeedleX - 117f) < 0.1f && hud.Target && hud.Tracking && !hud.Defending
            && hud.Title == "YOU HAVE THE UPPER HAND" && hud.Hint.Contains("cut") && hud.Hint.Contains("stab") && hud.Hint.Contains("weapon") && !hud.Hint.Contains("Middle"));
        sight.Control = -Tuning.TierTwo; sight.Own = Tier.None; sight.His = Tier.Two; See();
        bool trails = hud.Trailing && hud.Title.StartsWith("HE CAN") && !hud.Hint.Contains("Left");
        sight.Mounted = sight.OnTop = true; sight.Breath = 0.5f; See();
        Check("... no blows for the one who trails, and on top the breath that is left", trails && hud.Mounted && !hud.Dials && Math.Abs(hud.FillWidth - 234f) < 0.1f && hud.Hint.Contains("get off"));
        hud.Hide();
        Check("... and it goes away", !hud.Visible && Features.GrappleHud);
        var dot = new DotVM();
        var signs = new System.Collections.Generic.List<string>();
        foreach (DotSign sign in new[] { DotSign.Hidden, DotSign.Nobody, DotSign.Enemy, DotSign.Locked, DotSign.Hidden })
        {
            dot.Show(sign);
            signs.Add((dot.IsNobody ? "n" : "") + (dot.IsEnemy ? "e" : "") + (dot.IsLocked ? "l" : ""));
        }
        Check("the dot has one look at a time, and none when hidden", string.Join(",", signs) == ",n,e,l,");
        Check("the dot is on from the start, and lock-on doesn't wait for it", Features.Dot && !DotView.Shown);
        Check("no display hangs on the game's own list of views", typeof(BreathBarView).Assembly.GetTypes().All(t => !t.IsSubclassOf(typeof(TaleWorlds.MountAndBlade.View.MissionViews.MissionView)))
            && typeof(OwnDisplay).Assembly.GetTypes().Count(t => t.IsSubclassOf(typeof(OwnDisplay))) == 4);
        var lines = (System.Collections.Generic.List<string>)typeof(TestLog).GetField("Lines", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
        lines.Clear();
        Screens.Begin(); Screens.Tick(null, 0.1f); Screens.Tick(null, 0.1f); Screens.Frame();
        Check("without a battle screen the displays wait, and the log says why once", lines.Count(l => l.Contains("no battle screen for our displays: there is no screen")) == 1 && lines.Count == 1);
        Screens.Reset();
        Check("... and at the end that they never ran", lines.Count == 2 && lines[1].Contains("never ran: there is no screen"));
        var broken = new BrokenDisplay();
        for (int i = 0; i < 3; i++) broken.Run((TaleWorlds.MountAndBlade.View.Screens.MissionScreen)RuntimeHelpers.GetUninitializedObject(typeof(TaleWorlds.MountAndBlade.View.Screens.MissionScreen)), null, 0.1f);
        Check("a display that fails says at which step, once, and is cleared away each time", broken.Fails == 3 && broken.Cleared >= 3 && !broken.IsUp && lines.Count(l => l.Contains("display a broken one failed at loading its layout")) == 1);
        lines.Clear();
        var status = new StatusVM();
        status.Bars(0.5f, 0.75f, 0f, false, true, 0.2f, true, 1f, 0.25f, 1f, 0f);
        status.Says(0.5f, BlockWord.Late, "Down: 1.2 s");
        Check("the display on foot: three bars, OPEN, the word and the line", status.IsShown && status.BreathWidth == 90f && status.LostWidth == 45f && status.StaminaWidth == 135f && Math.Abs(status.GuardWidth - 36f) < 0.01f
            && status.IsGuardGiving && !status.IsGuardGood && status.State == "guard almost broken" && status.IsOpen && status.OpenWidth == 50f && status.IsWrong && !status.IsRight && status.BlockSaid == "too late" && status.HasLine);
        status.Bars(1f, 1f, 0f, false, true, -1f, false, 1f, 1f, 1f, 0f);
        status.Says(0f, BlockWord.Parried, "");
        Check("... without a weapon no guard, and nothing said when nothing happens", !status.IsGuardShown && !status.IsOpen && status.IsRight && !status.IsWrong && !status.HasLine && status.State == "");
        Check("... the keys have names, also before the game has bound any", Keys.Attack != "" && Keys.Block != "" && Keys.Jump != "" && Keys.Forward != "" && Keys.Grapple == "C");
        var data = new BreathBarVM();
        var told = new System.Collections.Generic.List<string>();
        data.PropertyChangedWithFloatValue += (sender, e) => told.Add(e.PropertyName);
        data.PropertyChangedWithBoolValue += (sender, e) => told.Add(e.PropertyName);
        data.Breath = 40; data.Breath = 40; data.IsShown = true; data.IsWinded = true;
        Check("the bar is told of each change once", string.Join(" ", told) == "Breath IsShown IsWinded");
        data.Show(60f, 80f, 0f, false, true);
        Check("the breath bar shows what can't come back, and the stamina has a bar of its own", data.Breath == 60f && data.Stamina == 80f && data.IsStaminaShown && data.IsWorn && Math.Abs(data.LostWidth - 35.2f) < 0.01f && data.State == "" && !data.IsWinded);
        data.Show(20f, 80f, 0.4f, false, true);
        bool tired = data.State == "tired" && data.IsWinded;
        data.Show(5f, 80f, 0.9f, false, true);
        Check("exhaustion is said in words, not by colour alone", tired && data.State == "EXHAUSTED" && data.IsWinded);
        data.Show(100f, 100f, 0f, false, true);
        Check("a fresh man has lost nothing", !data.IsWorn && data.State == "" && !data.IsWinded);
        data.Show(100f, 100f, 0f, false, true, guardGives: true);
        Check("the bar says when his guard is about to break", data.State == "GUARD BREAKING");
        data.Show(0f, 85f, 1f, false, true);
        data.Digs(15f);
        bool flashes = data.IsDigging && data.Loss == "NO BREATH  -15";
        data.Digs(0f);
        Check("effort without breath flashes on the stamina, and says how much it took", flashes && !data.IsDigging && data.Loss == "");
        data.Show(50f, 100f, 0f, false, false);
        Check("without stamina there is only the breath", !data.IsStaminaShown && !data.IsWorn && data.IsShown);
    }

    private sealed class BrokenDisplay : OwnDisplay
    {
        public int Fails, Cleared;
        public override string Name => "a broken one";
        protected override void Update(float dt) { Step = "loading its layout"; throw new InvalidOperationException("for the check"); }
        protected override void Failed(Exception e) => Fails++;
        protected override void Gone() => Cleared++;
        public override void Hide() { }
    }

    /// <summary>The two real bridges together, with whatever version of Damage is built now.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    static void WithDamage(string bridge)
    {
        if (!File.Exists(bridge)) { Console.WriteLine("SKIP Damage isn't built, so the two were not tried together"); return; }
        try
        {
            Assembly.Load("OverhaulDamage.Contracts").GetType("OverhaulDamage.Contracts.Bridge", true).GetMethod("Connect").Invoke(null, null);
            var asks = (Delegate)Assembly.Load("OverhaulDamage").GetType("OverhaulDamage.Hooks", true).GetField("Defence").GetValue(null);
            Features.Level = TestLevel.BlockOnly;
            Ledger.Record(1, 2, Defence.Overpowered, 1.8f, 0f);
            Check("the real Damage module hears of a broken guard", asks.DynamicInvoke(1, 2)?.ToString() == "Overpowered");
            Guards.Clear();
            Check("... and that the attack is over", asks.DynamicInvoke(1, 2) == null);
            Features.Level = TestLevel.Off;
            Check("... and tells us how fit a soldier is", Hooks.FitnessOf(1) == 1f && Services.TryGet(out IInjuries _));
            Console.WriteLine("INFO Damage makes men fall for us: " + (Services.TryGet(out IKnockDowns _) ? "yes" : "not in the version built now"));
        }
        catch (Exception e) { Check("Combat and Damage together: " + (e.InnerException ?? e).Message, false); }
    }
}
