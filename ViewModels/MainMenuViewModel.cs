using System.Windows.Input;
using PTICA.Core;
using ReactiveUI;

namespace PTICA.ViewModels;

// Класс MainMenuViewModel: команды главного меню.
public sealed class MainMenuViewModel : ReactiveObject
{
    public event Action? StartGameRequested;
    public event Action? EditorRequested;
    public event Action? QuitRequested;
    public event Action? MuteRequested;
    public event Action? ResumeRequested;
    public event Action? MainMenuRequested;
    public event Action? FullscreenRequested;

    public ICommand StartGameCommand { get; }
    public ICommand EditorCommand { get; }
    public ICommand QuitCommand { get; }
    public ICommand MuteCommand { get; }
    public ICommand SettingsCommand { get; }
    public ICommand SettingsBackCommand { get; }
    public ICommand ResumeCommand { get; }
    public ICommand MainMenuCommand { get; }
    public ICommand FullscreenCommand { get; }

    private bool _isSettingsOpen;
    public bool IsSettingsOpen
    {
        get => _isSettingsOpen;
        private set => this.RaiseAndSetIfChanged(ref _isSettingsOpen, value);
    }

    private bool _isPaused;
    public bool IsPaused
    {
        get => _isPaused;
        private set
        {
            this.RaiseAndSetIfChanged(ref _isPaused, value);
            this.RaisePropertyChanged(nameof(CanOpenEditor));
        }
    }

    private bool _isFullscreen;
    public bool IsFullscreen
    {
        get => _isFullscreen;
        private set
        {
            this.RaiseAndSetIfChanged(ref _isFullscreen, value);
            this.RaisePropertyChanged(nameof(FullscreenText));
        }
    }
    public bool CanOpenEditor => !IsPaused;
    public string FullscreenText => IsFullscreen ? "Fullscreen: ON" : "Fullscreen: OFF";

    private bool _isMuted;
    public bool IsMuted
    {
        get => _isMuted;
        private set
        {
            this.RaiseAndSetIfChanged(ref _isMuted, value);
            this.RaisePropertyChanged(nameof(MuteText));
        }
    }
    public string MuteText => IsMuted ? "Sound: OFF" : "Sound: ON";

    // Функция MainMenuViewModel: выполняет значимую функцию компонента.
    public MainMenuViewModel()
    {
        StartGameCommand = new RelayCommand(() => StartGameRequested?.Invoke());
        EditorCommand = new RelayCommand(() => EditorRequested?.Invoke());
        QuitCommand = new RelayCommand(() => QuitRequested?.Invoke());
        MuteCommand = new RelayCommand(() => MuteRequested?.Invoke());
        SettingsCommand = new RelayCommand(() => IsSettingsOpen = true);
        SettingsBackCommand = new RelayCommand(() => IsSettingsOpen = false);
        ResumeCommand = new RelayCommand(() => ResumeRequested?.Invoke());
        MainMenuCommand = new RelayCommand(() => MainMenuRequested?.Invoke());
        FullscreenCommand = new RelayCommand(() => FullscreenRequested?.Invoke());
    }

    public void SetMuted(bool muted) => IsMuted = muted;
    public void SetPaused(bool paused) => IsPaused = paused;
    public void SetFullscreen(bool fullscreen) => IsFullscreen = fullscreen;
    public void CloseSettings() => IsSettingsOpen = false;
}
