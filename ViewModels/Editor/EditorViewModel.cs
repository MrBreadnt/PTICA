using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Input;
using OpenTK.Mathematics;
using PTICA.Core;
using PTICA.Data;
using PTICA.Gameplay;
using PTICA.Gameplay.Activities;
using PTICA.Rendering;
using ReactiveUI;

namespace PTICA.ViewModels.Editor;

public enum EditorPlaceMode { None, Object, ActivityPoint }
public enum EditorSelectionKind { Object, SpriteAsset, Point, PlayerSpawn }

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

    public EditorItemVm(string label, EditorSelectionKind kind, object data)
    {
        _label = label;
        Kind = kind;
        Data = data;
    }
}

public sealed record ActivityPointOption(string Id, string Label);
public sealed record ActivitySpriteOption(string Path, string Label);

public sealed class EditorViewModel : ReactiveObject
{
    private const float MinSpriteSize = 0.1f;
    private const float HandleHitRadiusPixels = 14f;

    private static readonly ResizeHandle[] ResizeHandles =
    {
        new(-1, -1), new(0, -1), new(1, -1),
        new(-1, 0),                 new(1, 0),
        new(-1, 1),  new(0, 1),  new(1, 1),
    };

    private readonly Renderer _renderer;
    private readonly AssetManager _assets;
    private readonly SceneService _sceneService;
    private readonly Dictionary<string, int> _textureCache = new(StringComparer.OrdinalIgnoreCase);

    private float _cameraX, _cameraZ;
    private float _lastPanMouseX, _lastPanMouseY;
    private bool _isPanning;

    private enum DragOperation
    {
        None, MoveObject, ResizeObject, MovePlayerSpawn, MoveActivityPoint, MoveAssetBox, ResizeAssetBox
    }
    private enum AssetBoxKind { Hitbox, TextureBox }
    private readonly record struct ResizeHandle(int XSide, int YSide);
    private readonly record struct AssetEditTarget(float X, float Z, float Width, float Height);
    private readonly record struct WorldRect(float Left, float Top, float Right, float Bottom)
    {
        public bool Intersects(WorldRect other) =>
            Left < other.Right && Right > other.Left &&
            Top < other.Bottom && Bottom > other.Top;
    }
    private readonly record struct EditorSprite(float Depth, int Order, DrawCommand Command);

    private DragOperation _dragOperation;
    private ResizeHandle _activeHandle;
    private AssetBoxKind _activeAssetBox;
    private SpriteAssetData? _draggedSpriteAsset;
    private float _dragStartX, _dragStartZ;
    private float _initialX, _initialZ, _initialWidth, _initialHeight;
    private float _initialBoxX, _initialBoxY, _initialBoxWidth, _initialBoxHeight;
    private WorldRect _assetTargetBounds;

    public SceneData Scene { get; private set; } = new();

    private EditorPlaceMode _mode = EditorPlaceMode.Object;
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

    private readonly ObservableCollection<ActivityPointOption> _activityPointOptions = new();
    public ReadOnlyObservableCollection<ActivityPointOption> AvailableActivityPointOptions { get; }

    private readonly ObservableCollection<ActivitySpriteOption> _activitySpriteOptions = new();
    public ReadOnlyObservableCollection<ActivitySpriteOption> AvailableActivitySpriteOptions { get; }

    private readonly ObservableCollection<string> _spritePaths = new();
    public ReadOnlyObservableCollection<string> AvailableSpritePaths { get; }

