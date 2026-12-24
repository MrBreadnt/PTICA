using PTICA.Core;
using PTICA.Data;
using PTICA.Rendering;
using PTICA.ViewModels;

namespace PTICA.Gameplay.Activities;

public sealed class CheckoutActivity : ActivityRuntime
{
    private const float CustomerArrivalSeconds = 6f;
    private readonly List<ActivitySpawnData> _queuePoints = new();
    private float _arrivalTimer = CustomerArrivalSeconds;
    private int _customerTexture;
    private float _customerWidth;
    private float _customerHeight = 1.6f;

    public int CustomerCount { get; private set; } = 1;
    public override int SuccessfulUnits => Math.Clamp(CustomerCount, 1, _queuePoints.Count);
    public override float GraceSeconds => 15f;
    public override float PenaltyPerSecond => 0.08f;

    public CheckoutActivity(ActivitySpawnData point) : base(point) { }

    public override void SetLinkedPoints(IReadOnlyList<ActivitySpawnData> points, AssetManager assets)
    {
        _queuePoints.Clear();
        _queuePoints.AddRange(points);

        var customerImage = AssetPaths.Player.Idle0;
        _customerTexture = assets.LoadTexture(customerImage);
        _customerWidth = _customerHeight * assets.GetTextureAspect(customerImage);
    }

    public override void Update(float dt)
    {
        base.Update(dt);
        if (IsPausedForMiniGame)
            return;
        if (CustomerCount >= _queuePoints.Count || _queuePoints.Count == 0)
            return;

        _arrivalTimer -= dt;
        if (_arrivalTimer <= 0f)
        {
            CustomerCount++;
            _arrivalTimer = CustomerArrivalSeconds;
        }
    }

    public override void Render(Renderer r)
    {
        if (_queuePoints.Count == 0 || _customerTexture == 0)
            return;

        int count = Math.Min(CustomerCount, _queuePoints.Count);
        var commands = new DrawCommand[count];
        for (int i = 0; i < count; i++)
        {
            var point = _queuePoints[i];
            commands[i] = new DrawCommand
            {
                Type = DrawCommand.CmdSprite,
                TexId = _customerTexture,
                X = point.X,
                Y = point.Z,
                Width = _customerWidth,
                Height = _customerHeight,
                UvScaleX = 1f,
                UvScaleY = 1f,
                R = 1f, G = 1f, B = 1f, A = 1f,
            };
        }

        r.DrawBatch(commands, commands.Length);
    }

    public override MiniGameViewModel CreateMiniGame() =>
        new CheckoutScanningMiniGameViewModel(CustomerCount);
}
