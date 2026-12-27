using System;
using System.IO;
using Newtonsoft.Json.Linq;

namespace RegionMovement
{
    /// <summary>A town, castle or village that holds a territory. Ids are 1-based: towns and castles first, then villages.</summary>
    public sealed class Seat
    {
        public int Id;
        public string Name;
        public char Kind;          // 't' town, 'c' castle, 'v' village
        public double X, Y;        // the settlement's middle; the gates of towns and castles stand 2 to 6 units away, in a neighbouring block
        public bool HasPort;
        public double PortX, PortY; // where the settlement's fleet docks (War Sails port_posX/Y)
        public int LandFace = -1;  // the open-land face the settlement stands on, or the nearest one
        public int WaterFace = -1; // the navigable face its port lies in

        public string KindName => Kind == 't' ? "Town" : Kind == 'c' ? "Castle" : "Village";
    }

    /// <summary>The region painter's export (ModuleData/regions.json): region and territory id per navmesh face.</summary>
    public sealed class RegionFile
    {
        public int Faces;
        public int[] Region;
        public int[] Territory;
        public Seat[] Seats;

        public static RegionFile Load(string path)
        {
            JObject o = JObject.Parse(File.ReadAllText(path));
            int version = (int)o["version"];
            if (version != 1) throw new InvalidDataException("Unsupported regions.json version " + version);
            var file = new RegionFile
            {
                Faces = (int)o["faces"],
                Region = o["region"].ToObject<int[]>(),
                Territory = o["territory"].ToObject<int[]>()
            };
            if (file.Region.Length != file.Faces || file.Territory.Length != file.Faces)
                throw new InvalidDataException("regions.json arrays don't match its face count " + file.Faces);

            var seats = (JArray)o["seats"];
            file.Seats = new Seat[seats.Count];
            for (int i = 0; i < seats.Count; i++)
            {
                var s = (JArray)seats[i];
                var seat = new Seat
                {
                    Id = i + 1,
                    Name = (string)s[0],
                    Kind = ((string)s[1])[0],
                    X = (double)s[2],
                    Y = (double)s[3]
                };
                if (s.Count >= 6)
                {
                    seat.HasPort = true;
                    seat.PortX = (double)s[4];
                    seat.PortY = (double)s[5];
                }
                file.Seats[i] = seat;
            }
            foreach (int t in file.Territory)
                if (t < 0 || t > file.Seats.Length) throw new InvalidDataException("Territory id " + t + " has no seat");
            return file;
        }
    }
}
