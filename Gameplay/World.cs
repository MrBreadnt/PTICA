using PTICA.Core;
using PTICA.Data;
using PTICA.Gameplay.Activities;
using PTICA.Rendering;
using System.Diagnostics;
using System.Windows.Input;

namespace PTICA.Gameplay;

public sealed class World
{
    private const float GroundHalf = 22f;
    private const float GroundTileSize = 6f;
    private const float PlayerOcclusionAlpha = 0.45f;
    // Удерживает эффект при небольших колебаниях хитбоксов на границе столкновения.
    private const float OcclusionHysteresis = 0.1f;

    public const float WorldHalf = 18f;
    public const int MaxConcurrentActivities = 3;
    public const float SpawnInterval = 8f;

    private readonly AssetManager _assets;
    private readonly ActivityRegistry _registry;
    private readonly Dictionary<string, SpriteAssetData> _spriteAssets = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<int, SpriteAssetData> _spriteAssetsByTexture = new();
    private readonly List<SceneObjectRuntime> _objects = new();
    private readonly List<ActivitySpawnData> _spawnPoints = new();
    private readonly List<ActivityRuntime> _activities = new();
    private readonly Dictionary<string, int> _remainingGoals = new(StringComparer.Ordinal);
    private readonly int _groundTex;
    private readonly float _groundTextureAspect;

    private float _spawnTimer = 3f;
    private ActivityRuntime? _nearby;

    private sealed record SceneObjectRuntime(SceneObjectData Data, int TextureId, SpriteAssetData Asset)
    {
        public bool IsFaded { get; set; }
    }
    private readonly record struct RectF(float Left, float Top, float Right, float Bottom)
    {
        public bool Intersects(RectF other) =>
            Left < other.Right && Right > other.Left &&
            Top < other.Bottom && Bottom > other.Top;

        public bool IntersectsWithMargin(RectF other, float margin) =>
            Left < other.Right + margin && Right > other.Left - margin &&
            Top < other.Bottom + margin && Bottom > other.Top - margin;

        public bool OverlapsByMoreThan(RectF other, float minimumOverlap) =>
            MathF.Min(Right, other.Right) - MathF.Max(Left, other.Left) > minimumOverlap &&
            MathF.Min(Bottom, other.Bottom) - MathF.Max(Top, other.Top) > minimumOverlap;
    }

    private readonly record struct WorldDrawItem(float Depth, int Order, DrawCommand Command);

    public Player Player { get; }
    public RatingSystem Rating { get; } = new();
    public IReadOnlyList<ActivityRuntime> ActiveActivities => _activities;
    public ActivityRuntime? NearbyActivity => _nearby;
    public event Action<ActivityRuntime>? MinigameRequested;

    public World(Player player, AssetManager assets, ActivityRegistry registry)
    {
        Player = player;
        _assets = assets;
        _registry = registry;
        var groundPath = AssetPaths.Environment.Ground;
        _groundTex = _assets.LoadTextureOrDefault(groundPath, 100, 180, 90, repeat: true);
        _groundTextureAspect = _assets.GetTextureAspect(groundPath);
    }

    public void LoadScene(SceneData scene)
    {
        _objects.Clear();
        _spawnPoints.Clear();
        _activities.Clear();
        _spriteAssets.Clear();
        _spriteAssetsByTexture.Clear();
        _nearby = null;
        _spawnTimer = 3f;

        foreach (var asset in scene.SpriteAssets)
        {
            if (string.IsNullOrWhiteSpace(asset.TexturePath))
                continue;

            _spriteAssets[asset.TexturePath] = asset;
            var textureId = _assets.LoadTextureOrDefault(asset.TexturePath, 180, 180, 180);
            _spriteAssetsByTexture[textureId] = asset;
        }

        foreach (var o in scene.Objects)
        {
            try
            {
                var asset = GetSpriteAsset(o.SpritePath);
                var textureId = _assets.LoadTextureOrDefault(o.SpritePath, 180, 180, 180);
                _spriteAssetsByTexture[textureId] = asset;
                _objects.Add(new SceneObjectRuntime(o, textureId, asset));
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[World] Sprite '{o.SpritePath}' could not be loaded: {ex.Message}");
            }
        }

        _spawnPoints.AddRange(scene.ActivitySpawns);
        Player.X = scene.PlayerSpawn.X;
        Player.Z = scene.PlayerSpawn.Z;
    }

