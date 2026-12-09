using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using OpenTK.Graphics.OpenGL4;
using GLPixelFormat = OpenTK.Graphics.OpenGL4.PixelFormat;

namespace PTICA.Rendering;

public static class TextureLoader
{

    private const int GL_TEXTURE_MAX_ANISOTROPY_EXT = 0x84FE;
    private const int GL_MAX_TEXTURE_MAX_ANISOTROPY_EXT = 0x84FF;

    // Функция Load: выполняет значимую функцию компонента.
    public static int Load(string relativePath, out float aspect, bool repeat = false)
    {
        var full = Path.Combine(AppContext.BaseDirectory, relativePath);
        if (!File.Exists(full)) throw new FileNotFoundException(full);

        using var stream = File.OpenRead(full);
        var decoder = BitmapDecoder.Create(stream,
            BitmapCreateOptions.PreservePixelFormat,
            BitmapCacheOption.OnLoad);
        var converted = new FormatConvertedBitmap(decoder.Frames[0],
            PixelFormats.Bgra32, null, 0);

        int w = converted.PixelWidth;
        int h = converted.PixelHeight;
        aspect = w / (float)h;

        int stride = w * 4;
        byte[] pixels = new byte[stride * h];
        converted.CopyPixels(pixels, stride, 0);

        for (int i = 0; i < pixels.Length; i += 4)
            (pixels[i], pixels[i + 2]) = (pixels[i + 2], pixels[i]);

        var wrap = repeat ? TextureWrapMode.Repeat : TextureWrapMode.ClampToEdge;

        int tex = GL.GenTexture();
        GL.BindTexture(TextureTarget.Texture2D, tex);
        GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba,
            w, h, 0, GLPixelFormat.Rgba, PixelType.UnsignedByte, pixels);


