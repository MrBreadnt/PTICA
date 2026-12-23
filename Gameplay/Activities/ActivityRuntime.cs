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

    protected ActivityRuntime(ActivitySpawnData point)
    {
        Point = point;
        GraceTimer = GraceSeconds;
    }

    public virtual void Update(float dt)
    {
        if (State == ActivityState.WaitingGrace)
        {
            GraceTimer -= dt;
            if (GraceTimer <= 0f) State = ActivityState.Penalizing;
        }
    }

    public abstract void Render(Renderer r);

    public abstract MiniGameViewModel CreateMiniGame();

    public virtual void SetLinkedPoints(IReadOnlyList<ActivitySpawnData> points, AssetManager assets) { }

    public void Resolve() => State = ActivityState.Resolved;
}
