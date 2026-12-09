using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace PTICA.Data;

// Класс SceneData: данные всей сцены.
public sealed class SceneData
{
    public string Name { get; set; } = "untitled";
    public List<SceneObjectData> Objects { get; set; } = new();
    public List<ColliderData> Colliders { get; set; } = new();
    public List<ActivitySpawnData> ActivitySpawns { get; set; } = new();

    // Функция CreateDefault: выполняет значимую функцию компонента.
    public static SceneData CreateDefault() => new()
    {
        Name = "default",
        Objects = new()
        {
            new SceneObjectData
            {
                ModelPath = "Assets/Models/cashbox.obj",
                TexturePath = "Assets/Models/cashbox.png",
                X = 0, Y = 0, Z = 2, Scale = 10, RotY = 0
            }
        },
        Colliders = new()
        {
            new ColliderData { X = 0, Z = 2, HalfWidth = 1.2f, HalfDepth = 1.2f },
        },
        ActivitySpawns = new()
        {
            new ActivitySpawnData { Id = "dirt_1", ActivityTypeId = "dirt", X = 6,  Z = 6,  Radius = 2.5f },
            new ActivitySpawnData { Id = "dirt_2", ActivityTypeId = "dirt", X = -6, Z = 5,  Radius = 2.5f },
            new ActivitySpawnData { Id = "dirt_3", ActivityTypeId = "dirt", X = 4,  Z = -6, Radius = 2.5f },
        }
    };
}


// Класс DataObject: базовый объект сцены с уведомлениями об изменениях.
public abstract class DataObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    protected void Set<T>(ref T field, T value, [CallerMemberName] string? n = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        PropertyChanged?.Invoke(this, new(n));
    }
    // Функция Raise: выполняет значимую функцию компонента.
    protected void Raise([CallerMemberName] string? n = null)
        => PropertyChanged?.Invoke(this, new(n));
}

// Класс SceneObjectData: данные модели в сцене.
public sealed class SceneObjectData : DataObject
{
    private string _modelPath = "";
    private string _texturePath = "";
    private float _x, _y, _z;
    private float _scale = 1f;
    private float _rotY;

    public string ModelPath { get => _modelPath; set => Set(ref _modelPath, value); }
    public string TexturePath { get => _texturePath; set => Set(ref _texturePath, value); }
    public float X { get => _x; set => Set(ref _x, value); }
    public float Y { get => _y; set => Set(ref _y, value); }
    public float Z { get => _z; set => Set(ref _z, value); }
    public float Scale { get => _scale; set => Set(ref _scale, value); }
    public float RotY { get => _rotY; set => Set(ref _rotY, value); }
}

// Класс ColliderData: прямоугольный коллайдер сцены.
public sealed class ColliderData : DataObject
{
    private float _x, _z;
    private float _halfWidth = 1f;
    private float _halfDepth = 1f;

    public float X { get => _x; set => Set(ref _x, value); }
    public float Z { get => _z; set => Set(ref _z, value); }
    public float HalfWidth { get => _halfWidth; set => Set(ref _halfWidth, value); }
    public float HalfDepth { get => _halfDepth; set => Set(ref _halfDepth, value); }
}

// Класс ActivitySpawnData: точка появления активности.
public sealed class ActivitySpawnData : DataObject
{
    private string _id = "";
    private string _activityTypeId = "";
    private float _x, _z;
    private float _radius = 2.5f;
    private List<string> _linkedPointIds = new();

    public string Id { get => _id; set => Set(ref _id, value); }
    public string ActivityTypeId { get => _activityTypeId; set => Set(ref _activityTypeId, value); }
    public float X { get => _x; set => Set(ref _x, value); }
    public float Z { get => _z; set => Set(ref _z, value); }
    public float Radius { get => _radius; set => Set(ref _radius, value); }
    public List<string> LinkedPointIds { get => _linkedPointIds; set => Set(ref _linkedPointIds, value); }

    [JsonIgnore]
    public string LinkedIdsCsv
    {
        get => string.Join(", ", _linkedPointIds);
        set
        {
            var ids = (value ?? "")
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Trim())
                .Where(s => s.Length > 0)
                .ToList();
            _linkedPointIds = ids;
            Raise();
        }
    }
}
