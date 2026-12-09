using System.Globalization;
using System.IO;

namespace PTICA.Rendering;

// Класс ModelData: загруженная модель объекта.
public class ModelData
{
    public float[] Vertices = [];
    public float[] Normals = [];
    public float[] Uvs = [];
    public int[] Indices = [];
    public int VertexCount => Vertices.Length / 3;
    public int IndexCount => Indices.Length;
}

public static class ObjLoader
{
    // Функция Load: выполняет значимую функцию компонента.
    public static ModelData Load(string relativePath)
    {
        var full = Path.Combine(AppContext.BaseDirectory, relativePath);
        if (!File.Exists(full)) throw new FileNotFoundException(full);

        var srcV = new List<(float x, float y, float z)>();
        var srcN = new List<(float x, float y, float z)>();
        var srcU = new List<(float u, float v)>();

        var outV = new List<float>();
        var outN = new List<float>();
        var outU = new List<float>();
        var outI = new List<int>();

        var map = new Dictionary<(int v, int u, int n), int>();
        var inv = CultureInfo.InvariantCulture;

        int ParseIdx(string s, int count)
        {
            int i = int.Parse(s, inv);
            return i < 0 ? count + i : i - 1;
        }

        foreach (var raw in File.ReadLines(full))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line[0] == '#') continue;
            var p = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (p.Length == 0) continue;

            switch (p[0])
            {
                case "v": srcV.Add((float.Parse(p[1], inv), float.Parse(p[2], inv), float.Parse(p[3], inv))); break;
                case "vn": srcN.Add((float.Parse(p[1], inv), float.Parse(p[2], inv), float.Parse(p[3], inv))); break;
                case "vt": srcU.Add((float.Parse(p[1], inv), float.Parse(p[2], inv))); break;
                case "f":
                    {
                        var corner = new int[p.Length - 1];
                        for (int k = 1; k < p.Length; k++)
                        {
                            var parts = p[k].Split('/');
                            int vi = ParseIdx(parts[0], srcV.Count);
                            int ti = parts.Length > 1 && parts[1].Length > 0 ? ParseIdx(parts[1], srcU.Count) : -1;
                            int ni = parts.Length > 2 && parts[2].Length > 0 ? ParseIdx(parts[2], srcN.Count) : -1;

                            var key = (vi, ti, ni);
                            if (!map.TryGetValue(key, out int newIdx))
                            {
                                newIdx = outV.Count / 3;
                                map[key] = newIdx;
                                var vv = srcV[vi];
                                outV.Add(vv.x); outV.Add(vv.y); outV.Add(vv.z);
                                if (ni >= 0) { var nn = srcN[ni]; outN.Add(nn.x); outN.Add(nn.y); outN.Add(nn.z); }
                                if (ti >= 0) { var tt = srcU[ti]; outU.Add(tt.u); outU.Add(1.0f - tt.v); }
                            }
                            corner[k - 1] = newIdx;
                        }
                        for (int k = 1; k < corner.Length - 1; k++)
                        {
                            outI.Add(corner[0]); outI.Add(corner[k]); outI.Add(corner[k + 1]);
                        }
                        break;
                    }
            }
        }

        float minX = float.MaxValue, minY = float.MaxValue, minZ = float.MaxValue;
        float maxX = float.MinValue, maxY = float.MinValue, maxZ = float.MinValue;
        for (int i = 0; i < outV.Count; i += 3)
        {
            if (outV[i] < minX) minX = outV[i];
            if (outV[i] > maxX) maxX = outV[i];
            if (outV[i + 1] < minY) minY = outV[i + 1];
            if (outV[i + 1] > maxY) maxY = outV[i + 1];
            if (outV[i + 2] < minZ) minZ = outV[i + 2];
            if (outV[i + 2] > maxZ) maxZ = outV[i + 2];
        }

        float sizeX = maxX - minX, sizeY = maxY - minY, sizeZ = maxZ - minZ;
        float maxDim = MathF.Max(sizeX, MathF.Max(sizeY, sizeZ));
        float normScale = maxDim > 1e-6f ? 1.0f / maxDim : 1.0f;
        float cx = (minX + maxX) * 0.5f;
        float cz = (minZ + maxZ) * 0.5f;
        float bottomY = minY;

        for (int i = 0; i < outV.Count; i += 3)
        {
            outV[i] = (outV[i] - cx) * normScale;
            outV[i + 1] = (outV[i + 1] - bottomY) * normScale;
            outV[i + 2] = (outV[i + 2] - cz) * normScale;
        }

        return new ModelData
        {
            Vertices = outV.ToArray(),
            Normals = outN.ToArray(),
            Uvs = outU.ToArray(),
            Indices = outI.ToArray(),
        };
    }
}
