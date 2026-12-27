using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using OverhaulSkills.Rules;

/// <summary>matched-list.md as one offline page to search, sort, filter and tick. Game data: goes into Skills\build, never into git.</summary>
static class MatchedPage
{
    static readonly string[] Roles = { "Line infantry", "Two-handed", "Archer", "Crossbow", "Melee cavalry", "Ranged cavalry" };

    public static void Write(GameData data)
    {
        // Each number is [in the game, installed 0.2.0, new 0.3.1]; the game's is a text, for two old skills can stand behind one of ours.
        var rows = MatchedList.Lines(data).OrderByDescending(l => l.Moves.Max(m => Math.Abs(m.now - m.was))).ThenBy(l => l.Troop.Id, StringComparer.Ordinal).Select(l => new
        {
            id = l.Troop.Id, name = l.Troop.Name, culture = l.Troop.Culture ?? "none", tier = l.Rank, role = Roles[(int)l.Job], main = (int)l.Main - 1,
            n = Enumerable.Range(1, 6).Select(i => (WeaponSkill)i).Select(s => WeaponSkills.AllOf(l.Today.Carried).Contains(s)
                    ? new object[] { Old(l, s), l.Converted.Skills[s], l.Now.Skills[s] } : null)
                .Append(new object[] { l.Today.Athletics.ToString(), l.Converted.Athletics, l.Now.Athletics })
                .Append(new object[] { l.Today.Riding.ToString(), l.Converted.Riding, l.Now.Riding })
                .Append(new object[] { "–", Math.Round((decimal)l.StrengthBefore, 2, MidpointRounding.AwayFromZero), Math.Round((decimal)l.StrengthNow, 2, MidpointRounding.AwayFromZero) }).ToArray()
        }).ToArray();
        string path = Path.GetFullPath(Path.Combine("Skills", "build", "matched-list.html"));
        // The serializer escapes <, > and &, so no name can end the script.
        File.WriteAllText(path, Page.Replace("/*DATA*/", JsonSerializer.Serialize(rows)), new UTF8Encoding(false));
        Console.WriteLine($"      page of {rows.Length} soldiers written to {path}");
    }

    /// <summary>The game's numbers for the weapons that now go by this skill, such as 90 / 220 for a man with a sword and a greatsword.</summary>
    static string Old(MatchedList.Line l, WeaponSkill s) => string.Join(" / ", l.Today.Carried.Where(k => !WeaponSkills.IsShield(k) && WeaponSkills.Ours(k) == s)
        .Select(WeaponSkills.Today).Distinct().OrderBy(o => o).Select(o => l.Today.Skills[o]));

