using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;

namespace RegionMovement
{
    /// <summary>
    /// The player's view of their block. When a hostile party the player can see shares the block, the game pauses
    /// and lists the parties there; Ctrl+B lists everyone in the block at any time. The choices come from
    /// <see cref="BlockActions"/>: today only "Interact", which opens the normal encounter menu.
    /// Main thread only.
    /// </summary>
    internal sealed class BlockPrompt
    {
        private int _block;
        private readonly HashSet<MobileParty> _announced = new HashSet<MobileParty>();
        private bool _open;

        public void Tick()
        {
            MobileParty main = MobileParty.MainParty;
            if (main == null || SubModule.Map == null) return;
            int block = BlockEncounters.BlockOf(main);
            if (block != _block)
            {
                _block = block;
                _announced.Clear();
            }
            if (_open) return;

            bool hotkey = (Input.IsKeyDown(InputKey.LeftControl) || Input.IsKeyDown(InputKey.RightControl)) && Input.IsKeyPressed(InputKey.B);
            List<MobileParty> others = Others(main, block);
            if (hotkey)
            {
                if (!CanMeetNow(main)) Note("you can't interact with anyone right now.");
                else if (others.Count == 0) Note("you see no other parties in this block." + Ratings(main));
                else Show(main, others, hostileArrived: false);
                return;
            }

            _announced.RemoveWhere(p => !others.Contains(p));
            if (!CanMeetNow(main)) return;
            List<MobileParty> newHostiles = others.Where(p => IsHostile(main, p) && !_announced.Contains(p)).ToList();
            if (newHostiles.Count == 0) return;
            foreach (MobileParty p in others.Where(p => IsHostile(main, p))) _announced.Add(p);
            Show(main, others, hostileArrived: true);
        }

        /// <summary>The other parties in the block that the player can see, hostiles first.</summary>
        private static List<MobileParty> Others(MobileParty main, int block)
        {
            if (block == 0) return new List<MobileParty>();
            return BlockEncounters.PartiesIn(block)
                .Where(p => p != main && p.IsActive && p.IsVisible && p.MapEvent == null)
                .OrderByDescending(p => IsHostile(main, p))
                .ThenByDescending(p => p.MemberRoster.TotalManCount)
                .ToList();
        }

        private static bool CanMeetNow(MobileParty main) =>
            main.MapEvent == null && main.CurrentSettlement == null && main.AttachedTo == null && main.IsActive
            && PlayerEncounter.Current == null && Campaign.Current.CurrentMenuContext == null;

        private static bool IsHostile(MobileParty main, MobileParty other) =>
            other.MapFaction != null && main.MapFaction != null && other.MapFaction.IsAtWarWith(main.MapFaction);

        private void Show(MobileParty main, List<MobileParty> others, bool hostileArrived)
        {
            var elements = new List<InquiryElement>();
            foreach (MobileParty p in others)
            {
                bool hostile = IsHostile(main, p);
                string title = p.Name + " (" + p.MemberRoster.TotalManCount + " men" + (hostile ? ", hostile" : "") + ")";
                string hint = (p.MapFaction?.Name?.ToString() ?? "No faction") + ": " + p.MemberRoster.TotalHealthyCount + " fit, "
                              + p.MemberRoster.TotalWounded + " wounded";
                elements.Add(new InquiryElement(p, title, null, true, hint));
            }

            Region region = SubModule.Map.Regions[_block];
            string place = region != null ? RegionReport.KindText(SubModule.Map, region) : "this block";
            string title2 = hostileArrived ? "Hostiles in your block" : "Parties in your block";
            // With one action the button is that action; with several, picking a party asks which one next.
            bool single = BlockActions.All.Count == 1;
            string button = single ? BlockActions.All[0].Label : "Choose";
            string text = "Sharing " + place + " with " + others.Count + (others.Count == 1 ? " party" : " parties")
                          + ". Pick one to " + (single ? BlockActions.All[0].Label.ToLowerInvariant() + " with" : "act on") + ", or carry on." + Ratings(main);

            try
            {
                Campaign.Current.TimeControlMode = CampaignTimeControlMode.Stop;
                _open = true;
                MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData(
                    title2, text, elements, true, 1, 1, button, "Carry on",
                    chosen =>
                    {
                        _open = false;
                        if (chosen?.FirstOrDefault()?.Identifier is MobileParty target) ChooseAction(target);
                    },
                    _ => _open = false,
                    "", false), true, false);
            }
            catch (Exception e)
            {
                _open = false;
                Note("couldn't show the block list: " + e.Message);
            }
        }

        private static string Ratings(MobileParty main)
        {
            if (!PartyStates.TryRate(main, out double detection, out double stealth)) return "";
            string text = " Your lookout: " + detection.ToString("0") + " (better the longer you stay). Your camouflage: " + stealth.ToString("0") + ".";
            double own = PartyStates.HeldOffBy(main.AttachedTo ?? main, 1), allies = ScoutGuard.HeldOffAround(main, out _);
            if (own >= 1) text += " Your scouts keep up to " + Math.Floor(own) + " bandits off friends here and next door.";
            if (allies >= 1) text += " Friendly scouts keep up to " + Math.Floor(allies) + " bandits off you.";
            return text;
        }

        private void ChooseAction(MobileParty target)
        {
            MobileParty main = MobileParty.MainParty;
            var elements = new List<InquiryElement>();
            IBlockAction only = null;
            int available = 0;
            foreach (IBlockAction a in BlockActions.All)
            {
                bool ok = a.IsAvailable(main, target, out string reason);
                if (ok) { available++; only = a; }
                elements.Add(new InquiryElement(a, a.Label, null, ok, ok ? null : reason));
            }
            if (available == 0)
            {
                BlockActions.All[0].IsAvailable(main, target, out string why);
                Note("can't act on " + target.Name + ": " + (why ?? "not available") + ".");
                return;
            }
            if (BlockActions.All.Count == 1)
            {
                if (!only.Execute(main, target)) Note(target.Name + " is no longer in reach.");
                return;
            }
            _open = true;
            MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData(
                target.Name.ToString(), "What do you do?", elements, true, 1, 1, "Go", "Back",
                chosen =>
                {
                    _open = false;
                    if (chosen?.FirstOrDefault()?.Identifier is IBlockAction a && !a.Execute(MobileParty.MainParty, target))
                        Note(target.Name + " is no longer in reach.");
                },
                _ => _open = false,
                "", false), true, false);
        }

        private static void Note(string text) =>
            InformationManager.DisplayMessage(new InformationMessage("Regions: " + text, Color.FromUint(0xFFF0E0A0)));
    }
}
