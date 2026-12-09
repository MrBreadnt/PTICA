using System.Diagnostics;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using OpenTK.Wpf;
using PTICA.Rendering;
using PTICA.ViewModels;

namespace PTICA.Views;

// Класс WorldView: WPF-хост OpenGL-контроля.
public partial class WorldView : UserControl
{
    private readonly Renderer _renderer = new();
    private readonly AssetManager _assets = new();
    private readonly Stopwatch _clock = new();

    private MainViewModel? _vm;
    private bool _glInitialized;
    private bool _disposed;

    public Renderer Renderer => _renderer;
    public AssetManager Assets => _assets;

    // Функция WorldView: выполняет значимую функцию компонента.
    public WorldView()
    {
        InitializeComponent();

        var settings = new GLWpfControlSettings { MajorVersion = 3, MinorVersion = 3 };
        GlControl.Start(settings);

        CompositionTarget.Rendering += OnCompositionRendering;
        Loaded += (_, _) => TakeKeyboardFocus();
        KeyDown += OnKeyDown;
        KeyUp += OnKeyUp;
        MouseMove += OnMouseMove;
        MouseLeftButtonDown += (_, _) => { _vm?.Input.MouseMove(GetMousePhysical().x, GetMousePhysical().y); _vm?.Input.MouseDown(true); TakeKeyboardFocus(); };
        MouseLeftButtonUp += (_, _) => _vm?.Input.MouseUp(true);
        MouseRightButtonDown += (_, _) => { _vm?.Input.MouseMove(GetMousePhysical().x, GetMousePhysical().y); _vm?.Input.MouseDown(false); };
        MouseRightButtonUp += (_, _) => _vm?.Input.MouseUp(false);
    }

    // Функция BindViewModel: подключает ViewModel.
    public void BindViewModel(MainViewModel vm) => _vm = vm;

    // Функция OnCompositionRendering: выполняет значимую функцию компонента.
    private void OnCompositionRendering(object? sender, EventArgs e) => GlControl.InvalidateVisual();

    // Функция TakeKeyboardFocus: переводит фокус ввода.
    public void TakeKeyboardFocus() { Focus(); GlControl.Focus(); }

    // Функция Shutdown: освобождает ресурсы.
    public void Shutdown()
    {
        if (_disposed) return;
        _disposed = true;
        CompositionTarget.Rendering -= OnCompositionRendering;
        _renderer.Shutdown();
        _assets.Dispose();
    }

    private (float x, float y) GetMousePhysical()
    {
        var p = Mouse.GetPosition(GlControl);
        var dpi = VisualTreeHelper.GetDpi(GlControl);
        return ((float)(p.X * dpi.DpiScaleX), (float)(p.Y * dpi.DpiScaleY));
    }

    // Функция OnKeyDown: выполняет значимую функцию компонента.
    private void OnKeyDown(object sender, KeyEventArgs e) => _vm?.Input.KeyDown(e.Key);
    // Функция OnKeyUp: выполняет значимую функцию компонента.
    private void OnKeyUp(object sender, KeyEventArgs e) => _vm?.Input.KeyUp(e.Key);
    // Функция OnMouseMove: выполняет значимую функцию компонента.
    private void OnMouseMove(object sender, MouseEventArgs e) =>
        _vm?.Input.MouseMove(GetMousePhysical().x, GetMousePhysical().y);

    // Функция GlControl_OnRender: выполняет значимую функцию компонента.
    private void GlControl_OnRender(TimeSpan delta)
    {
        var vm = _vm;
        if (vm == null) return;

        var dpi = VisualTreeHelper.GetDpi(GlControl);
        int w = (int)(GlControl.ActualWidth * dpi.DpiScaleX);
        int h = (int)(GlControl.ActualHeight * dpi.DpiScaleY);
        if (w <= 0 || h <= 0) return;

        if (!_glInitialized)
        {
            _glInitialized = true;
            _renderer.Initialize(w, h);
            vm.Initialize();
            _clock.Start();
        }
        else
        {
            _renderer.Resize(w, h);
        }

        float time = (float)_clock.Elapsed.TotalSeconds;
        float dt = time - _lastTime;
        if (dt < 0f) dt = 0f;
        if (dt > 0.1f) dt = 0.1f;
        _lastTime = time;

        vm.Tick(dt);
    }

    private float _lastTime;
}
