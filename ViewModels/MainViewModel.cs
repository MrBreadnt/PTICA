using System.Windows;
using OpenTK.Mathematics;
using PTICA.Core;
using PTICA.Data;
using PTICA.Gameplay;
using PTICA.Gameplay.Activities;
using PTICA.Rendering;
using PTICA.ViewModels.Editor;
using ReactiveUI;

namespace PTICA.ViewModels;

// Класс MainViewModel: главный координатор состояния приложения.
public sealed class MainViewModel : ReactiveObject
{

    public InputState Input { get; } = new();
    public HudViewModel Hud { get; } = new();
    public MainMenuViewModel Menu { get; }
    public ActivityRegistry Activities { get; } = new();
    public EditorViewModel Editor { get; }

    public World World { get; private set; } = null!;
    public RatingSystem Rating => World.Rating;

    private readonly AssetManager _assets;
    private readonly Renderer _renderer;
    private FontAtlas? _font;
    public AudioManager Audio { get; } = new();
    public SceneService Scenes { get; } = new();
    public MiniGameHost MiniGames { get; }
    private bool _penaltyEffectPlayed;
    private readonly Dictionary<string, int> _shiftTargets = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _shiftProgress = new(StringComparer.Ordinal);
    private readonly LeaderboardService _leaderboard = new();
    private bool _isStarting;


    private GameState _state = GameState.MainMenu;
    private GameState _stateBeforePause = GameState.Playing;
    public GameState State
    {
        get => _state;
        private set
        {
            this.RaiseAndSetIfChanged(ref _state, value);
            this.RaisePropertyChanged(nameof(IsMenuVisible));
            this.RaisePropertyChanged(nameof(IsLoading));
            this.RaisePropertyChanged(nameof(IsPlaying));
            this.RaisePropertyChanged(nameof(IsMinigameVisible));
            this.RaisePropertyChanged(nameof(IsPaused));
            this.RaisePropertyChanged(nameof(IsEditorMode));
            this.RaisePropertyChanged(nameof(IsGameOver));
            this.RaisePropertyChanged(nameof(IsShiftViewVisible));
            Menu?.SetPaused(value == GameState.Paused);
            UpdateMusic(value);
        }
    }

    public bool IsMenuVisible => State is GameState.MainMenu or GameState.Paused;
    public bool IsLoading => State == GameState.Loading;
    public bool IsPlaying => State == GameState.Playing;
    public bool IsMinigameVisible => State == GameState.Minigame;
    public bool IsPaused => State == GameState.Paused;
    public bool IsEditorMode => State == GameState.Editor;
    public bool IsGameOver => State == GameState.GameOver;
    public bool IsShiftViewVisible =>
        State is GameState.Playing or GameState.Minigame;

    public MainViewModel(AssetManager assets, Renderer renderer)
    {
        _assets = assets;
        _renderer = renderer;
        MiniGames = new MiniGameHost(_assets, Audio);
        MiniGames.Finished += (activity, success) =>
        {
            activity.ResumeFromMiniGame();
            if (Rating.IsGameOver)
            {
                FailShift();
                Input.Reset();
                return;
            }
            if (success)
            {
                activity.Resolve();
                IncrementShiftProgress(activity);
                Audio.PlayEffect(AssetPaths.Audio.Success);
            }
            if (IsShiftComplete())
                CompleteShift();
            else
                State = GameState.Playing;
            Input.Reset();
        };


        Activities.Register("dirt", p => new DirtActivity(p));
        Activities.Register("checkout", p => new CheckoutActivity(p));
        Activities.Register("shelf_sorting", p => new ShelfSortingActivity(p));

        var player = CreatePlayer(assets);
        World = new World(player, assets, Activities);
        World.MinigameRequested += OnMinigameRequested;
        Menu = new MainMenuViewModel(Audio);
        Menu.StartGameRequested += async () => await StartGameAsync();
        Menu.EditorRequested += () => StartEditor();
        Menu.QuitRequested += () => Application.Current.Shutdown();
        Menu.MuteRequested += () =>
        {
            Audio.ToggleMute();
            Menu.SetMuted(Audio.IsMuted);
        };
        Menu.ResumeRequested += ResumeGame;
        Menu.MainMenuRequested += ReturnToMenu;
        Hud.ScoreSubmitted += async name =>
        {
            Audio.PlayEffect(AssetPaths.Audio.Action);
            await SubmitScoreAsync(name);
        };


        Editor = new EditorViewModel(_renderer, _assets, Activities, Scenes);
        _ = LoadLeaderboardAsync();
    }

