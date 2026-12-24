using PTICA.Gameplay.Activities;

namespace PTICA.Gameplay;

// Класс RatingSystem: рейтинг и завершение игры.
public sealed class RatingSystem
{
    public const float Max = 10f;
    public const float Minimum = 0f;

    public float Current { get; private set; } = Max;
    public bool IsGameOver => Current <= 0f;

    public void Reset() => Current = Max;

    public void Update(float dt, IEnumerable<ActivityRuntime> activities)
    {
        if (Current <= Minimum) return;

        float penalty = 0f;
        foreach (var a in activities)
        {
            if (a.State == ActivityState.Penalizing && !a.IsPausedForMiniGame)
                penalty += a.PenaltyPerSecond;
        }

        if (penalty > 0f)
            Current = MathF.Max(Minimum, Current - penalty * dt);
    }
}
