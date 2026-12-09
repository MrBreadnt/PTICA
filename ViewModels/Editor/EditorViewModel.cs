using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows.Input;
using OpenTK.Mathematics;
using PTICA.Core;
using PTICA.Data;
using PTICA.Gameplay.Activities;
using PTICA.Rendering;
using ReactiveUI;

namespace PTICA.ViewModels.Editor;

// Класс EditorPlaceMode: основной элемент проекта.
public enum EditorPlaceMode { None, Object, Collider, ActivityPoint }
// Класс EditorSelectionKind: основной элемент проекта.
public enum EditorSelectionKind { None, Object, Collider, Point }

// Класс EditorItemVm: элемент текущего выбора в редакторе.
public sealed class EditorItemVm : ReactiveObject
{
    public EditorSelectionKind Kind { get; }
    public object Data { get; }

    private string _label;
    public string Label
    {
        get => _label;
        set => this.RaiseAndSetIfChanged(ref _label, value);
    }

    // Функция EditorItemVm: выполняет значимую функцию компонента.
    public EditorItemVm(string label, EditorSelectionKind kind, object data)
    {
        _label = label;
        Kind = kind;
        Data = data;
    }
}

// Класс EditorViewModel: управление режимом редактора сцены.
public sealed class EditorViewModel : ReactiveObject
{
    private readonly Renderer _renderer;
    private readonly AssetManager _assets;
    private readonly ActivityRegistry _registry;
    private readonly SceneService _sceneService;
    private readonly Dictionary<string, int> _modelCache = new();
    private readonly Dictionary<string, int> _texCache = new();


    public SceneData Scene { get; private set; } = new();


    private EditorPlaceMode _mode = EditorPlaceMode.Collider;
    public EditorPlaceMode Mode
    {
        get => _mode;
        set => this.RaiseAndSetIfChanged(ref _mode, value);
    }
    public IReadOnlyList<EditorPlaceMode> AvailableModes { get; } =
        Enum.GetValues<EditorPlaceMode>().ToList();


    private readonly ObservableCollection<string> _activityTypes = new();
    public ReadOnlyObservableCollection<string> AvailableActivityTypes { get; }

    private string _selectedActivityType = "";
    public string SelectedActivityType
    {
        get => _selectedActivityType;
        set => this.RaiseAndSetIfChanged(ref _selectedActivityType, value);
    }


    private readonly ObservableCollection<EditorItemVm> _items = new();
    public ReadOnlyObservableCollection<EditorItemVm> Items { get; }

    private EditorItemVm? _selectedItem;
    public EditorItemVm? SelectedItem
    {
        get => _selectedItem;
        set
        {
            this.RaiseAndSetIfChanged(ref _selectedItem, value);
            this.RaisePropertyChanged(nameof(SelectedObject));
            this.RaisePropertyChanged(nameof(SelectedCollider));
            this.RaisePropertyChanged(nameof(SelectedPoint));
            this.RaisePropertyChanged(nameof(HasObjectSelected));
            this.RaisePropertyChanged(nameof(HasColliderSelected));
            this.RaisePropertyChanged(nameof(HasPointSelected));
        }
    }

    public SceneObjectData? SelectedObject => SelectedItem?.Data as SceneObjectData;
    public ColliderData? SelectedCollider => SelectedItem?.Data as ColliderData;
    public ActivitySpawnData? SelectedPoint => SelectedItem?.Data as ActivitySpawnData;
    public bool HasObjectSelected => SelectedObject != null;
    public bool HasColliderSelected => SelectedCollider != null;
    public bool HasPointSelected => SelectedPoint != null;


    private string _statusMessage = "";
    public string StatusMessage
    {
        get => _statusMessage;
        private set => this.RaiseAndSetIfChanged(ref _statusMessage, value);
    }


    private static readonly Vector3 EditorEye = new(0f, 32f, 22f);
    private static readonly Vector3 EditorTarget = new(0f, 0f, 0f);
    private const float EditorFovDeg = 60f;

