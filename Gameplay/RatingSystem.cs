using PTICA.Gameplay.Activities;

namespace PTICA.Gameplay;

// Класс RatingSystem: рейтинг и завершение игры.
public sealed class RatingSystem
{
    public const float Max = 10f;

    public float Current { get; private set; } = Max;
    public bool IsGameOver => Current <= 0f;
    public event Action? GameOver;

    // Функция Reset: выполняет значимую функцию компонента.
    public void Reset() => Current = Max;

    // Функция Update: обновляет состояние за кадр.
    public void Update(float dt, IEnumerable<ActivityRuntime> activities)
    {
        if (IsGameOver) return;

        float penalty = 0f;
        foreach (var a in activities)
        {
            if (a.State == ActivityState.Penalizing)
                penalty += a.PenaltyPerSecond;
        }

        if (penalty > 0f)
            Current = MathF.Max(0f, Current - penalty * dt);

        if (IsGameOver) GameOver?.Invoke();
    }
}
