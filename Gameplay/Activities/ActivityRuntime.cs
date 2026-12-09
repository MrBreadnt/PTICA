using PTICA.Data;
using PTICA.Rendering;
using PTICA.ViewModels;

namespace PTICA.Gameplay.Activities;

// Класс ActivityState: основной элемент проекта.
public enum ActivityState
{
    WaitingGrace,
    Penalizing,
    Resolved,
}

// Класс ActivityRuntime: базовый экземпляр игровой активности.
public abstract class ActivityRuntime
{
    public ActivitySpawnData Point { get; }
    public ActivityState State { get; protected set; } = ActivityState.WaitingGrace;
    public float GraceTimer { get; protected set; }

    public abstract float GraceSeconds { get; }

    public abstract float PenaltyPerSecond { get; }

    // Функция virtual: выполняет значимую функцию компонента.
    public virtual (float r, float g, float b) MarkerColor => (1f, 0.55f, 0.15f);

    // Функция ActivityRuntime: выполняет значимую функцию компонента.
    protected ActivityRuntime(ActivitySpawnData point)
    {
        Point = point;
        GraceTimer = GraceSeconds;
    }

    // Функция Update: обновляет состояние за кадр.
    public virtual void Update(float dt, World world)
    {
        if (State == ActivityState.WaitingGrace)
        {
            GraceTimer -= dt;
            if (GraceTimer <= 0f) State = ActivityState.Penalizing;
        }
    }

    // Функция Render: формирует вывод кадра.
    public abstract void Render(Renderer r);

    // Функция CreateMiniGame: выполняет значимую функцию компонента.
    public abstract MiniGameViewModel CreateMiniGame();

    // Функция Resolve: отмечает активность выполненной.
    public void Resolve() => State = ActivityState.Resolved;
}
