using System;
using System.IO;
using System.Text;

namespace RegionMapCheck
{
    /// <summary>One navmesh polygon as stored in navmesh.bin.</summary>
    public sealed class NavFace
    {
        public int[] Vertices;
        public int[] Edges;
        public int Terrain;
    }

    /// <summary>Reader for the campaign map's navmesh.bin. The format is described in DESIGN.md.</summary>
    public sealed class NavMeshFile
    {
        private const int HeaderSize = 48;
        private const int MaxPayload = 256 * 1024 * 1024;

        public string Path;
        public float[] X;
        public float[] Y;
        public int[] EdgeV0;
        public int[] EdgeV1;
        public NavFace[] Faces;

        public static NavMeshFile Load(string path)
        {
            byte[] file = File.ReadAllBytes(path);
            if (file.Length < HeaderSize || Encoding.ASCII.GetString(file, 0, 4) != "RNM1")
                throw new InvalidDataException("Not an RNM1 navmesh file: " + path);
            int version = BitConverter.ToInt32(file, 8);
            if (version != 3)
                throw new InvalidDataException("Unsupported navmesh version " + version + ": " + path);
            long size = BitConverter.ToInt64(file, 16);
            if (size <= 0 || size > MaxPayload)
                throw new InvalidDataException("Implausible navmesh size " + size + ": " + path);

            NavMeshFile mesh = Parse(DecodeLz4Block(file, HeaderSize, (int)size));
            mesh.Path = path;
            return mesh;
        }

        private static NavMeshFile Parse(byte[] d)
        {
            if (Encoding.ASCII.GetString(d, 0, 4) != "NMG9")
                throw new InvalidDataException("Unexpected navmesh payload type");
            int p = 4;
            var mesh = new NavMeshFile();

            int vertexCount = ReadCount(d, ref p, 12);
            mesh.X = new float[vertexCount];
            mesh.Y = new float[vertexCount];
            for (int i = 0; i < vertexCount; i++, p += 12)
            {
                mesh.X[i] = BitConverter.ToSingle(d, p);
                mesh.Y[i] = BitConverter.ToSingle(d, p + 4);
            }

            int edgeCount = ReadCount(d, ref p, 24);
            mesh.EdgeV0 = new int[edgeCount];
            mesh.EdgeV1 = new int[edgeCount];
            for (int i = 0; i < edgeCount; i++, p += 24)
            {
                mesh.EdgeV0[i] = CheckIndex(BitConverter.ToInt32(d, p + 4), vertexCount, "edge vertex");
                mesh.EdgeV1[i] = CheckIndex(BitConverter.ToInt32(d, p + 8), vertexCount, "edge vertex");
            }

            int faceCount = ReadCount(d, ref p, 25);
            mesh.Faces = new NavFace[faceCount];
            for (int i = 0; i < faceCount; i++)
            {
                int n = BitConverter.ToInt32(d, p);
                p += 4;
                if (n < 3 || n > 64)
                    throw new InvalidDataException("Face " + i + " has " + n + " corners");
                var face = new NavFace { Vertices = new int[n], Edges = new int[n] };
                for (int k = 0; k < n; k++, p += 4)
                    face.Vertices[k] = CheckIndex(BitConverter.ToInt32(d, p), vertexCount, "face vertex");
                for (int k = 0; k < n; k++, p += 4)
                    face.Edges[k] = CheckIndex(BitConverter.ToInt32(d, p), edgeCount, "face edge");
                face.Terrain = BitConverter.ToInt32(d, p + 8);
                p += 21;
                mesh.Faces[i] = face;
            }
            return mesh;
        }

        private static int ReadCount(byte[] d, ref int p, int minRecordSize)
        {
            int count = BitConverter.ToInt32(d, p);
            p += 4;
            if (count < 0 || (long)count * minRecordSize > d.Length - p)
                throw new InvalidDataException("Implausible record count " + count + " at offset " + (p - 4));
            return count;
        }

        private static int CheckIndex(int value, int count, string what)
        {
            if (value < 0 || value >= count)
                throw new InvalidDataException("Bad " + what + " index " + value);
            return value;
        }

        /// <summary>Average of the corner points.</summary>
        public void GetVertexAverage(int faceIndex, out double x, out double y)
        {
            int[] v = Faces[faceIndex].Vertices;
            x = 0;
            y = 0;
            foreach (int i in v)
            {
                x += X[i];
                y += Y[i];
            }
            x /= v.Length;
            y /= v.Length;
        }

        /// <summary>Area centroid, which lies inside any convex face.</summary>
        public void GetCentroid(int faceIndex, out double x, out double y)
        {
            int[] v = Faces[faceIndex].Vertices;
            // Work relative to the first corner: the faces are small and far from the origin.
            double ox = X[v[0]], oy = Y[v[0]], area2 = 0, cx = 0, cy = 0;
            for (int k = 0; k < v.Length; k++)
            {
                int i = v[k], j = v[(k + 1) % v.Length];
                double xi = X[i] - ox, yi = Y[i] - oy, xj = X[j] - ox, yj = Y[j] - oy;
                double cross = xi * yj - xj * yi;
                area2 += cross;
                cx += (xi + xj) * cross;
                cy += (yi + yj) * cross;
            }
            if (Math.Abs(area2) < 1e-9)
            {
                GetVertexAverage(faceIndex, out x, out y);
                return;
            }
            x = ox + cx / (3 * area2);
            y = oy + cy / (3 * area2);
        }

        /// <summary>For each edge, the one or two faces that use it (-1 = none).</summary>
        public int[][] BuildEdgeFaces(out int overusedEdges)
        {
            var result = new int[EdgeV0.Length][];
            overusedEdges = 0;
            for (int f = 0; f < Faces.Length; f++)
            {
                foreach (int e in Faces[f].Edges)
                {
                    if (result[e] == null) result[e] = new[] { f, -1 };
                    else if (result[e][1] < 0) result[e][1] = f;
                    else overusedEdges++;
                }
            }
            return result;
        }

        private static byte[] DecodeLz4Block(byte[] src, int start, int outputLength)
        {
            var dst = new byte[outputLength];
            int s = start, d = 0;
            while (d < outputLength)
            {
                int token = src[s++];
                int literals = ReadLength(src, ref s, token >> 4);
                Array.Copy(src, s, dst, d, literals);
                s += literals;
                d += literals;
                if (d >= outputLength) break;

                int offset = src[s] | (src[s + 1] << 8);
                s += 2;
                int match = ReadLength(src, ref s, token & 15) + 4;
                if (offset == 0 || offset > d)
                    throw new InvalidDataException("Corrupt navmesh compression data");
                // Byte by byte: a match may overlap the bytes it is producing.
                for (int i = 0; i < match; i++, d++) dst[d] = dst[d - offset];
            }
            return dst;
        }

        private static int ReadLength(byte[] src, ref int s, int length)
        {
            if (length != 15) return length;
            int b;
            do
            {
                b = src[s++];
                length += b;
            } while (b == 255);
            return length;
        }
    }
}
