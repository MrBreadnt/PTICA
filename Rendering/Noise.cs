using OpenTK.Mathematics;

namespace PTICA.Rendering;

public static class Noise
{
    public static float[,] GenerateDirtBlobs(int w, int h, int seed,
        int blobCount = 60,
        float minRadiusFrac = 0.030f,
        float maxRadiusFrac = 0.090f,
        float coverage = 0.20f)
    {
        var rng = new Random(seed);
        var sum = new float[w, h];



        var cluster = ValueNoise(w, h, rng, MathF.Max(2f, MathF.Min(w, h) / 6f));

        int placed = 0;
        int attempts = 0;
        int maxAttempts = blobCount * 50;
        while (placed < blobCount && attempts < maxAttempts)
        {
            attempts++;
            int bx = rng.Next(w);
            int by = rng.Next(h);


            if (rng.NextSingle() > cluster[bx, by]) continue;

            float cx = bx + (rng.NextSingle() - 0.5f) * 4f;
            float cy = by + (rng.NextSingle() - 0.5f) * 4f;
            float rFrac = minRadiusFrac + rng.NextSingle() * (maxRadiusFrac - minRadiusFrac);
            float r = rFrac * MathF.Min(w, h);
            float rSq = r * r;

            int x0 = Math.Max(0, (int)(cx - r));
            int x1 = Math.Min(w - 1, (int)(cx + r));
            int y0 = Math.Max(0, (int)(cy - r));
            int y1 = Math.Min(h - 1, (int)(cy + r));

            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x - cx, dy = y - cy;
                    float dSq = dx * dx + dy * dy;
                    if (dSq >= rSq) continue;


                    float t = 1f - dSq / rSq;
                    sum[x, y] += t * t;
                }
            placed++;
        }


        var flat = new float[w * h];
        int idx = 0;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                flat[idx++] = sum[x, y];

        var sorted = (float[])flat.Clone();
        Array.Sort(sorted);
        int tIdx = Math.Clamp((int)(sorted.Length * (1f - coverage)), 0, sorted.Length - 1);
        float threshold = sorted[tIdx];


        var result = new float[w, h];
        const float Ramp = 0.20f;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float t = Math.Clamp((sum[x, y] - threshold) / Ramp, 0f, 1f);
                result[x, y] = t * t * (3f - 2f * t);
            }

        return result;
    }

    private static float[,] ValueNoise(int w, int h, Random rng, float cellSize)
    {
        if (cellSize < 1f) cellSize = 1f;
        int gw = (int)(w / cellSize) + 2;
        int gh = (int)(h / cellSize) + 2;

        var gx = new float[gw * gh];
        var gy = new float[gw * gh];
        for (int i = 0; i < gx.Length; i++)
        {
            float a = (float)(rng.NextDouble() * Math.PI * 2);
            gx[i] = MathF.Cos(a);
            gy[i] = MathF.Sin(a);
        }

        var mask = new float[w, h];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float nx = x / cellSize;
                float ny = y / cellSize;
                int ix = (int)nx, iy = (int)ny;
                float fx = nx - ix, fy = ny - iy;
                float ux = fx * fx * (3 - 2 * fx);
                float uy = fy * fy * (3 - 2 * fy);

                int i00 = iy * gw + ix;
                int i10 = i00 + 1;
                int i01 = (iy + 1) * gw + ix;
                int i11 = i01 + 1;

                float n00 = gx[i00] * fx + gy[i00] * fy;
                float n10 = gx[i10] * (fx - 1) + gy[i10] * fy;
                float n01 = gx[i01] * fx + gy[i01] * (fy - 1);
                float n11 = gx[i11] * (fx - 1) + gy[i11] * (fy - 1);

                float nx0 = n00 + ux * (n10 - n00);
                float nx1 = n01 + ux * (n11 - n01);
                float n = nx0 + uy * (nx1 - nx0);

                mask[x, y] = (n + 1f) * 0.5f;
            }
        }
        return mask;
    }
}
