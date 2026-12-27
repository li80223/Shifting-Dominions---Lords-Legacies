using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Loader;

/// <summary>
/// Runs the built module against the game's real libraries without starting the game: are the models complete and on top, and
/// does a hit go through them the way the game asks? Anything the native engine does can only be seen in the game.
/// </summary>
class Program
{
    static void Main(string[] args)
    {
        string game = Environment.GetEnvironmentVariable("GameFolder");
        if (string.IsNullOrEmpty(game)) game = @"C:\Program Files (x86)\Steam\steamapps\common\Mount & Blade II Bannerlord";
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
        // Also run against a built Combat Gear or Skills module: --combat <folder>, --gear <folder>, --skills <folder>, --battleai <folder>.
        // --level <name> runs the checks with Combat at that test level of its own, such as Everything or NewGrappling.
        // With --contracts <folder> only a few checks run, with that older contracts library in place of the newest.
        string Folder(string option) { int at = Array.IndexOf(args, option); return at >= 0 && at + 1 < args.Length ? Path.GetFullPath(args[at + 1]) : null; }
        string combat = Folder("--combat"), gear = Folder("--gear"), skills = Folder("--skills"), contracts = Folder("--contracts");
        string[] folders = { game + @"\bin\Win64_Shipping_Client", game + @"\Modules\NavalDLC\bin\Win64_Shipping_Client", game + @"\Modules\SandBox\bin\Win64_Shipping_Client",
            game + @"\Modules\StoryMode\bin\Win64_Shipping_Client", Path.Combine(root, "build"), contracts ?? Path.Combine(root, "..", "Contracts", "build"),
            game + @"\Modules\Native\bin\Win64_Shipping_Client", game + @"\..\..\workshop\content\261550\2859188632\bin\Win64_Shipping_Client" };
        AssemblyLoadContext.Default.Resolving += (context, name) =>
        {
            string path = folders.Select(f => Path.GetFullPath(Path.Combine(f, name.Name + ".dll"))).FirstOrDefault(File.Exists);
            return path == null ? null : context.LoadFromAssemblyPath(path);
        };
        // The game finds its own folder two levels above the current one; keep the module's error report inside our build output.
        string play = Path.Combine(AppContext.BaseDirectory, "play"), report = Path.Combine(play, "Modules", "OverhaulDamage", "Reports", "error.txt");
        if (File.Exists(report)) File.Delete(report);
        Environment.CurrentDirectory = Directory.CreateDirectory(Path.Combine(play, "bin", "game")).FullName;
        bool ok = Checks.Run(folders, combat, gear, skills, contracts != null, Array.IndexOf(args, "--level") is int at && at >= 0 && at + 1 < args.Length ? args[at + 1] : null, Folder("--battleai"));
        if (File.Exists(report)) { ok = false; Console.WriteLine("FAIL  the module reported an error:" + Environment.NewLine + File.ReadAllText(report)); }
        Environment.Exit(ok ? 0 : 1);
    }
}
