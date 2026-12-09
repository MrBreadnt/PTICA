using System.IO;
using System.Text.Json;

namespace PTICA.Data;

public static class SceneSerializer
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        IncludeFields = true,
    };

    // Функция LoadAsync: асинхронно загружает данные.
    public static async Task<SceneData?> LoadAsync(string relativePath)
    {
        var full = ScenePaths.Full(relativePath);
        if (!File.Exists(full)) return null;

        try
        {
            var json = await File.ReadAllTextAsync(full).ConfigureAwait(false);
            return JsonSerializer.Deserialize<SceneData>(json, Options);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[Scene] Load failed: {ex.Message}");
            return null;
        }
    }

    // Функция SaveAsync: асинхронно сохраняет данные.
    public static async Task SaveAsync(SceneData scene, string relativePath)
    {
        ScenePaths.EnsureRoot();
        var full = ScenePaths.Full(relativePath);
        var json = JsonSerializer.Serialize(scene, Options);
        await File.WriteAllTextAsync(full, json).ConfigureAwait(false);
        System.Diagnostics.Debug.WriteLine($"[Scene] Saved → {full}");
    }
}