    // Функция EditorViewModel: выполняет значимую функцию компонента.
    public EditorViewModel(Renderer renderer, AssetManager assets,
        ActivityRegistry registry, SceneService sceneService)
    {
        _renderer = renderer;
        _assets = assets;
        _registry = registry;
        _sceneService = sceneService;

        foreach (var id in _registry.RegisteredIds)
            _activityTypes.Add(id);
        AvailableActivityTypes = new ReadOnlyObservableCollection<string>(_activityTypes);

        Items = new ReadOnlyObservableCollection<EditorItemVm>(_items);

        if (_activityTypes.Count > 0)
            _selectedActivityType = _activityTypes[0];
    }


    // Функция LoadScene: загружает сцену.
    public void LoadScene(SceneData scene)
    {
        Scene = scene;
        foreach (var o in scene.Objects) EnsureModel(o.ModelPath);
        RebuildItems();
        StatusMessage = $"Loaded: {scene.Name}";
    }

    // Функция RebuildItems: выполняет значимую функцию компонента.
    private void RebuildItems()
    {
        _items.Clear();
        foreach (var o in Scene.Objects)
            _items.Add(new EditorItemVm(ObjectLabel(o), EditorSelectionKind.Object, o));
        foreach (var c in Scene.Colliders)
            _items.Add(new EditorItemVm(ColliderLabel(c), EditorSelectionKind.Collider, c));
        foreach (var p in Scene.ActivitySpawns)
            _items.Add(new EditorItemVm(PointLabel(p), EditorSelectionKind.Point, p));
        SelectedItem = null;
    }

    // Функция ObjectLabel: выполняет значимую функцию компонента.
    private static string ObjectLabel(SceneObjectData o)
        => $"Object [{System.IO.Path.GetFileName(o.ModelPath)}] ({o.X:F1},{o.Y:F1},{o.Z:F1}) s={o.Scale:F1}";

    // Функция ColliderLabel: выполняет значимую функцию компонента.
    private static string ColliderLabel(ColliderData c)
        => $"Collider ({c.X:F1},{c.Z:F1}) hw={c.HalfWidth:F1} hd={c.HalfDepth:F1}";

    // Функция PointLabel: выполняет значимую функцию компонента.
    private static string PointLabel(ActivitySpawnData p)
        => $"Point {p.Id} [{p.ActivityTypeId}] ({p.X:F1},{p.Z:F1}) r={p.Radius:F1}";


    // Функция RefreshLabels: выполняет значимую функцию компонента.
    private void RefreshLabels()
    {
        foreach (var item in _items)
        {
            item.Label = item.Kind switch
            {
                EditorSelectionKind.Object => ObjectLabel((SceneObjectData)item.Data),
                EditorSelectionKind.Collider => ColliderLabel((ColliderData)item.Data),
                EditorSelectionKind.Point => PointLabel((ActivitySpawnData)item.Data),
                _ => item.Label,
            };
        }
    }


    // Функция EnsureModel: выполняет значимую функцию компонента.
    private void EnsureModel(string path)
    {
        if (string.IsNullOrEmpty(path) || _modelCache.ContainsKey(path)) return;
        try { _modelCache[path] = _renderer.AddModel(ObjLoader.Load(path)); }
        catch (Exception ex) { Debug.WriteLine($"[Editor] Model '{path}': {ex.Message}"); }
    }

    // Функция EnsureTex: выполняет значимую функцию компонента.
    private int EnsureTex(string path)
    {
        if (string.IsNullOrEmpty(path)) return 0;
        if (_texCache.TryGetValue(path, out var id)) return id;
        id = _assets.LoadTextureOrDefault(path, 200, 200, 200);
        _texCache[path] = id;
        return id;
    }


    // Функция Update: обновляет состояние за кадр.
    public void Update(float dt, InputState input)
    {

        if (input.WasPressed(Key.D1))
            Mode = Mode == EditorPlaceMode.Object ? EditorPlaceMode.None : EditorPlaceMode.Object;
        if (input.WasPressed(Key.D2))
            Mode = Mode == EditorPlaceMode.Collider ? EditorPlaceMode.None : EditorPlaceMode.Collider;
        if (input.WasPressed(Key.D3))
            Mode = Mode == EditorPlaceMode.ActivityPoint ? EditorPlaceMode.None : EditorPlaceMode.ActivityPoint;

        if (input.MouseLeftPressed && Mode != EditorPlaceMode.None)
        {
            var hit = ScreenToGround(input.MouseX, input.MouseY);
            if (hit.HasValue) PlaceAt(hit.Value.X, hit.Value.Z);
            else Debug.WriteLine("[Editor] raycast missed");
        }

        if (input.MouseRightPressed)
            UndoLast();
    }