    public void Update(float dt, InputState input)
    {
        Player.Update(dt, input, WorldHalf, ResolveCollision);
        UpdateActivities(dt);

        if (_nearby != null && input.WasPressed(Key.E))
            MinigameRequested?.Invoke(_nearby);
    }

    public void UpdateDuringMinigame(float dt) => UpdateActivities(dt);

    public void ConfigureShiftGoals(IReadOnlyDictionary<string, int> goals)
    {
        _remainingGoals.Clear();
        foreach (var goal in goals)
            _remainingGoals[goal.Key] = goal.Value;
    }

    public bool RecordSuccessfulActivity(ActivityRuntime activity)
    {
        if (_remainingGoals.TryGetValue(activity.Point.ActivityTypeId, out int remaining) && remaining > 0)
            _remainingGoals[activity.Point.ActivityTypeId] =
                Math.Max(0, remaining - activity.SuccessfulUnits);

        return _remainingGoals.Count > 0 &&
            _remainingGoals.Values.All(value => value <= 0);
    }

    private void UpdateActivities(float dt)
    {
        foreach (var activity in _activities)
            activity.Update(dt);
        _activities.RemoveAll(a => a.State == ActivityState.Resolved);

        _spawnTimer -= dt;
        if (_spawnTimer <= 0f && _activities.Count < MaxConcurrentActivities)
        {
            TrySpawnOne();
            _spawnTimer = SpawnInterval;
        }

        _nearby = null;
        float best = float.MaxValue;
        foreach (var activity in _activities)
        {
            float dx = activity.Point.X - Player.X;
            float dz = activity.Point.Z - Player.Z;
            float distanceSquared = dx * dx + dz * dz;
            float radius = activity.Point.Radius;
            if (distanceSquared < radius * radius && distanceSquared < best)
            {
                best = distanceSquared;
                _nearby = activity;
            }
        }

        Rating.Update(dt, _activities);
    }

    private void TrySpawnOne()
    {
        var usedIds = _activities.Select(a => a.Point.Id).ToHashSet();
        var linkedIds = _spawnPoints
            .SelectMany(point => point.LinkedPointIds)
            .ToHashSet(StringComparer.Ordinal);
        var free = _spawnPoints
            .Where(point => !usedIds.Contains(point.Id)
                && !linkedIds.Contains(point.Id)
                && _remainingGoals.TryGetValue(point.ActivityTypeId, out int remaining)
                && remaining > 0)
            .ToList();
        if (free.Count == 0)
            return;

        var point = free[Random.Shared.Next(free.Count)];
        try
        {
            var activity = _registry.Create(point);
            var linkedPoints = _spawnPoints
                .Where(candidate => point.LinkedPointIds.Contains(candidate.Id, StringComparer.Ordinal))
                .ToArray();
            activity.SetLinkedPoints(linkedPoints, _assets);
            _activities.Add(activity);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[World] Spawn: {ex.Message}");
        }
    }

