using System.Diagnostics;
using System.IO;
using OpenTK.Graphics.OpenGL4;

namespace PTICA.Rendering;

// Класс AssetManager: загрузка и хранение игровых ресурсов.
public sealed class AssetManager : IDisposable
{
    private readonly Dictionary<(string path, bool repeat), int> _textures = new();
    private readonly Dictionary<(byte r, byte g, byte b, byte a), int> _solids = new();
    private readonly Dictionary<string, float> _textureAspects = new(); 
    private readonly List<int> _allTextures = new();
    private bool _disposed;
    private int _radialTexId;
    private readonly Dictionary<int, int> _stainTextures = new();

    // Функция GetStain: выполняет значимую функцию компонента.
    public int GetStain(int seed)
    {
        if (_stainTextures.TryGetValue(seed, out var id)) return id;
        id = TextureLoader.CreateStain(128, seed);
        _stainTextures[seed] = id;
        _allTextures.Add(id);
        return id;
    }
    // Функция Radial: выполняет значимую функцию компонента.
    public int Radial()
    {
        if (_radialTexId != 0) return _radialTexId;
        _radialTexId = TextureLoader.CreateRadial(128);
        _allTextures.Add(_radialTexId);
        return _radialTexId;
    }
    // Функция GetTextureAspect: выполняет значимую функцию компонента.
    public float GetTextureAspect(string relativePath)
        => _textureAspects.TryGetValue(relativePath, out var a) && a > 0f ? a : 1f;
    // Функция LoadTexture: выполняет значимую функцию компонента.
    public int LoadTexture(string relativePath, bool repeat = false)
    {
        var key = (relativePath, repeat);
        if (_textures.TryGetValue(key, out var id)) return id;

        var full = Path.Combine(AppContext.BaseDirectory, relativePath);
        if (!File.Exists(full))
            throw new FileNotFoundException($"[Asset] Texture not found: {relativePath}", full);

        id = TextureLoader.Load(relativePath, out float aspect, repeat);
        _textureAspects[relativePath] = aspect;
        _textures[key] = id;
        _allTextures.Add(id);
        Debug.WriteLine($"[Asset] Loaded texture: {relativePath} (repeat={repeat}) → id={id}");
        return id;
    }

    // Функция LoadTextureOrDefault: выполняет значимую функцию компонента.
    public int LoadTextureOrDefault(string relativePath, byte r, byte g, byte b, byte a = 255, bool repeat = false)
    {
        var full = Path.Combine(AppContext.BaseDirectory, relativePath);
        if (File.Exists(full)) return LoadTexture(relativePath, repeat);
        Debug.WriteLine($"[Asset] Missing {relativePath}, using solid fallback ({r},{g},{b})");
        return Solid(r, g, b, a);
    }

    // Функция Solid: выполняет значимую функцию компонента.
    public int Solid(byte r, byte g, byte b, byte a = 255)
    {
        var key = (r, g, b, a);
        if (_solids.TryGetValue(key, out var id)) return id;

        id = TextureLoader.CreateSolid(r, g, b, a);
        _solids[key] = id;
        _allTextures.Add(id);
        return id;
    }

    // Функция Dispose: выполняет значимую функцию компонента.
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        foreach (var id in _allTextures)
        {
            try { GL.DeleteTexture(id); } catch { /* контекст уже мог умереть */ }
        }

        _allTextures.Clear();
        _textures.Clear();
        _solids.Clear();
        _fonts.Clear();
        _stainTextures.Clear();
    }

    private readonly Dictionary<(string family, float size), FontAtlas> _fonts = new();

    // Функция GetFont: выполняет значимую функцию компонента.
    public FontAtlas GetFont(string fontFamily, float size)
    {
        var key = (fontFamily, size);
        if (_fonts.TryGetValue(key, out var f)) return f;
        f = FontAtlasLoader.Load(fontFamily, size);
        _fonts[key] = f;
        _allTextures.Add(f.TextureId);
        return f;
    }
}
