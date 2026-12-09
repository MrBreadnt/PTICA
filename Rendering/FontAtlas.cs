namespace PTICA.Rendering;

// Класс CharMetrics: метрики символа в текстовом атласе.
public struct CharMetrics
{
    public float U0, V0, U1, V1;
    public float Width, Height;
    public float OffsetX, OffsetY;
    public float Advance;
}

// Класс FontAtlas: текстовый атлас и метрики шрифта.
public sealed class FontAtlas
{
    public int TextureId;
    public int AtlasWidth, AtlasHeight;
    public float LineHeight;
    public Dictionary<char, CharMetrics> Chars = new();
}
