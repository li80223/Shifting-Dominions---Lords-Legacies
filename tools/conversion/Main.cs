using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Reflection; using System.Runtime.Loader; using System.Xml;
using C = OverhaulCombat; using D = OverhaulDamage.Rules;
static class M {
  public static readonly string G = Environment.GetEnvironmentVariable("GameFolder") ?? @"C:\Program Files (x86)\Steam\steamapps\common\Mount & Blade II Bannerlord";
  static void Main() {
    AssemblyLoadContext.Default.Resolving += (c, n) => { var p = Path.Combine(G, "bin", "Win64_Shipping_Client", n.Name + ".dll"); return File.Exists(p) ? c.LoadFromAssemblyPath(p) : null; };
    Work.Run();
  }
}
static class Work {
  static XmlDocument X(string p) { var x = new XmlDocument(); x.Load(Path.Combine(M.G, "Modules", p)); return x; }
  public static void Run() {
    var om = TaleWorlds.ObjectSystem.MBObjectManager.Init();
    om.RegisterType<TaleWorlds.Core.CraftingPiece>("CraftingPiece", "CraftingPieces", 1); om.RegisterType<TaleWorlds.Core.WeaponDescription>("WeaponDescription", "WeaponDescriptions", 2);
    om.RegisterType<TaleWorlds.Core.CraftingTemplate>("CraftingTemplate", "CraftingTemplates", 3); om.RegisterType<TaleWorlds.Core.ItemObject>("Item", "Items", 4);
    void Load(string file, string tag, Func<string, TaleWorlds.ObjectSystem.MBObjectBase> make) {
      foreach (XmlNode n in X(file).SelectNodes("//" + tag)) { ((XmlElement)n).RemoveAttribute("culture"); ((XmlElement)n).RemoveAttribute("modifier_group");
        var o = make(n.Attributes["id"].Value); try { o.Deserialize(om, n); } catch (NullReferenceException) when (tag == "CraftingTemplate") { } } }
    Load(@"Native\ModuleData\crafting_pieces.xml", "CraftingPiece", id => om.RegisterPresumedObject(new TaleWorlds.Core.CraftingPiece { StringId = id }));
    Load(@"Native\ModuleData\weapon_descriptions.xml", "WeaponDescription", id => om.RegisterPresumedObject(new TaleWorlds.Core.WeaponDescription { StringId = id }));
    Load(@"Native\ModuleData\crafting_templates.xml", "CraftingTemplate", id => om.RegisterPresumedObject(new TaleWorlds.Core.CraftingTemplate(id)));
    var all = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    var fill = typeof(TaleWorlds.Core.Crafting).GetNestedTypes(all).SelectMany(t => t.GetNestedTypes(all)).SelectMany(t => t.GetMethods(all)).First(m => m.Name == "FillWeapon");
    var armours = Troops();
    Console.WriteLine("id|use|tier|swing dmg|thrust dmg|swing spd|thrust spd|handling|kg|m|com|balance|edge|point|guard s|guard strength|swing J|thrust J|" + string.Join("|", armours.Select(a => a.Name + " swing|" + a.Name + " thrust")));
    foreach (XmlNode n in X(@"SandBoxCore\ModuleData\items\weapons.xml").SelectNodes("//CraftedItem")) {
      string tn = n.Attributes["crafting_template"].Value; if (tn.StartsWith("Throwing") || tn == "Javelin") continue;
      var template = om.GetObject<TaleWorlds.Core.CraftingTemplate>(tn);
      var used = Enumerable.Range(0, 4).Select(i => TaleWorlds.Core.WeaponDesignElement.GetInvalidPieceForType((TaleWorlds.Core.CraftingPiece.PieceTypes)i)).ToArray();
      foreach (XmlNode p in n.SelectNodes("Pieces/Piece")) { var piece = om.GetObject<TaleWorlds.Core.CraftingPiece>(p.Attributes["id"].Value); if (piece == null) continue;
        used[(int)piece.PieceType] = TaleWorlds.Core.WeaponDesignElement.CreateUsablePiece(piece, p.Attributes["scale_factor"] != null ? int.Parse(p.Attributes["scale_factor"].Value) : 100); }
      var design = new TaleWorlds.Core.WeaponDesign(template, new TaleWorlds.Localization.TextObject("x"), used);
      var item = new TaleWorlds.Core.ItemObject(n.Attributes["id"].Value);
      typeof(TaleWorlds.Core.ItemObject).GetProperty("WeaponDesign", all).SetValue(item, design);
      float kg = MathF.Round(used.Sum(u => u.ScaledWeight), 2);
      foreach (var wd in template.WeaponDescriptions) {
        if (used.Any(u => u.IsValid && !wd.AvailablePieces.Contains(u.CraftingPiece))) continue;
        var args = new object[] { item, wd, wd.WeaponFlags | design.WeaponFlags, false, null }; fill.Invoke(null, args);
        var w = (TaleWorlds.Core.WeaponComponentData)args[4]; float len = w.GetRealWeaponLength(), bal = Math.Clamp(w.CenterOfMass / len, 0, 1);
        bool two = (w.WeaponFlags & TaleWorlds.Core.WeaponFlags.NotUsableWithOneHand) != 0; int tier = (int)used.Where(u => u.IsValid).Average(u => u.CraftingPiece.PieceTier);
        var cw = new C.Weapon(kg, len, bal, two); var dw = new D.Weapon(kg, len, bal);
        var sk = (D.DamageKind)(int)w.SwingDamageType; var tk = (D.DamageKind)(int)w.ThrustDamageType; bool sw = w.SwingDamageType != TaleWorlds.Core.DamageTypes.Invalid && w.SwingDamage > 0, th = w.ThrustDamageType != TaleWorlds.Core.DamageTypes.Invalid && w.ThrustDamage > 0;
        const float at = 0.78f; float sj = sw ? TaleWorlds.Core.CombatStatCalculator.CalculateStrikeMagnitudeForSwing(w.SwingSpeed / 4.5454545f, at, kg, len, w.TotalInertia, w.CenterOfMass, 0) / D.Tuning.SwingMagnitudePerJoule : 0;
        float tj = th ? TaleWorlds.Core.CombatStatCalculator.CalculateStrikeMagnitudeForThrust(w.ThrustSpeed / 11.764706f, kg, 0, false) / D.Tuning.ThrustMagnitudePerJoule : 0;
        var cells = new List<string>();
        foreach (var a in armours) { cells.Add(sw ? Mean(new D.Strike { Kind = sk, EnergyJ = sj, MassKg = dw.MassBehindSwing(at), Sharpness = dw.Sharpness(sk, w.SwingDamageFactor) }, a) : "-"); cells.Add(th ? Mean(new D.Strike { Kind = tk, Thrust = true, EnergyJ = tj, MassKg = kg + D.Tuning.ArmKg, Sharpness = dw.Sharpness(tk, w.ThrustDamageFactor) }, a) : "-"); }
        Console.WriteLine(string.Join("|", new object[] { item.StringId, wd.StringId, tier, sw ? w.SwingDamage + sk.ToString().Substring(0, 1) : "-", th ? w.ThrustDamage + tk.ToString().Substring(0, 1) : "-", w.SwingSpeed, w.ThrustSpeed, w.Handling, kg.ToString("0.00"), len.ToString("0.00"), w.CenterOfMass.ToString("0.00"), bal.ToString("0.00"),
          sw ? dw.Sharpness(sk, w.SwingDamageFactor).ToString("0.00") : "-", th ? dw.Sharpness(tk, w.ThrustDamageFactor).ToString("0.00") : "-", C.GuardSpeed.Seconds(cw, 150).ToString("0.00"), C.Blocking.Strength(cw, 150).ToString("0"), sj.ToString("0"), tj.ToString("0") }.Concat(cells)));
      }
    }
    Console.WriteLine("== missiles: name|game damage|J|" + string.Join("|", armours.Select(a => a.Name)));
    foreach (var (name, dmg) in new[] { ("hunting bow", 40), ("longbow", 51), ("woodland yew bow", 61), ("noble long bow", 95), ("light crossbow", 77), ("heavy crossbow", 82), ("arbalest", 89), ("bound crossbow", 100) }) {
      float j = (dmg + 2) * D.Tuning.JoulesPerMissileDamage; Console.WriteLine(name + "|" + (dmg + 2) + "|" + j.ToString("0") + "|" + string.Join("|", armours.Select(a => Mean(new D.Strike { Kind = D.DamageKind.Pierce, EnergyJ = j, MassKg = 0.05f, Sharpness = 1f }, a)))); }
    Console.WriteLine("== armour resist: material value cutJ pierceJ absorb cover");
    foreach (var a in armours) { if (a.Piece == null) continue; var p = a.Piece; Console.WriteLine($"{a.Name}|{p.Material}|{p.Value}|{p.ResistJ(D.DamageKind.Cut):0}|{p.ResistJ(D.DamageKind.Pierce):0}|{p.Absorb(1):0.00}|{p.Cover:0.00}"); }
  }
  // Average of many chest hits with skill 100 out of 300, on a fresh man.
  static string Mean(D.Strike s, Suit a) { s.Part = D.BodyPart.Chest; s.Skill = 1f / 3; s.Toughness = 1; var r = new Random(7); double sum = 0; int inj = 0, n = 20000; for (int i = 0; i < n; i++) { var h = D.HitRules.Resolve(s, a.List, 1f, () => (float)r.NextDouble()); sum += Math.Min(100, h.Damage); if (h.Internal) inj++; } return (sum / n).ToString("0") + (inj > 0 ? "*" : ""); }
  class Suit { public string Name; public D.ArmourPiece Piece; public List<D.ArmourPiece> List; }
  static List<Suit> Troops() { Suit S(string n, D.ArmourMaterial m, float v) { var p = new D.ArmourPiece(D.ArmourSlot.Body, D.BodyPart.Chest, m, v); return new Suit { Name = n, Piece = p, List = new List<D.ArmourPiece> { p } }; }
    return new List<Suit> { new Suit { Name = "bare", List = new List<D.ArmourPiece>() }, S("Layered Robe", D.ArmourMaterial.Cloth, 5), S("Studded Leather Coat", D.ArmourMaterial.Leather, 10), S("Southern Chain Mail", D.ArmourMaterial.Mail, 25), S("Light Lamellar", D.ArmourMaterial.Plate, 48) }; }
}