    private (float, float) ResolveCollision(float nextX, float nextZ)
    {
        var playerAsset = GetPlayerAsset();
        var playerBox = GetWorldBox(
            nextX, nextZ, Player.SpriteWidth, Player.SpriteHeight, playerAsset, hitbox: true);
        foreach (var sceneObject in _objects)
        {
            var objectAsset = GetSceneObjectAsset(sceneObject);
            var objectBox = GetWorldBox(
                sceneObject.Data.X, sceneObject.Data.Z,
                sceneObject.Data.Width, sceneObject.Data.Height,
                objectAsset, hitbox: true);
            if (!playerBox.Intersects(objectBox))
                continue;

            float overlapX = MathF.Min(playerBox.Right - objectBox.Left, objectBox.Right - playerBox.Left);
            float overlapY = MathF.Min(playerBox.Bottom - objectBox.Top, objectBox.Bottom - playerBox.Top);
            if (overlapX < overlapY)
            {
                float direction = MathF.Sign(Player.X - sceneObject.Data.X);
                if (direction == 0f)
                    direction = MathF.Sign(nextX - Player.X);
                if (direction == 0f)
                    direction = 1f;
                nextX += direction * overlapX;
            }
            else
            {
                float direction = MathF.Sign(Player.Z - sceneObject.Data.Z);
                if (direction == 0f)
                    direction = MathF.Sign(nextZ - Player.Z);
                if (direction == 0f)
                    direction = 1f;
                nextZ += direction * overlapY;
            }
        }

        return (nextX, nextZ);
    }

    public void Render(Renderer renderer)
    {
        var commands = new List<DrawCommand>(1 + _objects.Count + _activities.Count);

        commands.Add(new DrawCommand
        {
            Type = DrawCommand.CmdRect,
            TexId = _groundTex,
            X = -GroundHalf,
            Y = -GroundHalf,
            Width = GroundHalf * 2f,
            Height = GroundHalf * 2f,
            UvScaleX = GroundHalf * 2f / GroundTileSize,
            UvScaleY = GroundHalf * 2f / GroundTileSize * _groundTextureAspect,
            R = 1f, G = 1f, B = 1f, A = 1f,
        });
        renderer.DrawBatch(commands.ToArray(), commands.Count);

        foreach (var activity in _activities)
            activity.Render(renderer);

        var playerAsset = GetPlayerAsset();
        var playerTextureBox = GetWorldBox(Player.X, Player.Z, Player.SpriteWidth, Player.SpriteHeight, playerAsset, hitbox: false);
        var playerHitbox = GetWorldBox(Player.X, Player.Z, Player.SpriteWidth, Player.SpriteHeight, playerAsset, hitbox: true);
        var drawables = new List<WorldDrawItem>(_objects.Count * 2 + 1);
        int order = 0;
        foreach (var sceneObject in _objects)
        {
            string texturePath = GetSceneObjectTexturePath(sceneObject);
            var objectAsset = GetSceneObjectAsset(sceneObject, texturePath);
            var objectTextureBox = GetWorldBox(
                sceneObject.Data.X, sceneObject.Data.Z,
                sceneObject.Data.Width, sceneObject.Data.Height,
                objectAsset, hitbox: false);
            var objectHitbox = GetWorldBox(
                sceneObject.Data.X, sceneObject.Data.Z,
                sceneObject.Data.Width, sceneObject.Data.Height,
                objectAsset, hitbox: true);

            bool fade = sceneObject.Data.FadeWhenPlayerBehind &&
                (sceneObject.IsFaded
                    ? Player.Z < sceneObject.Data.Z + OcclusionHysteresis &&
                      playerTextureBox.IntersectsWithMargin(objectTextureBox, OcclusionHysteresis) &&
                      !playerHitbox.OverlapsByMoreThan(objectHitbox, OcclusionHysteresis)
                    : Player.Z < sceneObject.Data.Z &&
                      playerTextureBox.Intersects(objectTextureBox) &&
                      !playerHitbox.Intersects(objectHitbox));
            sceneObject.IsFaded = fade;

            drawables.Add(new WorldDrawItem(sceneObject.Data.Z, order++, new DrawCommand
            {
                Type = DrawCommand.CmdSprite,
                TexId = GetSceneObjectTexture(sceneObject, texturePath),
                X = sceneObject.Data.X,
                Y = sceneObject.Data.Z,
                Width = sceneObject.Data.Width,
                Height = sceneObject.Data.Height,
                UvScaleX = 1f,
                UvScaleY = 1f,
                R = 1f, G = 1f, B = 1f, A = fade ? PlayerOcclusionAlpha : 1f,
            }));

            if (fade)
            {
                drawables.Add(new WorldDrawItem(sceneObject.Data.Z, order++, new DrawCommand
                {
                    Type = DrawCommand.CmdRect,
                    X = objectHitbox.Left,
                    Y = objectHitbox.Top,
                    Width = objectHitbox.Right - objectHitbox.Left,
                    Height = objectHitbox.Bottom - objectHitbox.Top,
                    R = 0.5f, G = 0.5f, B = 0.5f, A = 0.3f,
                }));
            }
        }

        drawables.Add(new WorldDrawItem(Player.Z, order, new DrawCommand
        {
            Type = DrawCommand.CmdSprite,
            TexId = Player.Animator.CurrentTextureId,
            X = Player.X,
            Y = Player.Z,
            Width = Player.SpriteWidth,
            Height = Player.SpriteHeight,
            UvScaleX = 1f,
            UvScaleY = 1f,
            R = 1f, G = 1f, B = 1f, A = 1f,
            FlipX = Player.FacingLeft,
        }));

        var spriteCommands = drawables
            .OrderBy(item => item.Depth)
            .ThenBy(item => item.Order)
            .Select(item => item.Command)
            .ToArray();
        renderer.DrawBatch(spriteCommands, spriteCommands.Length);
    }

