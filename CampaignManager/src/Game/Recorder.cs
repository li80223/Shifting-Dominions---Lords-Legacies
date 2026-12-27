using System;
using System.IO;
using System.Linq;
using OverhaulCampaignManager.Rules;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Library;

namespace OverhaulCampaignManager.Game
{
    /// <summary>
    /// Watch only: once a week it reads the campaign and adds to a text file in our Reports folder. Off unless the file
    /// recorder-on.txt lies in the module's folder. It is no campaign behaviour, so the save knows nothing of it.
    /// To drop it: delete this folder and the lines in SubModule.cs that name it.
    /// </summary>
    internal sealed class Recorder
    {
        private static string ModuleFolder => System.IO.Path.Combine(BasePath.Name, "Modules", "OverhaulCampaignManager");
        private const string Switch = "recorder-on.txt";

        private string _file;
        private Recording _recording;
        private bool _failed;

        /// <summary>
        /// Only starts to listen: a new campaign has no id and no world yet at this point. The listeners belong to this campaign's
        /// own events and go when it does.
        /// </summary>
        public static void Attach()
        {
            try
            {
                if (!File.Exists(System.IO.Path.Combine(ModuleFolder, Switch))) return;
                var recorder = new Recorder();
                CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(recorder, _ => recorder.Try(recorder.Open));
                CampaignEvents.WeeklyTickEvent.AddNonSerializedListener(recorder, () => recorder.Try(recorder.Look));
            }
            catch (Exception e) { Report(e); }
        }

        private void Try(Action step)
        {
            if (_failed) return;
            try { step(); }
            catch (Exception e) { _failed = true; Report(e); }
        }

        private void Open()
        {
            string folder = System.IO.Path.Combine(ModuleFolder, "Reports");
            Directory.CreateDirectory(folder);
            // One report per campaign. The id is the game's own and random; it holds no name.
            string id = new string((Campaign.Current.UniqueGameId ?? "unknown").Where(char.IsLetterOrDigit).ToArray());
            _file = System.IO.Path.Combine(folder, "campaign-" + id + ".txt");
            Snapshot now = CampaignReader.Read(out _, out _);
            bool known = File.Exists(_file);
            _recording = new Recording(known ? File.ReadAllLines(_file) : null, now.Day);
            _recording.Begin(now);
            File.AppendAllLines(_file, (known ? new string[0] : Recording.Head).Concat(new[] { Recording.Start(now.Day) }));
        }

        private void Look()
        {
            if (_recording == null) return;
            Snapshot now = CampaignReader.Read(out int gold, out float prosperity);
            File.AppendAllLines(_file, _recording.Look(now, gold, prosperity, out _));
        }

        private static void Report(Exception e) => Debug.Print("OverhaulCampaignManager: the recorder stopped after an error: " + e);
    }
}