    // Функция PlaceAt: выполняет значимую функцию компонента.
    private void PlaceAt(float x, float z)
    {
        EditorItemVm vm;

        switch (Mode)
        {
            case EditorPlaceMode.Collider:
                {
                    var c = new ColliderData { X = x, Z = z, HalfWidth = 1f, HalfDepth = 1f };
                    Scene.Colliders.Add(c);
                    vm = new EditorItemVm(ColliderLabel(c), EditorSelectionKind.Collider, c);
                    StatusMessage = $"Collider at ({x:F1},{z:F1})";
                    break;
                }
            case EditorPlaceMode.ActivityPoint:
                {
                    if (string.IsNullOrEmpty(SelectedActivityType))
                    {
                        StatusMessage = "No activity type selected";
                        return;
                    }
                    var p = new ActivitySpawnData
                    {
                        Id = $"point_{Scene.ActivitySpawns.Count + 1}",
                        ActivityTypeId = SelectedActivityType,
                        X = x,
                        Z = z,
                        Radius = 2.5f,
                    };
                    Scene.ActivitySpawns.Add(p);
                    vm = new EditorItemVm(PointLabel(p), EditorSelectionKind.Point, p);
                    StatusMessage = $"Point '{SelectedActivityType}' at ({x:F1},{z:F1})";
                    break;
                }
            case EditorPlaceMode.Object:
                {
                    const string modelPath = "Assets/Models/cashbox.obj";
                    const string texPath = "Assets/Models/cashbox.png";
                    EnsureModel(modelPath);
                    var o = new SceneObjectData
                    {
                        ModelPath = modelPath,
                        TexturePath = texPath,
                        X = x,
                        Y = 0,
                        Z = z,
                        Scale = 10f,
                        RotY = 0f,
                    };
                    Scene.Objects.Add(o);
                    vm = new EditorItemVm(ObjectLabel(o), EditorSelectionKind.Object, o);
                    StatusMessage = $"Object at ({x:F1},{z:F1})";
                    break;
                }
            default:
                return;
        }

        _items.Add(vm);
        SelectedItem = vm;
    }

    // Функция UndoLast: выполняет значимую функцию компонента.
    private void UndoLast()
    {
        object? removed = null;

        switch (Mode)
        {
            case EditorPlaceMode.Collider:
                if (Scene.Colliders.Count > 0)
                {
                    removed = Scene.Colliders[^1];
                    Scene.Colliders.RemoveAt(Scene.Colliders.Count - 1);
                }
                break;
            case EditorPlaceMode.ActivityPoint:
                if (Scene.ActivitySpawns.Count > 0)
                {
                    removed = Scene.ActivitySpawns[^1];
                    Scene.ActivitySpawns.RemoveAt(Scene.ActivitySpawns.Count - 1);
                }
                break;
            case EditorPlaceMode.Object:
                if (Scene.Objects.Count > 0)
                {
                    removed = Scene.Objects[^1];
                    Scene.Objects.RemoveAt(Scene.Objects.Count - 1);
                }
                break;
        }

        if (removed != null)
        {
            var item = _items.FirstOrDefault(i => ReferenceEquals(i.Data, removed));
            if (item != null)
            {
                _items.Remove(item);
                if (SelectedItem == item) SelectedItem = null;
            }
            StatusMessage = "Undo";
        }
    }


    // Функция DeleteSelected: выполняет значимую функцию компонента.
    public void DeleteSelected()
    {
        if (SelectedItem == null) return;
        var data = SelectedItem.Data;
        Scene.Objects.RemoveAll(o => ReferenceEquals(o, data));
        Scene.Colliders.RemoveAll(c => ReferenceEquals(c, data));
        Scene.ActivitySpawns.RemoveAll(p => ReferenceEquals(p, data));
        _items.Remove(SelectedItem);
        SelectedItem = null;
        StatusMessage = "Deleted";
    }


