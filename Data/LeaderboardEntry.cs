using System.Text.Json.Serialization;

namespace PTICA.Data;

public sealed class LeaderboardEntry
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = "Аноним";

    [JsonPropertyName("score")]
    public int Score { get; set; }

    [JsonPropertyName("completedAt")]
    public DateTime CompletedAt { get; set; }

    public string DisplayText =>
        $"{Name} — {Score:N0}";
}