        GL.GenerateMipmap(GenerateMipmapTarget.Texture2D);


        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter,
            (int)TextureMagFilter.Nearest);


        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter,
            (int)TextureMinFilter.NearestMipmapLinear);

        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)wrap);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)wrap);


        ApplyAnisotropy(Math.Min(8, GetMaxAnisotropy()));

        GL.BindTexture(TextureTarget.Texture2D, 0);
        return tex;
    }

    // Функция CreateSolid: выполняет значимую функцию компонента.
    public static int CreateSolid(byte r, byte g, byte b, byte a)
    {
        int tex = GL.GenTexture();
        GL.BindTexture(TextureTarget.Texture2D, tex);
        var pixel = new[] { r, g, b, a };
        GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba,
            1, 1, 0, GLPixelFormat.Rgba, PixelType.UnsignedByte, pixel);


        GL.GenerateMipmap(GenerateMipmapTarget.Texture2D);

        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter,
            (int)TextureMagFilter.Nearest);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter,
            (int)TextureMinFilter.NearestMipmapLinear);

        GL.BindTexture(TextureTarget.Texture2D, 0);
        return tex;
    }

    // Функция GetMaxAnisotropy: выполняет значимую функцию компонента.
    private static int GetMaxAnisotropy()
    {
        try
        {
            GL.GetInteger((GetPName)GL_MAX_TEXTURE_MAX_ANISOTROPY_EXT, out int max);
            return Math.Max(1, max);
        }
        catch
        {
            return 1;
        }
    }

    // Функция ApplyAnisotropy: выполняет значимую функцию компонента.
    private static void ApplyAnisotropy(int levels)
    {
        if (levels <= 1) return;
        try
        {
            GL.TexParameter(TextureTarget.Texture2D,
                (TextureParameterName)GL_TEXTURE_MAX_ANISOTROPY_EXT, levels);
        }
        catch { /* extension not available */ }
    }
    // Функция CreateStain: выполняет значимую функцию компонента.
    public static int CreateStain(int size, int seed)
    {
        var rng = new Random(seed);

        var boundary = FBm(size, size, rng, octaves: 5, baseCell: size / 8f);
        var holes = FBm(size, size, rng, octaves: 3, baseCell: size / 4f);
        var speck = FBm(size, size, rng, octaves: 2, baseCell: size / 20f);

        var pixels = new byte[size * size * 4];
        float cx = (size - 1) * 0.5f;
        float cy = (size - 1) * 0.5f;
        float maxR = MathF.Min(cx, cy);

        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x - cx, dy = y - cy;
                float r = MathF.Sqrt(dx * dx + dy * dy) / maxR;


                float n = boundary[x, y];
                float localBoundary = 0.30f + n * 0.55f;
                float a = 1f - Math.Clamp((r - localBoundary + 0.10f) / 0.25f, 0f, 1f);
                a = a * a * (3f - 2f * a);



                float h = holes[x, y];
                float holeT = Math.Clamp((h - 0.38f) / 0.15f, 0f, 1f);
                float holeMask = holeT * holeT * (3f - 2f * holeT);
                a *= holeMask;


                float s = speck[x, y];
                a *= 0.10f + s * 0.60f;

                int i = (y * size + x) * 4;
                pixels[i + 0] = 255;
                pixels[i + 1] = 255;
                pixels[i + 2] = 255;
                pixels[i + 3] = (byte)(a * 255f);
            }

        int tex = GL.GenTexture();
        GL.BindTexture(TextureTarget.Texture2D, tex);
        GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba,
            size, size, 0, GLPixelFormat.Rgba, PixelType.UnsignedByte, pixels);

        GL.GenerateMipmap(GenerateMipmapTarget.Texture2D);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter,
            (int)TextureMagFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter,
            (int)TextureMinFilter.LinearMipmapLinear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS,
            (int)TextureWrapMode.ClampToEdge);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT,
            (int)TextureWrapMode.ClampToEdge);

        GL.BindTexture(TextureTarget.Texture2D, 0);
        return tex;
    }
    private static float[,] FBm(int w, int h, Random rng, int octaves, float baseCell)
{
    var result = new float[w, h];
    float amp = 1f, freq = 1f, ampSum = 0f;

    for (int o = 0; o < octaves; o++)
    {
        var layer = ValueNoise(w, h, rng, baseCell / freq);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                result[x, y] += layer[x, y] * amp;
        ampSum += amp;
        amp *= 0.5f;
        freq *= 2f;
    }

    for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
            result[x, y] /= ampSum;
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
    return mask;
}
    // Функция CreateRadial: выполняет значимую функцию компонента.
    public static int CreateRadial(int size = 128, float power = 2.0f)
    {
        var pixels = new byte[size * size * 4];
        float cx = (size - 1) * 0.5f;
        float cy = (size - 1) * 0.5f;
        float maxR = MathF.Min(cx, cy);

        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x - cx, dy = y - cy;
                float r = MathF.Sqrt(dx * dx + dy * dy) / maxR;
                float a = Math.Clamp(1f - r, 0f, 1f);
                a = MathF.Pow(a, power);

                int i = (y * size + x) * 4;
                pixels[i + 0] = 255;
                pixels[i + 1] = 255;
                pixels[i + 2] = 255;
                pixels[i + 3] = (byte)(a * 255f);
            }

        int tex = GL.GenTexture();
        GL.BindTexture(TextureTarget.Texture2D, tex);
        GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba,
            size, size, 0, GLPixelFormat.Rgba, PixelType.UnsignedByte, pixels);

        GL.GenerateMipmap(GenerateMipmapTarget.Texture2D);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter,
            (int)TextureMagFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter,
            (int)TextureMinFilter.LinearMipmapLinear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS,
            (int)TextureWrapMode.ClampToEdge);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT,
            (int)TextureWrapMode.ClampToEdge);

        GL.BindTexture(TextureTarget.Texture2D, 0);
        return tex;
    }
}
