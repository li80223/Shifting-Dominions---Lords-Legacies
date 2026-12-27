using System.Threading;

namespace RegionMovement
{
    /// <summary>
    /// Route hours between blocks, one table per block asked about, made on first use. The AI asks about settlements
    /// thousands of times an hour, so a route search per question would be far too slow. Safe on worker threads.
    /// </summary>
    public sealed class BlockDistances
    {
        private readonly RegionMap _map;
        private readonly float[][] _from;

        public BlockDistances(RegionMap map)
        {
            _map = map;
            _from = new float[map.Regions.Length][];
        }

        /// <summary>Route hours at base speed between a settlement's block and any block; infinity if there is no way on foot.</summary>
        public float Hours(int settlementBlock, int block)
        {
            if (settlementBlock <= 0 || block <= 0 || settlementBlock >= _from.Length || block >= _from.Length
                || _map.Regions[settlementBlock] == null) return float.PositiveInfinity;
            float[] table = Volatile.Read(ref _from[settlementBlock]);
            if (table == null)
            {
                table = RegionRoute.HoursFrom(_map, settlementBlock); // two threads may both make it; they get the same numbers
                Volatile.Write(ref _from[settlementBlock], table);
            }
            return table[block];
        }
    }
}