    public void Initialize()
    {
        Audio.PlayMusic(AssetPaths.Audio.ShopMusic, loop: true);
        _font = _assets.GetFont(AssetPaths.FontsRoot + "/myfont.ttf", 32f);

        _renderer.StainTextures = new int[16];
        for (int i = 0; i < 16; i++)
            _renderer.StainTextures[i] = _assets.GetStain(i * 7 + 1337);
        _ = Scenes.PreloadAsync();
    }

    private async Task StartGameAsync()
    {
        if (_isStarting) return;
        _isStarting = true;
        Hud.Hint = "";
        State = GameState.Loading;

        try
        {
            await System.Windows.Threading.Dispatcher.Yield(
                System.Windows.Threading.DispatcherPriority.ApplicationIdle);

            var scene = await Scenes.GetSceneAsync();
            World.LoadScene(scene);
            World.Rating.Reset();
            Hud.ResetShiftResult();
            _penaltyEffectPlayed = false;
            GenerateShiftGoals();
            Hud.SetShiftGoals(_shiftTargets);
            World.ConfigureShiftGoals(_shiftTargets);
            Hud.Rating = Rating.Current;
            Hud.Hint = "";
            State = GameState.Playing;
        }
        finally
        {
            _isStarting = false;
        }
    }

    private void GenerateShiftGoals()
    {
        _shiftTargets.Clear();
        _shiftProgress.Clear();

        _shiftTargets["dirt"] = Random.Shared.Next(3, 6);
        _shiftTargets["shelf_sorting"] = Random.Shared.Next(3, 5);
        _shiftTargets["checkout"] = Random.Shared.Next(2, 4);

        foreach (var target in _shiftTargets)
            _shiftProgress[target.Key] = 0;
    }

    private void IncrementShiftProgress(ActivityRuntime activity)
    {
        var typeId = activity.Point.ActivityTypeId;
        if (!_shiftProgress.TryGetValue(typeId, out int progress))
            return;

        _shiftProgress[typeId] = Math.Min(
            _shiftTargets[typeId],
            progress + activity.SuccessfulUnits);
        Hud.SetGoalProgress(_shiftProgress);
        World.RecordSuccessfulActivity(activity);
    }

    private bool IsShiftComplete() =>
        _shiftTargets.Count > 0 &&
        _shiftTargets.All(target =>
            _shiftProgress.TryGetValue(target.Key, out int progress)
            && progress >= target.Value);

    private void CompleteShift()
    {
        MiniGames.Cancel();
        Audio.PlayEffect(AssetPaths.Audio.Success);
        Hud.Score = (int)Math.Round(Rating.Current * 1000f)
            + _shiftTargets.Values.Sum() * 100;
        Hud.GameOverText = "Смена успешно завершена";
        Hud.IsShiftSuccess = true;
        Hud.PlayerName = "Аноним";
        State = GameState.GameOver;
    }

    private void FailShift()
    {
        MiniGames.Cancel();
        Audio.PlayEffect(AssetPaths.Audio.GameOver);
        Hud.Score = 0;
        Hud.GameOverText = "Рейтинг достиг нуля";
        Hud.IsShiftSuccess = false;
        Hud.PlayerName = "Аноним";
        State = GameState.GameOver;
    }

    private async Task SubmitScoreAsync(string name)
    {
        if (!Hud.IsShiftSuccess)
            return;

        var entry = new LeaderboardEntry
        {
            Name = string.IsNullOrWhiteSpace(name) ? "Аноним" : name.Trim(),
            Score = Hud.Score,
            CompletedAt = DateTime.Now,
        };
        var entries = await _leaderboard.AddAsync(entry);
        Menu.SetLeaderboardEntries(entries);
    }

    private async Task LoadLeaderboardAsync()
    {
        var entries = await _leaderboard.LoadAsync();
        Menu.SetLeaderboardEntries(entries);
    }

    private void StartEditor()
    {
        Menu.CloseSettings();
        Editor.LoadScene(Scenes.Scene ?? SceneData.CreateDefault());
        State = GameState.Editor;
    }

    public void PauseGame()
    {
        if (State is not (GameState.Playing or GameState.Minigame)) return;
        _stateBeforePause = State;
        State = GameState.Paused;
    }

    public void ResumeGame()
    {
        if (State != GameState.Paused) return;
        Menu.CloseSettings();
        State = _stateBeforePause;
        Input.Reset();
    }