    private string _selectedSpritePath = AssetPaths.Props.Cashbox;
    public string SelectedSpritePath
    {
        get => _selectedSpritePath;
        set => this.RaiseAndSetIfChanged(ref _selectedSpritePath, value);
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
            this.RaisePropertyChanged(nameof(SelectedSpriteAsset));
            this.RaisePropertyChanged(nameof(SelectedPoint));
            this.RaisePropertyChanged(nameof(SelectedPointId));
            this.RaisePropertyChanged(nameof(SelectedPlayerSpawn));
            this.RaisePropertyChanged(nameof(HasObjectSelected));
            this.RaisePropertyChanged(nameof(HasSpriteAssetSelected));
            this.RaisePropertyChanged(nameof(HasPointSelected));
            this.RaisePropertyChanged(nameof(HasPlayerSpawnSelected));
        }
    }

    public SceneObjectData? SelectedObject => SelectedItem?.Data as SceneObjectData;
    public SpriteAssetData? SelectedSpriteAsset => SelectedItem?.Data as SpriteAssetData;
    public ActivitySpawnData? SelectedPoint => SelectedItem?.Data as ActivitySpawnData;
    public string SelectedPointId
    {
        get => SelectedPoint?.Id ?? "";
        set
        {
            var point = SelectedPoint;
            if (point == null || string.IsNullOrWhiteSpace(value) || point.Id == value)
                return;

            if (Scene.ActivitySpawns.Any(other =>
                    !ReferenceEquals(other, point) &&
                    string.Equals(other.Id, value, StringComparison.Ordinal)))
            {
                StatusMessage = $"Идентификатор точки '{value}' уже используется";
                this.RaisePropertyChanged(nameof(SelectedPointId));
                return;
            }

            string oldId = point.Id;
            point.Id = value;
            foreach (var sceneObject in Scene.Objects)
            {
                if (string.Equals(sceneObject.ActivityPointId, oldId, StringComparison.Ordinal))
                    sceneObject.ActivityPointId = value;
            }
            foreach (var linkedPoint in Scene.ActivitySpawns)
            {
                for (int i = 0; i < linkedPoint.LinkedPointIds.Count; i++)
                {
                    if (string.Equals(linkedPoint.LinkedPointIds[i], oldId, StringComparison.Ordinal))
                        linkedPoint.LinkedPointIds[i] = value;
                }
            }

            this.RaisePropertyChanged(nameof(SelectedPointId));
            RefreshActivityPointOptions();
            RefreshLabels();
        }
    }
    public PlayerSpawnData? SelectedPlayerSpawn => SelectedItem?.Data as PlayerSpawnData;
    public bool HasObjectSelected => SelectedObject != null;
    public bool HasSpriteAssetSelected => SelectedSpriteAsset != null;
    public bool HasPointSelected => SelectedPoint != null;
    public bool HasPlayerSpawnSelected => SelectedPlayerSpawn != null;

    private string _statusMessage = "";
    public string StatusMessage
    {
        get => _statusMessage;
        private set => this.RaiseAndSetIfChanged(ref _statusMessage, value);
    }

    public EditorViewModel(Renderer renderer, AssetManager assets,
        ActivityRegistry registry, SceneService sceneService)
    {
        _renderer = renderer;
        _assets = assets;
        _sceneService = sceneService;

        foreach (var id in registry.RegisteredIds)
            _activityTypes.Add(id);
        AvailableActivityTypes = new ReadOnlyObservableCollection<string>(_activityTypes);
        AvailableActivityPointOptions =
            new ReadOnlyObservableCollection<ActivityPointOption>(_activityPointOptions);
        AvailableActivitySpriteOptions =
            new ReadOnlyObservableCollection<ActivitySpriteOption>(_activitySpriteOptions);
        AvailableSpritePaths = new ReadOnlyObservableCollection<string>(_spritePaths);
        Items = new ReadOnlyObservableCollection<EditorItemVm>(_items);

        if (_activityTypes.Count > 0)
            _selectedActivityType = _activityTypes[0];
    }

    public void LoadScene(SceneData scene)
    {
        Scene = scene;
        bool repairedMissingSprite = false;
        foreach (var sceneObject in Scene.Objects)
        {
            if (!string.IsNullOrWhiteSpace(sceneObject.SpritePath))
                continue;

            sceneObject.SpritePath = AssetPaths.Props.Cashbox;
            repairedMissingSprite = true;
        }

        EnsureSpriteCatalog();
        RebuildItems();
        StatusMessage = repairedMissingSprite
            ? $"Загружено: {scene.Name}. Объектам без текстуры назначен спрайт кассы."
            : $"Loaded: {scene.Name}";
    }

    private void EnsureSpriteCatalog()
    {
        var knownPaths = Scene.SpriteAssets
            .Select(asset => asset.TexturePath)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        string spritesRoot = Path.Combine(AppContext.BaseDirectory, AssetPaths.SpritesRoot);
        if (Directory.Exists(spritesRoot))
        {
            foreach (var file in Directory.GetFiles(spritesRoot, "*.png", SearchOption.AllDirectories))
            {
                string path = Path.GetRelativePath(AppContext.BaseDirectory, file).Replace('\\', '/');
                if (knownPaths.Add(path))
                    Scene.SpriteAssets.Add(CreateDefaultSpriteAsset(path));
            }
        }

        foreach (var sceneObject in Scene.Objects)
        {
            if (knownPaths.Add(sceneObject.SpritePath))
                Scene.SpriteAssets.Add(CreateDefaultSpriteAsset(sceneObject.SpritePath));
        }

        _spritePaths.Clear();
        foreach (var asset in Scene.SpriteAssets.OrderBy(asset => asset.TexturePath))
            _spritePaths.Add(asset.TexturePath);

        if (!_spritePaths.Contains(SelectedSpritePath))
            SelectedSpritePath = _spritePaths.FirstOrDefault() ?? AssetPaths.Props.Cashbox;
        RefreshActivitySpriteOptions();
    }

    private static SpriteAssetData CreateDefaultSpriteAsset(string path)
    {
        var asset = new SpriteAssetData { TexturePath = path };
        if (path.Contains("/Characters/", StringComparison.OrdinalIgnoreCase))
        {
            asset.HitboxX = 0.2f;
            asset.HitboxY = 2f / 3f;
            asset.HitboxWidth = 0.6f;
            asset.HitboxHeight = 1f / 3f;
        }
        else
        {
            asset.HitboxX = 0.1f;
            asset.HitboxY = 0.72f;
            asset.HitboxWidth = 0.8f;
            asset.HitboxHeight = 0.28f;
        }
        return asset;
    }

    private void RebuildItems()
    {
        _items.Clear();
        foreach (var sceneObject in Scene.Objects)
            _items.Add(new EditorItemVm(ObjectLabel(sceneObject), EditorSelectionKind.Object, sceneObject));
        _items.Add(new EditorItemVm(PlayerSpawnLabel(Scene.PlayerSpawn), EditorSelectionKind.PlayerSpawn, Scene.PlayerSpawn));
        foreach (var point in Scene.ActivitySpawns)
            _items.Add(new EditorItemVm(PointLabel(point), EditorSelectionKind.Point, point));
        foreach (var asset in Scene.SpriteAssets)
            _items.Add(new EditorItemVm(SpriteAssetLabel(asset), EditorSelectionKind.SpriteAsset, asset));
        SelectedItem = null;
    }

    private static string SpriteAssetLabel(SpriteAssetData asset)
    {
        string category = asset.TexturePath.Contains("/Characters/", StringComparison.OrdinalIgnoreCase)
            ? "Текстура игрока"
            : "Texture";
        return $"{category} · {Path.GetFileName(asset.TexturePath)}";
    }

    private static string ObjectLabel(SceneObjectData sceneObject)
    {
        var name = string.IsNullOrWhiteSpace(sceneObject.Name)
            ? Path.GetFileNameWithoutExtension(sceneObject.SpritePath)
            : sceneObject.Name;
        return $"{name} · {Path.GetFileName(sceneObject.SpritePath)}";
    }

    private static string PointLabel(ActivitySpawnData point) =>
        $"Точка {point.Id} [{point.ActivityTypeId}] ({point.X:F1},{point.Z:F1})";

    private static string PlayerSpawnLabel(PlayerSpawnData spawn) =>
        $"Точка игрока ({spawn.X:F1},{spawn.Z:F1})";

    private void RefreshLabels()
    {
        RefreshActivityPointOptions();
        RefreshActivitySpriteOptions();
        foreach (var item in _items)
        {
            item.Label = item.Kind switch
            {
                EditorSelectionKind.SpriteAsset => SpriteAssetLabel((SpriteAssetData)item.Data),
                EditorSelectionKind.Object => ObjectLabel((SceneObjectData)item.Data),
                EditorSelectionKind.Point => PointLabel((ActivitySpawnData)item.Data),
                EditorSelectionKind.PlayerSpawn => PlayerSpawnLabel((PlayerSpawnData)item.Data),
                _ => item.Label,
            };
        }
    }

    private void RefreshActivityPointOptions()
    {
        var options = new[]
            {
                new ActivityPointOption("", "(none)"),
            }
            .Concat(Scene.ActivitySpawns
                .OrderBy(point => point.Id, StringComparer.Ordinal)
                .Select(point => new ActivityPointOption(
                    point.Id, $"{point.Id} [{point.ActivityTypeId}]")))
            .ToArray();

        if (_activityPointOptions.SequenceEqual(options))
            return;

        _activityPointOptions.Clear();
        foreach (var option in options)
            _activityPointOptions.Add(option);
    }

    private void RefreshActivitySpriteOptions()
    {
        var options = new[]
            {
                new ActivitySpriteOption("", "(same as base texture)"),
            }
            .Concat(_spritePaths.Select(path => new ActivitySpriteOption(path, path)))
            .ToArray();

        if (_activitySpriteOptions.SequenceEqual(options))
            return;

        _activitySpriteOptions.Clear();
        foreach (var option in options)
            _activitySpriteOptions.Add(option);
    }

    public void Update(float dt, InputState input)
    {
        _renderer.SetWorldCamera(_cameraX, _cameraZ, Renderer.DefaultWorldViewWidth);

        if (input.MouseMiddlePressed)
        {
            _isPanning = true;
            _lastPanMouseX = input.MouseX;
            _lastPanMouseY = input.MouseY;
        }

        if (_isPanning)
        {
            if (input.MouseMiddle)
            {
                float worldPerPixel = Renderer.DefaultWorldViewWidth / Math.Max(1f, _renderer.Width);
                _cameraX -= (input.MouseX - _lastPanMouseX) * worldPerPixel;
                _cameraZ -= (input.MouseY - _lastPanMouseY) * worldPerPixel;
                _lastPanMouseX = input.MouseX;
                _lastPanMouseY = input.MouseY;
                _renderer.SetWorldCamera(_cameraX, _cameraZ, Renderer.DefaultWorldViewWidth);
            }
            else
            {
                _isPanning = false;
            }
            return;
        }

        if (input.WasPressed(Key.D1))
            Mode = Mode == EditorPlaceMode.Object ? EditorPlaceMode.None : EditorPlaceMode.Object;
        if (input.WasPressed(Key.D2))
            Mode = Mode == EditorPlaceMode.ActivityPoint ? EditorPlaceMode.None : EditorPlaceMode.ActivityPoint;

        if (input.MouseLeftPressed)
            BeginPointerAction(input);

        if (_dragOperation != DragOperation.None)
        {
            if (input.MouseLeft)
                UpdateDrag(input);
            else
            {
                _dragOperation = DragOperation.None;
                _draggedSpriteAsset = null;
            }
        }

        if (input.MouseRightPressed)
            UndoLast();
    }

    private void BeginPointerAction(InputState input)
    {
        var pointer = _renderer.ScreenToWorld(input.MouseX, input.MouseY);
        if (SelectedSpriteAsset is { } selectedAsset &&
            TryStartAssetBoxDrag(selectedAsset, pointer.X, pointer.Y))
            return;

        if (SelectedObject is { } selectedObject &&
            TryFindResizeHandle(selectedObject, pointer.X, pointer.Y, out var handle))
        {
            StartObjectDrag(selectedObject, pointer.X, pointer.Y, DragOperation.ResizeObject);
            _activeHandle = handle;
            return;
        }

        var hitPoint = FindActivityPointAt(pointer.X, pointer.Y);
        if (hitPoint != null)
        {
            StartActivityPointDrag(hitPoint, pointer.X, pointer.Y);
            return;
        }

        if (SelectedPlayerSpawn != null && IsInsidePlayer(pointer.X, pointer.Y))
        {
            StartPlayerSpawnDrag(pointer.X, pointer.Y);
            return;
        }

        var hitObject = FindObjectAt(pointer.X, pointer.Y);
        if (hitObject != null)
        {
            StartObjectDrag(hitObject, pointer.X, pointer.Y, DragOperation.MoveObject);
            return;
        }

        if (IsInsidePlayer(pointer.X, pointer.Y))
        {
            SelectPlayerSpawn();
            StartPlayerSpawnDrag(pointer.X, pointer.Y);
            return;
        }

        if (Mode == EditorPlaceMode.Object)
        {
            PlaceSprite(pointer.X, pointer.Y);
        }
        else if (Mode == EditorPlaceMode.ActivityPoint)
        {
            PlaceActivityPoint(pointer.X, pointer.Y);
        }
    }

    private bool TryStartAssetBoxDrag(SpriteAssetData asset, float pointerX, float pointerZ)
    {
        foreach (var target in GetAssetEditTargets(asset))
        {
            var hitbox = GetAssetBoxRect(target, asset, AssetBoxKind.Hitbox);
            var texturebox = GetAssetBoxRect(target, asset, AssetBoxKind.TextureBox);

            if (HasArea(hitbox) && TryFindResizeHandle(hitbox, pointerX, pointerZ, out var hitboxHandle))
            {
                StartAssetBoxDrag(asset, target, AssetBoxKind.Hitbox, true,
                    hitboxHandle, pointerX, pointerZ);
                return true;
            }

            if (HasArea(texturebox) &&
                TryFindResizeHandle(texturebox, pointerX, pointerZ, out var textureboxHandle))
            {
                StartAssetBoxDrag(asset, target, AssetBoxKind.TextureBox, true,
                    textureboxHandle, pointerX, pointerZ);
                return true;
            }

            if (HasArea(hitbox) && Contains(hitbox, pointerX, pointerZ))
            {
                StartAssetBoxDrag(asset, target, AssetBoxKind.Hitbox, false,
                    default, pointerX, pointerZ);
                return true;
            }

            if (HasArea(texturebox) && Contains(texturebox, pointerX, pointerZ))
            {
                StartAssetBoxDrag(asset, target, AssetBoxKind.TextureBox, false,
                    default, pointerX, pointerZ);
                return true;
            }
        }

        return false;
    }

    private IEnumerable<AssetEditTarget> GetAssetEditTargets(SpriteAssetData asset)
    {
        if (IsPlayerSpritePath(asset.TexturePath))
            yield return new AssetEditTarget(
                Scene.PlayerSpawn.X, Scene.PlayerSpawn.Z, Player.SpriteWidth, Player.SpriteHeight);

        bool hasPlacedInstance = false;
        foreach (var sceneObject in Scene.Objects)
        {
            if (string.Equals(sceneObject.SpritePath, asset.TexturePath, StringComparison.OrdinalIgnoreCase))
            {
                hasPlacedInstance = true;
                yield return new AssetEditTarget(
                    sceneObject.X, sceneObject.Z, sceneObject.Width, sceneObject.Height);
            }
        }

        if (!hasPlacedInstance && !IsPlayerSpritePath(asset.TexturePath))
            yield return GetAssetPreviewTarget();
    }

    private static AssetEditTarget GetAssetPreviewTarget() =>
        new(Renderer.DefaultWorldViewWidth * 0.36f, 0f, 2.5f, 2.5f);

    private void StartAssetBoxDrag(SpriteAssetData asset, AssetEditTarget target,
        AssetBoxKind boxKind, bool resize, ResizeHandle handle, float pointerX, float pointerZ)
    {
        _draggedSpriteAsset = asset;
        _activeAssetBox = boxKind;
        _activeHandle = handle;
        _dragOperation = resize ? DragOperation.ResizeAssetBox : DragOperation.MoveAssetBox;
        _dragStartX = pointerX;
        _dragStartZ = pointerZ;
        _assetTargetBounds = new WorldRect(
            target.X - target.Width * 0.5f,
            target.Z - target.Height,
            target.X + target.Width * 0.5f,
            target.Z);
        (_initialBoxX, _initialBoxY, _initialBoxWidth, _initialBoxHeight) =
            GetAssetBox(asset, boxKind);
    }

    private void StartObjectDrag(SceneObjectData sceneObject, float pointerX, float pointerZ, DragOperation operation)
    {
        SelectedItem = _items.FirstOrDefault(item => ReferenceEquals(item.Data, sceneObject));
        _dragOperation = operation;
        _dragStartX = pointerX;
        _dragStartZ = pointerZ;
        _initialX = sceneObject.X;
        _initialZ = sceneObject.Z;
        _initialWidth = sceneObject.Width;
        _initialHeight = sceneObject.Height;
    }

    private void StartPlayerSpawnDrag(float pointerX, float pointerZ)
    {
        SelectPlayerSpawn();
        _dragOperation = DragOperation.MovePlayerSpawn;
        _dragStartX = pointerX;
        _dragStartZ = pointerZ;
        _initialX = Scene.PlayerSpawn.X;
        _initialZ = Scene.PlayerSpawn.Z;
    }

    private void StartActivityPointDrag(ActivitySpawnData point, float pointerX, float pointerZ)
    {
        SelectedItem = _items.First(item => ReferenceEquals(item.Data, point));
        _dragOperation = DragOperation.MoveActivityPoint;
        _dragStartX = pointerX;
        _dragStartZ = pointerZ;
        _initialX = point.X;
        _initialZ = point.Z;
    }

    private void SelectPlayerSpawn() =>
        SelectedItem = _items.First(item => item.Kind == EditorSelectionKind.PlayerSpawn);

    private void UpdateDrag(InputState input)
    {
        var pointer = _renderer.ScreenToWorld(input.MouseX, input.MouseY);
        switch (_dragOperation)
        {
            case DragOperation.MoveObject when SelectedObject is { } sceneObject:
                sceneObject.X = _initialX + pointer.X - _dragStartX;
                sceneObject.Z = _initialZ + pointer.Y - _dragStartZ;
                break;
            case DragOperation.ResizeObject when SelectedObject is { } resizable:
                ResizeObject(resizable, pointer.X, pointer.Y,
                    input.IsDown(Key.LeftCtrl) || input.IsDown(Key.RightCtrl));
                break;
            case DragOperation.MovePlayerSpawn:
                Scene.PlayerSpawn.X = _initialX + pointer.X - _dragStartX;
                Scene.PlayerSpawn.Z = _initialZ + pointer.Y - _dragStartZ;
                break;
            case DragOperation.MoveActivityPoint when SelectedPoint is { } point:
                point.X = _initialX + pointer.X - _dragStartX;
                point.Z = _initialZ + pointer.Y - _dragStartZ;
                break;
            case DragOperation.MoveAssetBox:
            case DragOperation.ResizeAssetBox:
                if (_draggedSpriteAsset is { } asset)
                    UpdateAssetBox(asset, pointer.X, pointer.Y);
                break;
        }
    }

    private void UpdateAssetBox(SpriteAssetData asset, float pointerX, float pointerZ)
    {
        float targetWidth = _assetTargetBounds.Right - _assetTargetBounds.Left;
        float targetHeight = _assetTargetBounds.Bottom - _assetTargetBounds.Top;
        if (targetWidth <= 0f || targetHeight <= 0f)
            return;

        if (_dragOperation == DragOperation.MoveAssetBox)
        {
            SetAssetBox(asset, _activeAssetBox,
                Math.Clamp(_initialBoxX + (pointerX - _dragStartX) / targetWidth,
                    0f, 1f - _initialBoxWidth),
                Math.Clamp(_initialBoxY + (pointerZ - _dragStartZ) / targetHeight,
                    0f, 1f - _initialBoxHeight),
                _initialBoxWidth, _initialBoxHeight);
            return;
        }

        float left = _initialBoxX;
        float top = _initialBoxY;
        float right = left + _initialBoxWidth;
        float bottom = top + _initialBoxHeight;
        float normalizedX = Math.Clamp((pointerX - _assetTargetBounds.Left) / targetWidth, 0f, 1f);
        float normalizedY = Math.Clamp((pointerZ - _assetTargetBounds.Top) / targetHeight, 0f, 1f);

        if (_activeHandle.XSide < 0)
            left = Math.Clamp(normalizedX, 0f, MathF.Max(0f, right - 0.01f));
        else if (_activeHandle.XSide > 0)
            right = Math.Clamp(normalizedX, MathF.Min(1f, left + 0.01f), 1f);

        if (_activeHandle.YSide < 0)
            top = Math.Clamp(normalizedY, 0f, MathF.Max(0f, bottom - 0.01f));
        else if (_activeHandle.YSide > 0)
            bottom = Math.Clamp(normalizedY, MathF.Min(1f, top + 0.01f), 1f);

        SetAssetBox(asset, _activeAssetBox, left, top, right - left, bottom - top);
    }

    private static void SetAssetBox(SpriteAssetData asset, AssetBoxKind boxKind,
        float x, float y, float width, float height)
    {
        if (boxKind == AssetBoxKind.Hitbox)
        {
            asset.HitboxX = x;
            asset.HitboxY = y;
            asset.HitboxWidth = width;
            asset.HitboxHeight = height;
        }
        else
        {
            asset.TextureBoxX = x;
            asset.TextureBoxY = y;
            asset.TextureBoxWidth = width;
            asset.TextureBoxHeight = height;
        }
    }

    private SceneObjectData? FindObjectAt(float x, float z) =>
        Scene.Objects
            .Select((sceneObject, index) => (sceneObject, index))
            .OrderByDescending(entry => entry.sceneObject.Z)
            .ThenByDescending(entry => entry.index)
            .Select(entry => entry.sceneObject)
            .FirstOrDefault(sceneObject => Contains(GetBounds(sceneObject), x, z));

    private ActivitySpawnData? FindActivityPointAt(float x, float z)
    {
        float pickRadius = Renderer.DefaultWorldViewWidth * HandleHitRadiusPixels /
            Math.Max(1f, _renderer.Width);
        float pickRadiusSquared = pickRadius * pickRadius;
        return Scene.ActivitySpawns
            .AsEnumerable()
            .Reverse()
            .FirstOrDefault(point =>
            {
                float dx = point.X - x;
                float dz = point.Z - z;
                return dx * dx + dz * dz <= pickRadiusSquared;
            });
    }

    private bool IsInsidePlayer(float x, float z)
    {
        var spawn = Scene.PlayerSpawn;
        return Contains(new WorldRect(
            spawn.X - Player.SpriteWidth * 0.5f,
            spawn.Z - Player.SpriteHeight,
            spawn.X + Player.SpriteWidth * 0.5f,
            spawn.Z), x, z);
    }

    private bool TryFindResizeHandle(SceneObjectData sceneObject, float x, float z, out ResizeHandle handle)
        => TryFindResizeHandle(GetBounds(sceneObject), x, z, out handle);

    private bool TryFindResizeHandle(WorldRect bounds, float x, float z, out ResizeHandle handle)
    {
        float tolerance = Renderer.DefaultWorldViewWidth * HandleHitRadiusPixels / Math.Max(1f, _renderer.Width);
        float nearestDistance = tolerance * tolerance;
        bool found = false;
        handle = default;

        foreach (var candidate in ResizeHandles)
        {
            var location = GetHandleLocation(bounds, candidate);
            float dx = location.X - x;
            float dz = location.Y - z;
            float distance = dx * dx + dz * dz;
            if (distance <= nearestDistance)
            {
                nearestDistance = distance;
                handle = candidate;
                found = true;
            }
        }
        return found;
    }

    private void ResizeObject(SceneObjectData sceneObject, float pointerX, float pointerZ, bool keepRatio)
    {
        float left = _initialX - _initialWidth * 0.5f;
        float right = _initialX + _initialWidth * 0.5f;
        float top = _initialZ - _initialHeight;
        float bottom = _initialZ;
        float newLeft = left, newRight = right, newTop = top, newBottom = bottom;
        float width = _initialWidth, height = _initialHeight;
        int xSide = _activeHandle.XSide, ySide = _activeHandle.YSide;

        if (xSide != 0 && ySide != 0)
        {
            float fixedX = xSide < 0 ? right : left;
            float fixedZ = ySide < 0 ? bottom : top;
            width = MathF.Max(MinSpriteSize, MathF.Abs(pointerX - fixedX));
            height = MathF.Max(MinSpriteSize, MathF.Abs(pointerZ - fixedZ));
            if (keepRatio)
            {
                float scale = MathF.Max(width / _initialWidth, height / _initialHeight);
                width = _initialWidth * scale;
                height = _initialHeight * scale;
            }
            newLeft = xSide < 0 ? fixedX - width : fixedX;
            newRight = xSide < 0 ? fixedX : fixedX + width;
            newTop = ySide < 0 ? fixedZ - height : fixedZ;
            newBottom = ySide < 0 ? fixedZ : fixedZ + height;
        }
        else if (xSide != 0)
        {
            float fixedX = xSide < 0 ? right : left;
            width = MathF.Max(MinSpriteSize, MathF.Abs(pointerX - fixedX));
            if (keepRatio)
                height = _initialHeight * (width / _initialWidth);
            float centerZ = (top + bottom) * 0.5f;
            newLeft = xSide < 0 ? fixedX - width : fixedX;
            newRight = xSide < 0 ? fixedX : fixedX + width;
            newTop = centerZ - height * 0.5f;
            newBottom = centerZ + height * 0.5f;
        }
        else
        {
            float fixedZ = ySide < 0 ? bottom : top;
            height = MathF.Max(MinSpriteSize, MathF.Abs(pointerZ - fixedZ));
            if (keepRatio)
                width = _initialWidth * (height / _initialHeight);
            float centerX = (left + right) * 0.5f;
            newLeft = centerX - width * 0.5f;
            newRight = centerX + width * 0.5f;
            newTop = ySide < 0 ? fixedZ - height : fixedZ;
            newBottom = ySide < 0 ? fixedZ : fixedZ + height;
        }

        sceneObject.Width = newRight - newLeft;
        sceneObject.Height = newBottom - newTop;
        sceneObject.X = (newLeft + newRight) * 0.5f;
        sceneObject.Z = newBottom;
    }

    private void PlaceSprite(float x, float z)
    {
        if (string.IsNullOrWhiteSpace(SelectedSpritePath))
        {
            StatusMessage = "Сначала выберите спрайт";
            return;
        }

        var sceneObject = new SceneObjectData
        {
            Name = $"Спрайт {Scene.Objects.Count + 1}",
            SpritePath = SelectedSpritePath,
            X = x,
            Z = z,
            Width = 3f,
            Height = 3f,
        };
        Scene.Objects.Add(sceneObject);
        var item = new EditorItemVm(ObjectLabel(sceneObject), EditorSelectionKind.Object, sceneObject);
        _items.Add(item);
        SelectedItem = item;
        StatusMessage = $"Добавлен объект: {sceneObject.Name}";
    }

    private void PlaceActivityPoint(float x, float z)
    {
        if (string.IsNullOrEmpty(SelectedActivityType))
        {
            StatusMessage = "Не выбран тип активности";
            return;
        }

        var point = new ActivitySpawnData
        {
            Id = $"point_{Scene.ActivitySpawns.Count + 1}",
            ActivityTypeId = SelectedActivityType,
            X = x,
            Z = z,
            Radius = 2.5f,
        };
        Scene.ActivitySpawns.Add(point);
        var item = new EditorItemVm(PointLabel(point), EditorSelectionKind.Point, point);
        _items.Add(item);
        SelectedItem = item;
        StatusMessage = $"Placed {point.Id}";
    }

    private void UndoLast()
    {
        object? removed = null;
        switch (Mode)
        {
            case EditorPlaceMode.Object when Scene.Objects.Count > 0:
                removed = Scene.Objects[^1];
                Scene.Objects.RemoveAt(Scene.Objects.Count - 1);
                break;
            case EditorPlaceMode.ActivityPoint when Scene.ActivitySpawns.Count > 0:
                removed = Scene.ActivitySpawns[^1];
                Scene.ActivitySpawns.RemoveAt(Scene.ActivitySpawns.Count - 1);
                break;
        }
        RemoveItem(removed);
    }

    public void DeleteSelected()
    {
        if (SelectedItem == null)
            return;

        var data = SelectedItem.Data;
        if (data is SpriteAssetData spriteAsset)
        {
            if (Scene.Objects.Any(sceneObject =>
                    string.Equals(sceneObject.SpritePath, spriteAsset.TexturePath, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(sceneObject.ActivitySpritePath, spriteAsset.TexturePath, StringComparison.OrdinalIgnoreCase)))
            {
                StatusMessage = "Remove placed sprites and activity texture links before deleting this asset entry";
                return;
            }
            Scene.SpriteAssets.Remove(spriteAsset);
            _spritePaths.Remove(spriteAsset.TexturePath);
        }
        else if (data is SceneObjectData sceneObject)
        {
            Scene.Objects.Remove(sceneObject);
        }
        else if (data is ActivitySpawnData point)
        {
            foreach (var linkedObject in Scene.Objects)
            {
                if (string.Equals(linkedObject.ActivityPointId, point.Id, StringComparison.Ordinal))
                    linkedObject.ActivityPointId = "";
            }
            foreach (var linkedPoint in Scene.ActivitySpawns)
                linkedPoint.LinkedPointIds.RemoveAll(id =>
                    string.Equals(id, point.Id, StringComparison.Ordinal));
            Scene.ActivitySpawns.Remove(point);
        }
        else if (data is PlayerSpawnData)
        {
            StatusMessage = "Точку появления игрока нельзя удалить";
            return;
        }

        RemoveItem(data);
    }

    private void RemoveItem(object? data)
    {
        if (data == null)
            return;
        var item = _items.FirstOrDefault(entry => ReferenceEquals(entry.Data, data));
        if (item != null)
        {
            _items.Remove(item);
            if (SelectedItem == item)
                SelectedItem = null;
            StatusMessage = "Removed";
        }
    }

    public async Task SaveAsync()
    {
        try
        {
            await _sceneService.SaveAsync(Scene);
            StatusMessage = "Сохранено → " + ScenePaths.Default;
        }
        catch (Exception ex)
        {
            StatusMessage = "Ошибка сохранения: " + ex.Message;
            throw;
        }
    }

    public void Render()
    {
        RefreshLabels();
        _renderer.BeginFrame(0.18f, 0.20f, 0.24f);

        var commands = new List<DrawCommand>(1 + Scene.Objects.Count * 5 + Scene.ActivitySpawns.Count);
        commands.Add(new DrawCommand
        {
            Type = DrawCommand.CmdRect,
            TexId = _assets.Solid(120, 130, 140),
            X = -22f,
            Y = -22f,
            Width = 44f,
            Height = 44f,
            R = 1f, G = 1f, B = 1f, A = 1f,
        });

        var sprites = new List<EditorSprite>(Scene.Objects.Count * 2 + 2);
        for (int index = 0; index < Scene.Objects.Count; index++)
        {
            var sceneObject = Scene.Objects[index];
            var asset = FindSpriteAsset(sceneObject.SpritePath);
            bool fade = IsPlayerBehind(sceneObject, asset);
            int order = index * 2;
            sprites.Add(new EditorSprite(
                sceneObject.Z, order, CreateSpriteCommand(
                    EnsureTexture(sceneObject.SpritePath), sceneObject.X, sceneObject.Z,
                    sceneObject.Width, sceneObject.Height, fade ? 0.45f : 1f)));

            if (fade)
            {
                var hitbox = NormalizedWorldRect(
                    sceneObject.X, sceneObject.Z, sceneObject.Width, sceneObject.Height,
                    asset.HitboxX, asset.HitboxY, asset.HitboxWidth, asset.HitboxHeight);
                sprites.Add(new EditorSprite(sceneObject.Z, order + 1, new DrawCommand
                {
                    Type = DrawCommand.CmdRect,
                    X = hitbox.Left,
                    Y = hitbox.Top,
                    Width = hitbox.Right - hitbox.Left,
                    Height = hitbox.Bottom - hitbox.Top,
                    R = 0.5f, G = 0.5f, B = 0.5f, A = 0.3f,
                }));
            }
        }
        sprites.Add(new EditorSprite(
            Scene.PlayerSpawn.Z, Scene.Objects.Count * 2,
            CreateSpriteCommand(EnsureTexture(PlayerPreviewTexturePath),
                Scene.PlayerSpawn.X, Scene.PlayerSpawn.Z, Player.SpriteWidth, Player.SpriteHeight)));
        if (SelectedSpriteAsset is { } previewAsset && ShouldShowAssetPreview(previewAsset))
        {
            var preview = GetAssetPreviewTarget();
            sprites.Add(new EditorSprite(
                preview.Z, Scene.Objects.Count * 2 + 1,
                CreateSpriteCommand(EnsureTexture(previewAsset.TexturePath),
                    preview.X, preview.Z, preview.Width, preview.Height)));
        }
        commands.AddRange(sprites.OrderBy(sprite => sprite.Depth).ThenBy(sprite => sprite.Order)
            .Select(sprite => sprite.Command));

        foreach (var point in Scene.ActivitySpawns.Where(point => !ReferenceEquals(point, SelectedPoint)))
            AddActivityPoint(commands, point, false, _renderer);
        if (SelectedPoint is { } selectedPoint)
            AddActivityPoint(commands, selectedPoint, true, _renderer);

        foreach (var sceneObject in Scene.Objects)
        {
            bool selectedAsset = SelectedSpriteAsset is { } selectedSpriteAsset &&
                string.Equals(selectedSpriteAsset.TexturePath, sceneObject.SpritePath, StringComparison.OrdinalIgnoreCase);
            if (ReferenceEquals(sceneObject, SelectedObject) || selectedAsset)
            {
                var asset = FindSpriteAsset(sceneObject.SpritePath);
                AddAssetBoxes(commands, sceneObject.X, sceneObject.Z, sceneObject.Width, sceneObject.Height, asset);
                if (selectedAsset)
                    AddAssetBoxHandles(commands,
                        new AssetEditTarget(sceneObject.X, sceneObject.Z, sceneObject.Width, sceneObject.Height),
                        asset, _renderer);
            }

            if (ReferenceEquals(sceneObject, SelectedObject))
                AddResizeHandles(commands, sceneObject, _renderer);
        }

        if (HasPlayerSpawnSelected || IsPlayerSpriteSelected())
            AddPlayerPreviewBoxes(commands, _renderer, IsPlayerSpriteSelected());
        if (SelectedSpriteAsset is { } previewAssetToEdit && ShouldShowAssetPreview(previewAssetToEdit))
        {
            var preview = GetAssetPreviewTarget();
            AddAssetBoxes(commands, preview.X, preview.Z, preview.Width, preview.Height, previewAssetToEdit);
            AddAssetBoxHandles(commands, preview, previewAssetToEdit, _renderer);
        }

        _renderer.DrawBatch(commands.ToArray(), commands.Count);
        _renderer.EndFrame();
    }

    private static void AddActivityPoint(
        List<DrawCommand> commands, ActivitySpawnData point, bool selected, Renderer renderer)
    {
        float radius = MathF.Max(0f, point.Radius);
        var color = selected
            ? new Vector4(1f, 0.78f, 0.12f, 0.95f)
            : new Vector4(0.2f, 0.95f, 0.75f, 0.65f);
        AddCircleOutline(commands, point.X, point.Z, radius, renderer, color, selected);

        float pickRadius = Renderer.DefaultWorldViewWidth * HandleHitRadiusPixels /
            Math.Max(1f, renderer.Width);
        float markerRadius = MathF.Max(0.18f, pickRadius);
        if (selected)
            markerRadius *= 1.25f;
        var marker = new WorldRect(
            point.X - markerRadius, point.Z - markerRadius,
            point.X + markerRadius, point.Z + markerRadius);
        AddFilledBox(commands, marker.Left, marker.Top,
            marker.Right - marker.Left, marker.Bottom - marker.Top,
            selected ? new Vector4(1f, 0.9f, 0.35f, 1f) : new Vector4(0.2f, 0.95f, 0.75f, 1f));
        AddOutline(commands, marker, new Vector4(0.08f, 0.12f, 0.18f, 1f));
    }

    private static void AddCircleOutline(
        List<DrawCommand> commands, float centerX, float centerZ, float radius,
        Renderer renderer, Vector4 color, bool selected)
    {
        if (radius <= 0f)
            return;

        float worldPerPixel = Renderer.DefaultWorldViewWidth / Math.Max(1f, renderer.Width);
        float circumferencePixels = MathF.Tau * radius / worldPerPixel;
        int segments = Math.Clamp((int)MathF.Ceiling(circumferencePixels / 6f), 32, 256);
        float markerSize = MathF.Max(
            worldPerPixel * 3f,
            2f * radius * MathF.Sin(MathF.PI / segments) * (selected ? 1.45f : 1.2f));

        for (int i = 0; i < segments; i++)
        {
            float angle = MathF.Tau * i / segments;
            float x = centerX + MathF.Cos(angle) * radius;
            float z = centerZ + MathF.Sin(angle) * radius;
            AddFilledBox(commands, x - markerSize * 0.5f, z - markerSize * 0.5f,
                markerSize, markerSize, color);
        }
    }

    private static DrawCommand CreateSpriteCommand(int textureId, float x, float z,
        float width, float height, float alpha = 1f) =>
        new()
        {
            Type = DrawCommand.CmdSprite,
            TexId = textureId,
            X = x,
            Y = z,
            Width = width,
            Height = height,
            UvScaleX = 1f,
            UvScaleY = 1f,
            R = 1f, G = 1f, B = 1f, A = alpha,
        };

    private bool IsPlayerBehind(SceneObjectData sceneObject, SpriteAssetData objectAsset)
    {
        if (!sceneObject.FadeWhenPlayerBehind || Scene.PlayerSpawn.Z >= sceneObject.Z)
            return false;

        var playerAsset = FindSpriteAsset(PlayerPreviewTexturePath);
        var playerTextureBox = NormalizedWorldRect(
            Scene.PlayerSpawn.X, Scene.PlayerSpawn.Z, Player.SpriteWidth, Player.SpriteHeight,
            playerAsset.TextureBoxX, playerAsset.TextureBoxY, playerAsset.TextureBoxWidth, playerAsset.TextureBoxHeight);
        var objectTextureBox = NormalizedWorldRect(
            sceneObject.X, sceneObject.Z, sceneObject.Width, sceneObject.Height,
            objectAsset.TextureBoxX, objectAsset.TextureBoxY, objectAsset.TextureBoxWidth, objectAsset.TextureBoxHeight);
        if (!playerTextureBox.Intersects(objectTextureBox))
            return false;

        var playerHitbox = NormalizedWorldRect(
            Scene.PlayerSpawn.X, Scene.PlayerSpawn.Z, Player.SpriteWidth, Player.SpriteHeight,
            playerAsset.HitboxX, playerAsset.HitboxY, playerAsset.HitboxWidth, playerAsset.HitboxHeight);
        var objectHitbox = NormalizedWorldRect(
            sceneObject.X, sceneObject.Z, sceneObject.Width, sceneObject.Height,
            objectAsset.HitboxX, objectAsset.HitboxY, objectAsset.HitboxWidth, objectAsset.HitboxHeight);
        return !playerHitbox.Intersects(objectHitbox);
    }

    private bool IsPlayerSpriteSelected()
    {
        return SelectedSpriteAsset != null && IsPlayerSpritePath(SelectedSpriteAsset.TexturePath);
    }

    private bool ShouldShowAssetPreview(SpriteAssetData asset) =>
        !IsPlayerSpritePath(asset.TexturePath) &&
        !Scene.Objects.Any(sceneObject =>
            string.Equals(sceneObject.SpritePath, asset.TexturePath, StringComparison.OrdinalIgnoreCase));

    private static bool IsPlayerSpritePath(string texturePath)
    {
        int separator = AssetPaths.Player.Idle0.LastIndexOf('/');
        string playerSpriteFolder = AssetPaths.Player.Idle0[..(separator + 1)];
        return texturePath.StartsWith(playerSpriteFolder, StringComparison.OrdinalIgnoreCase);
    }

    private string PlayerPreviewTexturePath =>
        IsPlayerSpriteSelected() ? SelectedSpriteAsset!.TexturePath : AssetPaths.Player.Idle0;

    private void AddPlayerPreviewBoxes(List<DrawCommand> commands, Renderer renderer, bool editable)
    {
        var playerAsset = FindSpriteAsset(PlayerPreviewTexturePath);
        var target = new AssetEditTarget(
            Scene.PlayerSpawn.X, Scene.PlayerSpawn.Z, Player.SpriteWidth, Player.SpriteHeight);
        AddAssetBoxes(commands, target.X, target.Z, target.Width, target.Height, playerAsset);
        if (editable)
            AddAssetBoxHandles(commands, target, playerAsset, renderer);
    }

    private SpriteAssetData FindSpriteAsset(string path) =>
        Scene.SpriteAssets.FirstOrDefault(asset =>
            string.Equals(asset.TexturePath, path, StringComparison.OrdinalIgnoreCase))
        ?? new SpriteAssetData { TexturePath = path };

    private static void AddAssetBoxes(List<DrawCommand> commands,
        float x, float z, float width, float height, SpriteAssetData asset)
    {
        var textureRect = NormalizedWorldRect(x, z, width, height,
            asset.TextureBoxX, asset.TextureBoxY, asset.TextureBoxWidth, asset.TextureBoxHeight);
        var hitRect = NormalizedWorldRect(x, z, width, height,
            asset.HitboxX, asset.HitboxY, asset.HitboxWidth, asset.HitboxHeight);
        AddOutline(commands, textureRect, new Vector4(0.2f, 0.65f, 1f, 0.95f));
        AddFilledBox(commands, hitRect.Left, hitRect.Top,
            hitRect.Right - hitRect.Left, hitRect.Bottom - hitRect.Top,
            new Vector4(1f, 0.2f, 0.15f, 0.5f));
    }

    private static (float X, float Y, float Width, float Height) GetAssetBox(
        SpriteAssetData asset, AssetBoxKind boxKind)
    {
        float x = boxKind == AssetBoxKind.Hitbox ? asset.HitboxX : asset.TextureBoxX;
        float y = boxKind == AssetBoxKind.Hitbox ? asset.HitboxY : asset.TextureBoxY;
        float width = boxKind == AssetBoxKind.Hitbox ? asset.HitboxWidth : asset.TextureBoxWidth;
        float height = boxKind == AssetBoxKind.Hitbox ? asset.HitboxHeight : asset.TextureBoxHeight;
        x = Math.Clamp(x, 0f, 1f);
        y = Math.Clamp(y, 0f, 1f);
        return (x, y, Math.Clamp(width, 0f, 1f - x), Math.Clamp(height, 0f, 1f - y));
    }

    private static WorldRect GetAssetBoxRect(
        AssetEditTarget target, SpriteAssetData asset, AssetBoxKind boxKind)
    {
        var box = GetAssetBox(asset, boxKind);
        return NormalizedWorldRect(target.X, target.Z, target.Width, target.Height,
            box.X, box.Y, box.Width, box.Height);
    }

    private static bool HasArea(WorldRect rect) =>
        rect.Right > rect.Left && rect.Bottom > rect.Top;

    private static void AddAssetBoxHandles(
        List<DrawCommand> commands, AssetEditTarget target, SpriteAssetData asset, Renderer renderer)
    {
        var texturebox = GetAssetBoxRect(target, asset, AssetBoxKind.TextureBox);
        if (HasArea(texturebox))
            AddResizeHandles(commands, texturebox, renderer, new Vector4(0.2f, 0.65f, 1f, 1f));

        var hitbox = GetAssetBoxRect(target, asset, AssetBoxKind.Hitbox);
        if (HasArea(hitbox))
            AddResizeHandles(commands, hitbox, renderer, new Vector4(1f, 0.2f, 0.15f, 1f));
    }

    private static WorldRect NormalizedWorldRect(float x, float z, float width, float height,
        float boxX, float boxY, float boxWidth, float boxHeight)
    {
        boxX = Math.Clamp(boxX, 0f, 1f);
        boxY = Math.Clamp(boxY, 0f, 1f);
        boxWidth = Math.Clamp(boxWidth, 0f, 1f - boxX);
        boxHeight = Math.Clamp(boxHeight, 0f, 1f - boxY);
        float left = x - width * 0.5f + width * boxX;
        float top = z - height + height * boxY;
        return new WorldRect(left, top, left + width * boxWidth, top + height * boxHeight);
    }

    private static WorldRect GetBounds(SceneObjectData sceneObject) =>
        new(sceneObject.X - sceneObject.Width * 0.5f,
            sceneObject.Z - sceneObject.Height,
            sceneObject.X + sceneObject.Width * 0.5f,
            sceneObject.Z);

    private static bool Contains(WorldRect rect, float x, float z) =>
        x >= rect.Left && x <= rect.Right && z >= rect.Top && z <= rect.Bottom;

    private static Vector2 GetHandleLocation(WorldRect bounds, ResizeHandle handle) =>
        new(handle.XSide < 0 ? bounds.Left : handle.XSide > 0 ? bounds.Right : (bounds.Left + bounds.Right) * 0.5f,
            handle.YSide < 0 ? bounds.Top : handle.YSide > 0 ? bounds.Bottom : (bounds.Top + bounds.Bottom) * 0.5f);

    private static void AddResizeHandles(List<DrawCommand> commands, SceneObjectData sceneObject, Renderer renderer)
    {
        var bounds = GetBounds(sceneObject);
        AddResizeHandles(commands, bounds, renderer);
    }

    private static void AddResizeHandles(List<DrawCommand> commands, WorldRect bounds, Renderer renderer)
        => AddResizeHandles(commands, bounds, renderer, new Vector4(1f, 1f, 1f, 1f));

    private static void AddResizeHandles(
        List<DrawCommand> commands, WorldRect bounds, Renderer renderer, Vector4 color)
    {
        float size = MathF.Max(0.08f,
            Renderer.DefaultWorldViewWidth * 12f / Math.Max(1f, renderer.Width));
        foreach (var handle in ResizeHandles)
        {
            var position = GetHandleLocation(bounds, handle);
            AddFilledBox(commands, position.X - size * 0.5f, position.Y - size * 0.5f,
                size, size, color);
            AddOutline(commands, new WorldRect(
                position.X - size * 0.5f, position.Y - size * 0.5f,
                position.X + size * 0.5f, position.Y + size * 0.5f),
                new Vector4(0.08f, 0.12f, 0.18f, 1f));
        }
    }

    private static void AddOutline(List<DrawCommand> commands, WorldRect rect, Vector4 color)
    {
        float thickness = 0.035f;
        float width = rect.Right - rect.Left;
        float height = rect.Bottom - rect.Top;
        if (width <= 0f || height <= 0f)
            return;
        AddFilledBox(commands, rect.Left, rect.Top, width, thickness, color);
        AddFilledBox(commands, rect.Left, rect.Bottom - thickness, width, thickness, color);
        AddFilledBox(commands, rect.Left, rect.Top, thickness, height, color);
        AddFilledBox(commands, rect.Right - thickness, rect.Top, thickness, height, color);
    }

    private static void AddFilledBox(List<DrawCommand> commands,
        float x, float y, float width, float height, Vector4 color)
    {
        commands.Add(new DrawCommand
        {
            Type = DrawCommand.CmdRect,
            X = x, Y = y, Width = width, Height = height,
            R = color.X, G = color.Y, B = color.Z, A = color.W,
        });
    }

    private int EnsureTexture(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            StatusMessage = "An object has no texture path; using the cashbox sprite.";
            path = AssetPaths.Props.Cashbox;
        }

        if (_textureCache.TryGetValue(path, out var textureId))
            return textureId;
        textureId = _assets.LoadTextureOrDefault(path, 200, 200, 200);
        _textureCache[path] = textureId;
        return textureId;
    }
}