    private SpriteAssetData GetSpriteAsset(string path)
    {
        if (_spriteAssets.TryGetValue(path, out var asset))
            return asset;

        asset = new SpriteAssetData { TexturePath = path };
        _spriteAssets[path] = asset;
        return asset;
    }

    private string GetSceneObjectTexturePath(SceneObjectRuntime sceneObject)
    {
        if (!string.IsNullOrWhiteSpace(sceneObject.Data.ActivityPointId))
        {
            var activity = _activities.FirstOrDefault(candidate =>
                string.Equals(candidate.Point.Id, sceneObject.Data.ActivityPointId, StringComparison.Ordinal));
            if (activity != null && activity.State != ActivityState.Resolved &&
                !string.IsNullOrWhiteSpace(sceneObject.Data.ActivitySpritePath))
                return sceneObject.Data.ActivitySpritePath;
        }

        return sceneObject.Data.SpritePath;
    }

    private SpriteAssetData GetSceneObjectAsset(
        SceneObjectRuntime sceneObject, string? texturePath = null)
    {
        texturePath ??= GetSceneObjectTexturePath(sceneObject);
        return string.Equals(texturePath, sceneObject.Data.SpritePath, StringComparison.OrdinalIgnoreCase)
            ? sceneObject.Asset
            : GetSpriteAsset(texturePath);
    }

    private int GetSceneObjectTexture(SceneObjectRuntime sceneObject, string texturePath) =>
        string.Equals(texturePath, sceneObject.Data.SpritePath, StringComparison.OrdinalIgnoreCase)
            ? sceneObject.TextureId
            : _assets.LoadTextureOrDefault(texturePath, 180, 180, 180);

    private SpriteAssetData GetPlayerAsset() =>
        _spriteAssetsByTexture.TryGetValue(Player.Animator.CurrentTextureId, out var asset)
            ? asset
            : new SpriteAssetData();

    private static RectF GetWorldBox(
        float x, float z, float width, float height, SpriteAssetData asset, bool hitbox)
    {
        float leftFraction = hitbox ? asset.HitboxX : asset.TextureBoxX;
        float topFraction = hitbox ? asset.HitboxY : asset.TextureBoxY;
        float widthFraction = hitbox ? asset.HitboxWidth : asset.TextureBoxWidth;
        float heightFraction = hitbox ? asset.HitboxHeight : asset.TextureBoxHeight;

        leftFraction = Math.Clamp(leftFraction, 0f, 1f);
        topFraction = Math.Clamp(topFraction, 0f, 1f);
        widthFraction = Math.Clamp(widthFraction, 0f, 1f - leftFraction);
        heightFraction = Math.Clamp(heightFraction, 0f, 1f - topFraction);

        float left = x - width * 0.5f + width * leftFraction;
        float top = z - height + height * topFraction;
        return new RectF(left, top, left + width * widthFraction, top + height * heightFraction);
    }
}
