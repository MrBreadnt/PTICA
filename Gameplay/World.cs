using OpenTK.Mathematics;
using PTICA.Core;
using PTICA.Data;
using PTICA.Gameplay.Activities;
using PTICA.Rendering;
using System.Diagnostics;
using System.IO;
using System.Windows.Input;

namespace PTICA.Gameplay;

// Класс World: игровой мир и координатор сцены.
public sealed class World
{
    public Player Player { get; }
    public RatingSystem Rating { get; } = new();

    public float WorldHalf = 18f;
    public const float PlayerHeight = 2f;
    public const float PlayerAspect = 0.75f;
    public const float CamHeight = 3f;
    public const float CamBack = 4f;

    public const int MaxConcurrentActivities = 3;
    public const float SpawnInterval = 8f;

    public event Action<ActivityRuntime>? MinigameRequested;

    private readonly Renderer _renderer;
    private readonly AssetManager _assets;
    private readonly ActivityRegistry _registry;
    private readonly Dictionary<string, int> _modelCache = new();
    private readonly Dictionary<string, int> _textureCache = new();

    private readonly List<SceneObjectRuntime> _objects = new();
    private readonly List<ColliderData> _colliders = new();
    private readonly List<ActivitySpawnData> _spawnPoints = new();
    private readonly List<ActivityRuntime> _activities = new();

    public IReadOnlyList<ActivityRuntime> ActiveActivities => _activities;

    private readonly int _groundTex;
    private const float GroundHalf = 22f;
    private const float GroundTileSize = 6f;

    private float _spawnTimer = 3f;
    private ActivityRuntime? _nearby;

    // Класс SceneObjectRuntime: основной элемент проекта.
    private sealed record SceneObjectRuntime(int ModelId, int TexId,
                                             float X, float Z, float Scale, float RotY);


    private DrawCommand[] _cmd = new DrawCommand[256];
    private int _cmdCount;

    // Функция World: выполняет значимую функцию компонента.
    public World(Player player, Renderer renderer, AssetManager assets, ActivityRegistry registry)
    {
        Player = player;
        _renderer = renderer;
        _assets = assets;
        _registry = registry;

        _groundTex = _assets.LoadTextureOrDefault(
            AssetPaths.Environment.Ground, 100, 180, 90, repeat: true);
    }

    // Функция LoadScene: загружает сцену.
    public void LoadScene(SceneData scene)
    {


        _objects.Clear();
        _colliders.Clear();
        _spawnPoints.Clear();
        _activities.Clear();
        _nearby = null;
        _spawnTimer = 3f;

        foreach (var o in scene.Objects)
        {
            try
            {
                if (!_modelCache.TryGetValue(o.ModelPath, out int modelId))
                {
                    modelId = _renderer.AddModel(ObjLoader.Load(o.ModelPath));
                    _modelCache[o.ModelPath] = modelId;
                }
                if (!_textureCache.TryGetValue(o.TexturePath, out int texId))
                {
                    texId = _assets.LoadTextureOrDefault(o.TexturePath, 180, 180, 180);
                    _textureCache[o.TexturePath] = texId;
                }
                _objects.Add(new SceneObjectRuntime(modelId, texId, o.X, o.Z, o.Scale, o.RotY));
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[World] Object '{o.ModelPath}' could not be loaded: {ex.Message}");
            }
        }

        _colliders.AddRange(scene.Colliders);
        _spawnPoints.AddRange(scene.ActivitySpawns);

        Player.X = 0;
        Player.Z = 0;
    }

    // Функция Update: обновляет состояние за кадр.
    public void Update(float dt, InputState input)
    {
        Player.Update(dt, input, WorldHalf, ResolveCollision);
        UpdateActivities(dt);

        if (_nearby != null && input.WasPressed(Key.E))
            MinigameRequested?.Invoke(_nearby);
    }

    public void UpdateDuringMinigame(float dt)
    {
        UpdateActivities(dt);
    }