    const string Page = @"<!DOCTYPE html>
<html lang='en'><head><meta charset='utf-8'><meta name='viewport' content='width=device-width'><title>Soldiers: old and new skills</title>
<style>
:root{color-scheme:light dark;--bg:#fff;--fg:#1c1c1c;--soft:#666;--line:#ddd;--head:#f1f1ee;--up:#13692c;--upb:#dff3e3;--down:#a3201a;--downb:#fbe3e1}
@media(prefers-color-scheme:dark){:root{--bg:#1b1c1e;--fg:#e8e8e6;--soft:#a2a2a2;--line:#3a3b3e;--head:#292a2d;--up:#8fdca2;--upb:#1d3b26;--down:#ffaca5;--downb:#4a2220}}
*{box-sizing:border-box}body{margin:0;background:var(--bg);color:var(--fg);font:14px/1.4 system-ui,'Segoe UI',sans-serif}
header{padding:14px 16px}h1{font-size:20px;margin:0 0 4px}p{margin:4px 0;color:var(--soft);max-width:95ch}
#bar{display:flex;flex-wrap:wrap;gap:8px 12px;align-items:center;margin-top:10px}
input[type=search],select,button,textarea{font:inherit;color:inherit;background:var(--bg);border:1px solid var(--soft);border-radius:4px;padding:5px 8px}button{cursor:pointer;background:var(--head)}
#wrap{overflow:auto;height:calc(100vh - 20px);border-top:1px solid var(--line)}
table{border-collapse:separate;border-spacing:0;width:100%}th,td{padding:5px 8px;border-bottom:1px solid var(--line);text-align:left;white-space:nowrap;vertical-align:top}
th{position:sticky;top:0;background:var(--head);z-index:1;padding:0}th button{border:0;background:none;padding:7px 8px;font-weight:600;width:100%;text-align:left}th span{display:block;padding:7px 8px}
small{color:var(--soft);display:block}.d{display:inline-block;border-radius:3px;padding:0 4px;font-weight:600}.up{color:var(--up);background:var(--upb)}.down{color:var(--down);background:var(--downb)}
td.main b{text-decoration:underline;text-underline-offset:3px}tr.picked td{background:var(--head)}td.tick{text-align:center}td.tick input{width:18px;height:18px}
</style></head><body><header><h1>Soldiers in custom battles: old and new skills</h1>
<p>Each box: <b>new number (0.3.1)</b> and the change from the installed 0.2.0. Below it, small: the original game &rarr; 0.2.0. The main weapon is underlined. An empty box means he carries no such weapon.</p>
<p>Two original numbers, such as 90 / 220, are his old one-handed and two-handed skill, which are now one. The original game has no strength.</p>
<div id='bar'><input type='search' id='q' placeholder='Search by name' aria-label='Search by name'>
<select id='culture' aria-label='Culture'><option value=''>All cultures</option></select><select id='tier' aria-label='Tier'><option value=''>All tiers</option></select><select id='role' aria-label='Role'><option value=''>All roles</option></select>
<label><input type='checkbox' id='worse'> Main weapon gets worse</label><label><input type='checkbox' id='mine'> Only my picks</label>
<label>Number columns sort by <select id='by'><option value='change'>change</option><option value='new'>new number</option></select></label>
<button id='copy'>Copy my picks</button><span id='count' role='status'></span></div>
<textarea id='out' hidden rows='6' style='width:100%;margin-top:8px' aria-label='My picks'></textarea></header>
<div id='wrap'><table><thead><tr id='head'></tr></thead><tbody id='body'></tbody></table></div>
<script>
'use strict';
const ROWS = /*DATA*/;
const NUMBERS = ['Blades','Blunt','Spears','Bow','Crossbow','Thrown','Athletics','Riding','Strength'];
const COLUMNS = [['Biggest change','big'],['Name','name'],['Culture','culture'],['Tier','tier'],['Role','role'],...NUMBERS.map((n, i) => [n, i])];
// Stays the same in later versions, so that ticks aren't lost.
const KEY = 'overhaul-skills-0.3.0-looks-wrong';
const el = id => document.getElementById(id);
const change = (r, i) => r.n[i] ? Math.round((r.n[i][2] - r.n[i][1]) * 100) / 100 : null;
const signed = d => d > 0 ? '+' + d : d < 0 ? '−' + -d : '0';
let picks = new Set(), saved = true, sort = 'big', down = true;
try { picks = new Set(JSON.parse(localStorage.getItem(KEY) || '[]')); } catch (e) { saved = false; }
for (const r of ROWS) {
  // Strength runs from 0 to 1, so it isn't measured against the skills; riding only counts where the list counts it.
  r.big = r.n.slice(0, 8).map((n, i) => change(r, i)).filter(d => d !== null).reduce((a, b) => Math.abs(b) > Math.abs(a) ? b : a, 0);
  r.worse = change(r, r.main) < 0;
}
const add = (parent, tag, text, cls) => { const e = document.createElement(tag); if (text !== undefined) e.textContent = text; if (cls) e.className = cls; parent.append(e); return e; };
const delta = (parent, d) => add(parent, 'span', signed(d), 'd' + (d > 0 ? ' up' : d < 0 ? ' down' : ''));
for (const f of ['culture', 'tier', 'role']) for (const v of [...new Set(ROWS.map(r => r[f]))].sort((a, b) => a < b ? -1 : 1)) { const o = add(el(f), 'option', f === 'tier' ? 'Tier ' + v : v); o.value = v; }
add(add(el('head'), 'th'), 'span', 'Looks wrong');
for (const [title, key] of COLUMNS) {
  const th = add(el('head'), 'th'), b = add(th, 'button', title);
  th.dataset.key = key;
  b.onclick = () => { if (sort === key) down = !down; else { sort = key; down = typeof key === 'number' || key === 'big' || key === 'tier'; } draw(); };
}
for (const r of ROWS) {
  const tr = r.tr = document.createElement('tr'), box = add(add(tr, 'td', undefined, 'tick'), 'input');
  box.type = 'checkbox'; box.checked = picks.has(r.id); box.setAttribute('aria-label', r.name + ' looks wrong');
  tr.classList.toggle('picked', box.checked);
  box.onchange = () => {
    if (box.checked) picks.add(r.id); else picks.delete(r.id);
    tr.classList.toggle('picked', box.checked);
    try { localStorage.setItem(KEY, JSON.stringify([...picks])); } catch (e) { saved = false; }
    count();
  };
  delta(add(tr, 'td'), r.big);
  add(add(tr, 'td', r.name), 'small', r.id);
  add(tr, 'td', r.culture); add(tr, 'td', r.tier); add(tr, 'td', r.role);
  r.n.forEach((n, i) => {
    const td = add(tr, 'td', undefined, i === r.main ? 'main' : '');
    if (!n) return;
    const show = x => i === 8 ? x.toFixed(2) : String(x);
    add(td, 'b', show(n[2])); td.append(' ');
    if (change(r, i)) delta(td, change(r, i));
    add(td, 'small', n[0] + ' → ' + show(n[1]));
  });
}
let shown = 0;
function value(r) { return typeof sort !== 'number' ? (sort === 'big' ? Math.abs(r.big) : r[sort]) : !r.n[sort] ? null : el('by').value === 'new' ? r.n[sort][2] : change(r, sort); }
function draw() {
  const q = el('q').value.trim().toLowerCase();
  const list = ROWS.filter(r => (!q || (r.name + ' ' + r.id).toLowerCase().includes(q)) && ['culture', 'tier', 'role'].every(f => !el(f).value || String(r[f]) === el(f).value)
    && (!el('worse').checked || r.worse) && (!el('mine').checked || picks.has(r.id)));
  list.sort((a, b) => { const x = value(a), y = value(b); if (x === null || y === null) return (x === null) - (y === null); return (x < y ? -1 : x > y ? 1 : 0) * (down ? -1 : 1); });
  el('body').replaceChildren(...list.map(r => r.tr));
  for (const th of el('head').children) if (th.dataset.key !== undefined) th.setAttribute('aria-sort', th.dataset.key !== String(sort) ? 'none' : down ? 'descending' : 'ascending');
  for (const th of el('head').children) { const b = th.querySelector('button'); if (b) b.textContent = b.textContent.replace(/ [▲▼]$/, '') + (th.dataset.key !== String(sort) ? '' : down ? ' ▼' : ' ▲'); }
  shown = list.length; count();
}
function count() { el('count').textContent = shown + ' of ' + ROWS.length + ' shown, ' + picks.size + ' picked' + (saved ? '' : ' (this browser will not keep your picks: copy them before you close the page)'); }
el('copy').onclick = async () => {
  const text = ROWS.filter(r => picks.has(r.id)).map(r => r.name + ' (' + r.id + ')').join('\n');
  if (!text) { el('count').textContent = 'Nothing is ticked yet.'; return; }
  const out = el('out'); out.hidden = false; out.value = text; out.select();
  let done = false;
  try { await navigator.clipboard.writeText(text); done = true; } catch (e) { try { done = document.execCommand('copy'); } catch (e2) { } }
  el('count').textContent = done ? 'Copied ' + text.split('\n').length + ' names.' : 'Press Ctrl+C to copy the names in the box.';
};
el('q').oninput = draw;
for (const id of ['culture', 'tier', 'role', 'worse', 'mine', 'by']) el(id).onchange = draw;
draw();
</script></body></html>
";
}
