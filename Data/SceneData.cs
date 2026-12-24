using System.Text.Json.Serialization;

namespace PTICA.Data;

// Класс SceneData: данные всей сцены.
public sealed class SceneData
{
    public string Name { get; set; } = "untitled";
    public List<SceneObjectData> Objects { get; set; } = new();
    public List<SpriteAssetData> SpriteAssets { get; set; } = new();
    public List<ActivitySpawnData> ActivitySpawns { get; set; } = new();
    public PlayerSpawnData PlayerSpawn { get; set; } = new();

    public static SceneData CreateDefault() => new()
    {
        Name = "2d-test-scene",
        SpriteAssets = CreateDefaultSpriteAssets(),
        Objects = new()
        {
            new SceneObjectData
            {
                Name = "Cashbox",
                SpritePath = "Assets/Sprites/Props/cashbox.png",
                X = 0, Z = 1.5f, Width = 4f, Height = 4.5f
            },
            new SceneObjectData
            {
                Name = "Shelf display",
                SpritePath = "Assets/Sprites/Props/product_1.png",
                ActivityPointId = "shelf_sorting",
                ActivitySpritePath = "Assets/Sprites/Props/product_2.png",
                X = -5, Z = -5, Width = 3.5f, Height = 3.5f
            }
        },
        ActivitySpawns = new()
        {
            new ActivitySpawnData { Id = "dirt_1", ActivityTypeId = "dirt", X = 6, Z = 6, Radius = 2.5f },
            new ActivitySpawnData { Id = "dirt_2", ActivityTypeId = "dirt", X = -6, Z = 5, Radius = 2.5f },
            new ActivitySpawnData { Id = "dirt_3", ActivityTypeId = "dirt", X = 4, Z = -6, Radius = 2.5f },
            new ActivitySpawnData { Id = "shelf_sorting", ActivityTypeId = "shelf_sorting", X = -5, Z = -5, Radius = 2.5f },
            new ActivitySpawnData
            {
                Id = "checkout",
                ActivityTypeId = "checkout",
                X = 0, Z = -0.5f, Radius = 2.5f,
                LinkedPointIds = new() { "queue_1", "queue_2", "queue_3" },
            },
            new ActivitySpawnData { Id = "queue_1", ActivityTypeId = "queue_slot", X = 0, Z = -1.8f },
            new ActivitySpawnData { Id = "queue_2", ActivityTypeId = "queue_slot", X = 0, Z = -3.1f },
            new ActivitySpawnData { Id = "queue_3", ActivityTypeId = "queue_slot", X = 0, Z = -4.4f },
        }
    };

    public static List<SpriteAssetData> CreateDefaultSpriteAssets() => new()
    {
        new SpriteAssetData
        {
            TexturePath = "Assets/Sprites/Props/cashbox.png",
            HitboxX = 0.1f, HitboxY = 0.72f, HitboxWidth = 0.8f, HitboxHeight = 0.28f,
        },
        new SpriteAssetData
        {
            TexturePath = "Assets/Sprites/Characters/idle_0.png",
            HitboxX = 0.2f, HitboxY = 0.67f, HitboxWidth = 0.6f, HitboxHeight = 0.33f,
        },
        new SpriteAssetData
        {
            TexturePath = "Assets/Sprites/Characters/idle_1.png",
            HitboxX = 0.2f, HitboxY = 0.67f, HitboxWidth = 0.6f, HitboxHeight = 0.33f,
        },
        new SpriteAssetData
        {
            TexturePath = "Assets/Sprites/Characters/walk_0.png",
            HitboxX = 0.2f, HitboxY = 0.67f, HitboxWidth = 0.6f, HitboxHeight = 0.33f,
        },
        new SpriteAssetData
        {
            TexturePath = "Assets/Sprites/Characters/walk_1.png",
            HitboxX = 0.2f, HitboxY = 0.67f, HitboxWidth = 0.6f, HitboxHeight = 0.33f,
        },
        new SpriteAssetData
        {
            TexturePath = "Assets/Sprites/Characters/walk_2.png",
            HitboxX = 0.2f, HitboxY = 0.67f, HitboxWidth = 0.6f, HitboxHeight = 0.33f,
        },
        new SpriteAssetData
        {
            TexturePath = "Assets/Sprites/Characters/walk_3.png",
            HitboxX = 0.2f, HitboxY = 0.67f, HitboxWidth = 0.6f, HitboxHeight = 0.33f,
        },
        new SpriteAssetData
        {
            TexturePath = "Assets/Sprites/Environment/ground.png",
            HitboxWidth = 0f, HitboxHeight = 0f,
        },
    };
}


// A placed sprite uses its bottom-center point as its world-space anchor.
public sealed class SceneObjectData
{
    private string _spritePath = "";

    public string Name { get; set; } = "Object";
    public string SpritePath
    {
        get => _spritePath;
        set
        {
            if (!string.IsNullOrWhiteSpace(value))
                _spritePath = value;
        }
    }
    public string ActivityPointId { get; set; } = "";
    public string ActivitySpritePath { get; set; } = "";
    public float X { get; set; }
    public float Z { get; set; }
    public float Width { get; set; } = 2f;
    public float Height { get; set; } = 2f;
    public bool FadeWhenPlayerBehind { get; set; } = true;

    [JsonPropertyName("TexturePath")]
    public string? LegacyTexturePath
    {
        set
        {
            if (string.IsNullOrWhiteSpace(SpritePath) && !string.IsNullOrWhiteSpace(value))
                SpritePath = value.Replace("Assets/Models/cashbox.png", "Assets/Sprites/Props/cashbox.png");
        }
    }
}

public sealed class PlayerSpawnData
{
    public float X { get; set; }
    public float Z { get; set; }
}

public sealed class SpriteAssetData
{
    public string TexturePath { get; set; } = "";
    public float HitboxX { get; set; }
    public float HitboxY { get; set; } = 2f / 3f;
    public float HitboxWidth { get; set; } = 1f;
    public float HitboxHeight { get; set; } = 1f / 3f;
    public float TextureBoxX { get; set; }
    public float TextureBoxY { get; set; }
    public float TextureBoxWidth { get; set; } = 1f;
    public float TextureBoxHeight { get; set; } = 1f;
}

// Класс ActivitySpawnData: точка появления активности.
public sealed class ActivitySpawnData
{
    public string Id { get; set; } = "";
    public string ActivityTypeId { get; set; } = "";
    public float X { get; set; }
    public float Z { get; set; }
    public float Radius { get; set; } = 2.5f;
    public List<string> LinkedPointIds { get; set; } = new();
}