    private void UpdateActivities(float dt)
    {
        foreach (var a in _activities) a.Update(dt, this);
        _activities.RemoveAll(a => a.State == ActivityState.Resolved);

        _spawnTimer -= dt;
        if (_spawnTimer <= 0f && _activities.Count < MaxConcurrentActivities)
        {
            TrySpawnOne();
            _spawnTimer = SpawnInterval;
        }


        _nearby = null;
        float best = float.MaxValue;
        foreach (var a in _activities)
        {
            float dx = a.Point.X - Player.X, dz = a.Point.Z - Player.Z;
            float d = dx * dx + dz * dz;
            float r = a.Point.Radius;
            if (d < r * r && d < best) { best = d; _nearby = a; }
        }

        Rating.Update(dt, _activities);
    }

    // Функция TrySpawnOne: проверяет и создаёт активность.
    private void TrySpawnOne()
    {
        var usedIds = _activities.Select(a => a.Point.Id).ToHashSet();
        var free = _spawnPoints.Where(p => !usedIds.Contains(p.Id)).ToList();
        if (free.Count == 0) return;

        var point = free[Random.Shared.Next(free.Count)];
        ActivityRuntime activity;
        try { activity = _registry.Create(point); }
        catch (Exception ex) { Debug.WriteLine($"[World] Spawn: {ex.Message}"); return; }

        _activities.Add(activity);
    }

    // Функция ResolveActivity: выполняет значимую функцию компонента.
    public void ResolveActivity(ActivityRuntime a) => a.Resolve();

    private (float, float) ResolveCollision(float nx, float nz)
    {
        const float PlayerRadius = 0.4f;
        foreach (var c in _colliders)
        {
            float dx = nx - c.X, dz = nz - c.Z;
            float px = c.HalfWidth + PlayerRadius - MathF.Abs(dx);
            float pz = c.HalfDepth + PlayerRadius - MathF.Abs(dz);
            if (px <= 0 || pz <= 0) continue;


            if (px < pz) nx += MathF.Sign(dx) * px;
            else nz += MathF.Sign(dz) * pz;
        }
        return (nx, nz);
    }

    public ActivityRuntime? NearbyActivity => _nearby;

    // Функция GetCamera: вычисляет позицию камеры.
    public void GetCamera(out Vector3 eye, out Vector3 target)
    {
        eye = new Vector3(Player.X, CamHeight, Player.Z + CamBack);
        target = new Vector3(Player.X, 1f, Player.Z);
    }

    // Функция Render: формирует вывод кадра.
    public void Render(Renderer r)
    {
        _cmdCount = 0;
        EnsureCapacity(1 + _objects.Count + _activities.Count + 4);

        EmitGround(_groundTex, 0f, GroundHalf, GroundTileSize, 1f, 1f, 1f);

        foreach (var o in _objects)
        {
            _cmd[_cmdCount++] = new DrawCommand
            {
                Type = DrawCommand.CmdModel,
                ModelId = o.ModelId,
                TexId = o.TexId,
                X = o.X,
                Y = 0,
                Z = o.Z,
                Size = o.Scale,
                Ry = o.RotY,
                R = 1,
                G = 1,
                B = 1,
                A = 1,
            };
        }



        r.DrawBatch(_cmd, _cmdCount);

        foreach (var a in _activities) a.Render(r);


        var playerCmd = new[]
        {
            new DrawCommand
            {
                Type = DrawCommand.CmdBillboard,
                TexId = Player.Animator.CurrentTextureId,
                X = Player.X, Y = 0, Z = Player.Z,
                Size = PlayerHeight, Aspect = PlayerAspect,
                R = 1, G = 1, B = 1, A = 1,
            }
        };
        r.DrawBatch(playerCmd, 1);
    }

    // Функция EnsureCapacity: выполняет значимую функцию компонента.
    private void EnsureCapacity(int n)
    {
        if (_cmd.Length >= n) return;
        Array.Resize(ref _cmd, Math.Max(n, _cmd.Length * 2));
    }

    // Функция EmitGround: выполняет значимую функцию компонента.
    private void EmitGround(int texId, float y, float half, float tileSize,
                            float rr, float gg, float bb) =>
        _cmd[_cmdCount++] = new DrawCommand
        {
            Type = DrawCommand.CmdGround,
            TexId = texId,
            Y = y,
            Size = half,
            Aspect = tileSize,
            R = rr,
            G = gg,
            B = bb,
            A = 1f,
        };
}
