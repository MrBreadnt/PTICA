using System.Windows.Input;
using System.Collections.ObjectModel;
using PTICA.Core;
using PTICA.Data;
using ReactiveUI;

namespace PTICA.ViewModels;

// Класс MainMenuViewModel: команды главного меню.
public sealed class MainMenuViewModel : ReactiveObject
{
    private readonly AudioManager _audio;

    public event Action? StartGameRequested;
    public event Action? EditorRequested;
    public event Action? QuitRequested;
    public event Action? MuteRequested;
    public event Action? ResumeRequested;
    public event Action? MainMenuRequested;
    public event Action? FullscreenRequested;
    public event Action? LeaderboardRequested;

    public ICommand StartGameCommand { get; }
    public ICommand EditorCommand { get; }
    public ICommand QuitCommand { get; }
    public ICommand MuteCommand { get; }
    public ICommand SettingsCommand { get; }
    public ICommand SettingsBackCommand { get; }
    public ICommand ResumeCommand { get; }
    public ICommand MainMenuCommand { get; }
    public ICommand FullscreenCommand { get; }
    public ICommand LeaderboardCommand { get; }
    public ICommand LeaderboardBackCommand { get; }

    private readonly ObservableCollection<LeaderboardEntry> _leaderboardEntries = new();
    public ReadOnlyObservableCollection<LeaderboardEntry> LeaderboardEntries { get; }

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
        private set => this.RaiseAndSetIfChanged(ref _isPaused, value);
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
    public string FullscreenText => IsFullscreen ? "Полный экран: ВКЛ" : "Полный экран: ВЫКЛ";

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
    public string MuteText => IsMuted ? "Звук: ВЫКЛ" : "Звук: ВКЛ";

    private bool _isLeaderboardOpen;
    public bool IsLeaderboardOpen
    {
        get => _isLeaderboardOpen;
        private set => this.RaiseAndSetIfChanged(ref _isLeaderboardOpen, value);
    }

    public bool HasLeaderboardEntries => _leaderboardEntries.Count > 0;

    public MainMenuViewModel(AudioManager audio)
    {
        _audio = audio;
        LeaderboardEntries = new ReadOnlyObservableCollection<LeaderboardEntry>(_leaderboardEntries);
        StartGameCommand = CreateActionCommand(() => StartGameRequested?.Invoke());
        EditorCommand = CreateActionCommand(() => EditorRequested?.Invoke());
        QuitCommand = CreateActionCommand(() => QuitRequested?.Invoke());
        MuteCommand = CreateActionCommand(() => MuteRequested?.Invoke());
        SettingsCommand = CreateActionCommand(() => IsSettingsOpen = true);
        SettingsBackCommand = CreateActionCommand(() => IsSettingsOpen = false);
        ResumeCommand = CreateActionCommand(() => ResumeRequested?.Invoke());
        MainMenuCommand = CreateActionCommand(() => MainMenuRequested?.Invoke());
        FullscreenCommand = CreateActionCommand(() => FullscreenRequested?.Invoke());
        LeaderboardCommand = CreateActionCommand(
            () =>
            {
                IsLeaderboardOpen = true;
                LeaderboardRequested?.Invoke();
            },
            () => HasLeaderboardEntries);
        LeaderboardBackCommand = CreateActionCommand(() => IsLeaderboardOpen = false);
    }

    private ICommand CreateActionCommand(Action action, Func<bool>? canExecute = null) =>
        new RelayCommand(
            () =>
            {
                _audio.PlayEffect(PTICA.Rendering.AssetPaths.Audio.Action);
                action();
            },
            canExecute);

    public void SetMuted(bool muted) => IsMuted = muted;
    public void SetPaused(bool paused) => IsPaused = paused;
    public void SetFullscreen(bool fullscreen) => IsFullscreen = fullscreen;
    public void CloseSettings() => IsSettingsOpen = false;
    public void CloseLeaderboard() => IsLeaderboardOpen = false;

    public void SetLeaderboardEntries(IEnumerable<LeaderboardEntry> entries)
    {
        _leaderboardEntries.Clear();
        foreach (var entry in entries)
            _leaderboardEntries.Add(entry);
        this.RaisePropertyChanged(nameof(HasLeaderboardEntries));
        (LeaderboardCommand as RelayCommand)?.RaiseCanExecuteChanged();
    }
}
