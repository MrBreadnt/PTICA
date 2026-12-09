using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using PTICA.Core;
using PTICA.ViewModels;

namespace PTICA;

// Класс MainWindow: главное окно и переключение полноэкранного режима.
public partial class MainWindow : Window
{
    private readonly MainViewModel _vm;

    private bool _isFullscreen;
    private WindowStyle _savedStyle;
    private WindowState _savedState;
    private ResizeMode _savedResize;

    private const double TargetAspect = 4.0 / 3.0;

    // Функция MainWindow: выполняет значимую функцию компонента.
    public MainWindow()
    {
        InitializeComponent();

        _vm = new MainViewModel(WorldViewHost.Assets, WorldViewHost.Renderer);
        DataContext = _vm;
        WorldViewHost.BindViewModel(_vm);
        _vm.PropertyChanged += OnVmPropertyChanged;
        _vm.Menu.FullscreenRequested += ToggleFullscreen;

        PreviewKeyDown += OnPreviewKeyDown;
        Loaded += (_, _) => UpdateAspect();
        SizeChanged += (_, _) => UpdateAspect();
    }

    // Функция OnVmPropertyChanged: выполняет значимую функцию компонента.
    private void OnVmPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(MainViewModel.State)) return;

        if (_vm.State is GameState.Playing or GameState.Minigame or GameState.Editor)
        {
            Dispatcher.BeginInvoke(
                () => WorldViewHost.TakeKeyboardFocus(),
                System.Windows.Threading.DispatcherPriority.Input);
        }
    }

    // Функция UpdateAspect: выполняет значимую функцию компонента.
    private void UpdateAspect()
    {
        double w = ActualWidth;
        double h = ActualHeight;
        if (w <= 0 || h <= 0) return;

        if (AspectBox == null) return;

        double current = w / h;
        if (current > TargetAspect)
        {
            AspectBox.Width = h * TargetAspect;
            AspectBox.Height = h;
        }
        else
        {
            AspectBox.Width = w;
            AspectBox.Height = w / TargetAspect;
        }
    }

    // Функция OnPreviewKeyDown: выполняет значимую функцию компонента.
    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F11) { ToggleFullscreen(); e.Handled = true; return; }

        if (e.Key == Key.Escape)
        {
            switch (_vm.State)
            {
                case GameState.Playing:
                case GameState.Minigame:
                    _vm.PauseGame();
                    break;
                case GameState.Paused:
                    _vm.ResumeGame();
                    break;
                case GameState.Editor:
                case GameState.GameOver:
                    _vm.ReturnToMenu();
                    break;
            }
            e.Handled = true;
        }
    }

    // Функция ToggleFullscreen: переключает полноэкранный режим.
    private void ToggleFullscreen()
    {
        if (!_isFullscreen)
        {
            _savedStyle = WindowStyle;
            _savedState = WindowState;
            _savedResize = ResizeMode;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            WindowState = WindowState.Maximized;
            _isFullscreen = true;
        }
        else
        {
            WindowStyle = _savedStyle;
            WindowState = _savedState;
            ResizeMode = _savedResize;
            _isFullscreen = false;
        }
        _vm.Menu.SetFullscreen(_isFullscreen);
        UpdateAspect();
    }

    // Функция OnClosed: выполняет значимую функцию компонента.
    protected override void OnClosed(EventArgs e)
    {
        _vm.Shutdown();
        WorldViewHost.Shutdown();
        base.OnClosed(e);
    }
}
