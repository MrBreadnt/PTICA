using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using OpenTK.Graphics.OpenGL4;
using GLPixelFormat = OpenTK.Graphics.OpenGL4.PixelFormat;

namespace PTICA.Rendering;

public static class FontAtlasLoader
{
    private const int CellPadding = 8;
    private const int UvInset = 2;
    private const int Cols = 16;

    // Функция Load: выполняет значимую функцию компонента.
    public static FontAtlas Load(string fontSource, float fontSize)
    {


        var ff = ResolveFontFamily(fontSource);

        var charset = BuildCharset();
        int charCount = charset.Count;

        var tf = new Typeface(ff, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

        float maxW = 0, maxH = 0;
        foreach (var c in charset)
        {
            var ft = MakeText(c, tf, fontSize);
            maxW = MathF.Max(maxW, (float)ft.Width);
            maxH = MathF.Max(maxH, (float)ft.Height);
        }
        int cellW = (int)MathF.Ceiling(maxW) + CellPadding * 2;
        int cellH = (int)MathF.Ceiling(maxH) + CellPadding * 2;

        int rows = (charCount + Cols - 1) / Cols;
        int atlasW = cellW * Cols;
        int atlasH = cellH * rows;

        var dv = new DrawingVisual();
        TextOptions.SetTextRenderingMode(dv, TextRenderingMode.Grayscale);
        TextOptions.SetTextFormattingMode(dv, TextFormattingMode.Ideal);

        using (var dc = dv.RenderOpen())
        {
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, atlasW, atlasH));
            for (int i = 0; i < charCount; i++)
            {
                int col = i % Cols;
                int row = i / Cols;
                var ft = MakeText(charset[i], tf, fontSize);
                dc.DrawText(ft, new Point(col * cellW + CellPadding, row * cellH + CellPadding));
            }
        }

        var rtb = new RenderTargetBitmap(atlasW, atlasH, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(dv);

        var conv = new FormatConvertedBitmap(rtb, PixelFormats.Bgra32, null, 0);
        int stride = atlasW * 4;
        byte[] pixels = new byte[stride * atlasH];
        conv.CopyPixels(pixels, stride, 0);

        for (int i = 0; i < pixels.Length; i += 4)
            (pixels[i], pixels[i + 2]) = (pixels[i + 2], pixels[i]);

        int tex = GL.GenTexture();
        GL.BindTexture(TextureTarget.Texture2D, tex);
        GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba,
            atlasW, atlasH, 0, GLPixelFormat.Rgba, PixelType.UnsignedByte, pixels);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter,
            (int)TextureMinFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter,
            (int)TextureMagFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS,
            (int)TextureWrapMode.ClampToEdge);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT,
            (int)TextureWrapMode.ClampToEdge);
        GL.BindTexture(TextureTarget.Texture2D, 0);

        var atlas = new FontAtlas
        {
            TextureId = tex,
            AtlasWidth = atlasW,
            AtlasHeight = atlasH,
            LineHeight = cellH,
        };

        for (int i = 0; i < charCount; i++)
        {
            int col = i % Cols;
            int row = i / Cols;
            var ft = MakeText(charset[i], tf, fontSize);

            atlas.Chars[charset[i]] = new CharMetrics
            {
                U0 = (col * cellW + UvInset) / (float)atlasW,
                V0 = (row * cellH + UvInset) / (float)atlasH,
                U1 = ((col + 1) * cellW - UvInset) / (float)atlasW,
                V1 = ((row + 1) * cellH - UvInset) / (float)atlasH,
                Width = cellW,
                Height = cellH,
                OffsetX = 0,
                OffsetY = 0,
                Advance = (float)ft.WidthIncludingTrailingWhitespace,
            };
        }

        return atlas;
    }




    // Функция ResolveFontFamily: выполняет значимую функцию компонента.
    private static FontFamily ResolveFontFamily(string source)
    {
        if (string.IsNullOrWhiteSpace(source))
            return new FontFamily("Segoe UI");

        string ext = Path.GetExtension(source).ToLowerInvariant();
        if (ext != ".ttf" && ext != ".otf")
            return new FontFamily(source);

        string full = Path.IsPathRooted(source)
            ? source
            : Path.Combine(AppContext.BaseDirectory, source);

        if (!File.Exists(full))
            throw new FileNotFoundException($"[Font] Font file not found: {full}");


        var fromFile = Fonts.GetFontFamilies(full);
        foreach (var f in fromFile)
            return f;


        var dir = Path.GetDirectoryName(full)!;
        var stem = Path.GetFileNameWithoutExtension(full);
        var fromDir = Fonts.GetFontFamilies(dir);
        foreach (var f in fromDir)
            if (f.Source.Contains(stem, StringComparison.OrdinalIgnoreCase))
                return f;
        foreach (var f in fromDir)
            return f;

        throw new InvalidOperationException(
            $"[Font] No font families found in {full}. " +
            $"Try renaming the file or use family name explicitly.");
    }

    // Функция MakeText: выполняет значимую функцию компонента.
    private static FormattedText MakeText(char c, Typeface tf, float size) =>
        new FormattedText(c.ToString(), CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight, tf, size, Brushes.White, 1.0);

    // Функция BuildCharset: выполняет значимую функцию компонента.
    private static List<char> BuildCharset()
    {
        var set = new List<char>(400);
        for (char c = (char)32; c <= (char)126; c++) set.Add(c);
        for (char c = (char)0x0400; c <= (char)0x04FF; c++) set.Add(c);
        return set;
    }
}
