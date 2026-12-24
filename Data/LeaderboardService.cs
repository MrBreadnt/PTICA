using System.IO;
using System.Text.Json;

namespace PTICA.Data;

public sealed class LeaderboardService
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
    };

    private readonly string _filePath;

    public LeaderboardService()
    {
        var folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PTICA");
        Directory.CreateDirectory(folder);
        _filePath = Path.Combine(folder, "leaderboard.json");
    }

    public async Task<IReadOnlyList<LeaderboardEntry>> LoadAsync()
    {
        if (!File.Exists(_filePath))
            return Array.Empty<LeaderboardEntry>();

        try
        {
            await using var stream = File.OpenRead(_filePath);
            var entries = await JsonSerializer.DeserializeAsync<List<LeaderboardEntry>>(stream, Options);
            return (entries ?? new List<LeaderboardEntry>())
                .Where(entry => !string.IsNullOrWhiteSpace(entry.Name))
                .OrderByDescending(entry => entry.Score)
                .ThenByDescending(entry => entry.CompletedAt)
                .Take(50)
                .ToArray();
        }
        catch
        {
            return Array.Empty<LeaderboardEntry>();
        }
    }

    public async Task<IReadOnlyList<LeaderboardEntry>> AddAsync(LeaderboardEntry entry)
    {
        var entries = (await LoadAsync()).ToList();
        entries.Add(entry);
        entries = entries
            .OrderByDescending(item => item.Score)
            .ThenByDescending(item => item.CompletedAt)
            .Take(50)
            .ToList();

        await using var stream = File.Create(_filePath);
        await JsonSerializer.SerializeAsync(stream, entries, Options);
        return entries;
    }
}
