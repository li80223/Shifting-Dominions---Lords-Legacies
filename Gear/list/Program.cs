using System;
using System.IO;
using System.Runtime.Loader;

static class Program
{
    static int Main(string[] args)
    {
        AssemblyLoadContext.Default.Resolving += (context, name) =>
        {
            string game = Environment.GetEnvironmentVariable("GameFolder") ?? @"C:\Program Files (x86)\Steam\steamapps\common\Mount & Blade II Bannerlord";
            string path = Path.Combine(game, "bin", "Win64_Shipping_Client", name.Name + ".dll");
            return File.Exists(path) ? context.LoadFromAssemblyPath(path) : null;
        };
        // In a class of its own, so that the game's libraries are only looked for once the line above is in place.
        return Report.Run(args);
    }
}
