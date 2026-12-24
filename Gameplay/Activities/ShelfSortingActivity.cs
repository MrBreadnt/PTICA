using PTICA.Data;
using PTICA.Rendering;
using PTICA.ViewModels;

namespace PTICA.Gameplay.Activities;

public sealed class ShelfSortingActivity : ActivityRuntime
{
    public override float GraceSeconds => 15f;
    public override float PenaltyPerSecond => 0.05f;

    public ShelfSortingActivity(ActivitySpawnData point) : base(point) { }

    public override void Render(Renderer renderer) { }

    public override MiniGameViewModel CreateMiniGame() => new ShelfSortingMiniGameViewModel();
}