    public void Tick(float dt)
    {
        if (_font == null) return;
        if (State == GameState.Loading)
        {
            _renderer.SetWorldCamera(0f, 0f, Renderer.DefaultWorldViewWidth);
            _renderer.BeginFrame(0.55f, 0.75f, 0.95f);
            World.RenderGround(_renderer);
            _renderer.EndFrame();
            Input.EndFrame();
            return;
        }
        if (State is GameState.MainMenu or GameState.Paused)
        {
            Input.EndFrame();
            return;
        }

        switch (State)
        {
            case GameState.Playing:
                World.Update(dt, Input);
                UpdateHud();
                if (Rating.IsGameOver)
                    FailShift();
                break;

            case GameState.Minigame:
                Hud.Hint = "";
                World.UpdateDuringMinigame(dt);
                MiniGames.Active?.TickAnimation(dt);
                MiniGames.Active?.SetOverlayOffsetY(
                    (1f - MiniGames.Active.OverlayProgress) * _renderer.Height);
                MiniGames.Active?.Update(dt, Input, _renderer.Width, _renderer.Height);
                Hud.Rating = Rating.Current;
                if (Rating.IsGameOver)
                {
                    FailShift();
                    Input.Reset();
                }
                break;

            case GameState.Editor:
                Editor.Update(dt, Input);
                break;

        }


        if (State != GameState.Editor)
        {
            _renderer.SetWorldCamera(World.Player.X, World.Player.Z - 2f, Renderer.DefaultWorldViewWidth - 10f);
            _renderer.BeginFrame(0.55f, 0.75f, 0.95f);
            World.Render(_renderer);

            if (State == GameState.Minigame && MiniGames.Active != null)
            {
                float offset = (1f - MiniGames.Active.OverlayProgress) * _renderer.Height;
                _renderer.BeginOverlay2D(_renderer.Width, _renderer.Height,
                    new Vector4(0f, 0f, 0f, 1f));
                _renderer.SetOverlayOffset(offset);
                MiniGames.Active.Render(_renderer, _renderer.Width, _renderer.Height, _font);
                _renderer.EndOverlay2D();
            }

            _renderer.EndFrame();
        }
        else
        {
            Editor.Render();
        }

        Input.EndFrame();
    }

    private void UpdateHud()
    {
        Hud.Rating = Rating.Current;

        if (World.NearbyActivity != null)
        {
            var a = World.NearbyActivity;
            if (a.State == ActivityState.Penalizing)
            {
                Hud.Hint = "Нажмите E для исправления! (РЕЙТИНГ ПАДАЕТ)";
                if (!_penaltyEffectPlayed)
                {
                    Audio.PlayEffect(AssetPaths.Audio.Penalty);
                    _penaltyEffectPlayed = true;
                }
            }
            else
            {
                Hud.Hint = $"Нажмите E для исправления ({a.GraceTimer:F0} сек.)";
                _penaltyEffectPlayed = false;
            }
        }
        else Hud.Hint = "";
    }


    private void OnMinigameRequested(ActivityRuntime activity)
    {
        activity.PauseForMiniGame();
        Hud.Hint = "";
        State = GameState.Minigame;
        _ = MiniGames.LaunchAsync(activity);
    }

    public void ReturnToMenu()
    {
        MiniGames.Cancel();
        Menu.CloseSettings();
        State = GameState.MainMenu;
        Input.Reset();
    }

    public void Shutdown()
    {
        Audio.Dispose();
    }

    private void UpdateMusic(GameState state)
    {
        var track = state is GameState.Playing or GameState.Minigame
            ? AssetPaths.Audio.BattleMusic
            : AssetPaths.Audio.ShopMusic;
        Audio.PlayMusic(track, loop: true);
    }


    private static Player CreatePlayer(AssetManager assets)
    {
        int idle0 = assets.LoadTextureOrDefault(AssetPaths.Player.Idle0, 224, 224, 255);
        int idle1 = assets.LoadTextureOrDefault(AssetPaths.Player.Idle1, 200, 200, 255);
        int walk0 = assets.LoadTextureOrDefault(AssetPaths.Player.Walk0, 255, 128, 96);
        int walk1 = assets.LoadTextureOrDefault(AssetPaths.Player.Walk1, 255, 192, 96);
        int walk2 = assets.LoadTextureOrDefault(AssetPaths.Player.Walk2, 255, 128, 96);

        var idle = new Animation(new[] { idle0, idle1 }, 0.5f);
        var walk = new Animation(new[] { walk0, walk1, walk2, walk1 }, 0.33f);
        return new Player(idle, walk);
    }
}