    // Функция SaveAsync: асинхронно сохраняет данные.
    public async Task SaveAsync()
    {
        try
        {
            await _sceneService.SaveAsync(Scene);
            StatusMessage = "Saved → " + ScenePaths.Default;
        }
        catch (Exception ex)
        {
            StatusMessage = "Save failed: " + ex.Message;
            throw;
        }
        this.RaisePropertyChanged(nameof(StatusMessage));
    }


    // Функция Render: формирует вывод кадра.
    public void Render(Renderer r)
    {
        RefreshLabels();

        r.SetCamera(EditorEye, EditorTarget);
        r.BeginFrame(0.30f, 0.35f, 0.42f);

        var cmds = new List<DrawCommand>(32 + Scene.Objects.Count
                                            + Scene.Colliders.Count
                                            + Scene.ActivitySpawns.Count);


        cmds.Add(new DrawCommand
        {
            Type = DrawCommand.CmdGround,
            TexId = _assets.Solid(120, 130, 140),
            Y = 0,
            Size = 22f,
            Aspect = 4f,
            R = 1,
            G = 1,
            B = 1,
            A = 1,
        });


        foreach (var o in Scene.Objects)
        {
            if (!_modelCache.TryGetValue(o.ModelPath, out int mid)) continue;
            int tid = EnsureTex(o.TexturePath);
            cmds.Add(new DrawCommand
            {
                Type = DrawCommand.CmdModel,
                ModelId = mid,
                TexId = tid,
                X = o.X,
                Y = o.Y,
                Z = o.Z,
                Size = o.Scale,
                Ry = o.RotY,
                R = 1,
                G = 1,
                B = 1,
                A = 1,
            });
        }


        foreach (var c in Scene.Colliders)
        {
            bool selected = ReferenceEquals(SelectedCollider, c);
            cmds.Add(new DrawCommand
            {
                Type = DrawCommand.CmdCube,
                X = c.X,
                Y = 0.5f,
                Z = c.Z,
                SizeX = c.HalfWidth * 2f,
                SizeY = 1f,
                SizeZ = c.HalfDepth * 2f,
                R = selected ? 1f : 0.85f,
                G = selected ? 0.55f : 0.25f,
                B = selected ? 0.25f : 0.25f,
                A = 0.5f,
            });
        }


        float t = (float)DateTime.Now.TimeOfDay.TotalSeconds;
        foreach (var p in Scene.ActivitySpawns)
        {
            bool selected = ReferenceEquals(SelectedPoint, p);
            float s = (selected ? 1.1f : 0.8f) + MathF.Sin(t * 2f + p.X) * 0.15f;
            cmds.Add(new DrawCommand
            {
                Type = DrawCommand.CmdCube,
                X = p.X,
                Y = 0.6f,
                Z = p.Z,
                Size = s,
                Ry = t * 30f,
                R = selected ? 0.3f : 0.2f,
                G = 0.85f,
                B = selected ? 1.0f : 0.9f,
                A = 0.9f,
            });
        }

        r.DrawBatch(cmds.ToArray(), cmds.Count);
        r.EndFrame();
    }


    // Функция ScreenToGround: выполняет значимую функцию компонента.
    private Vector3? ScreenToGround(float mx, float my)
    {
        if (_renderer.Width <= 0 || _renderer.Height <= 0) return null;

        var forward = Vector3.Normalize(EditorTarget - EditorEye);
        var right = Vector3.Normalize(Vector3.Cross(forward, Vector3.UnitY));
        var up = Vector3.Cross(right, forward);

        float ndcX = mx / _renderer.Width * 2f - 1f;
        float ndcY = 1f - my / _renderer.Height * 2f;
        float aspect = _renderer.Width / (float)_renderer.Height;
        float tanHalfFov = MathF.Tan(EditorFovDeg * (MathF.PI / 180f) * 0.5f);

        var dir = forward
                + right * (ndcX * tanHalfFov * aspect)
                + up * (ndcY * tanHalfFov);
        dir = Vector3.Normalize(dir);

        if (MathF.Abs(dir.Y) < 1e-5f) return null;
        float t = -EditorEye.Y / dir.Y;
        if (t < 0f) return null;

        var hit = EditorEye + dir * t;
        return new Vector3(hit.X, 0f, hit.Z);
    }
}
