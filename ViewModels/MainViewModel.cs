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
    public EditorViewModel? Editor { get; }

    public World World { get; private set; } = null!;
    public RatingSystem Rating => World.Rating;

    private readonly AssetManager _assets;
    private readonly Renderer _renderer;
    private FontAtlas? _font;
    public AudioManager Audio { get; } = new();
    public SceneService Scenes { get; } = new();
    public MiniGameHost MiniGames { get; }
    private bool _penaltyEffectPlayed;


    private GameState _state = GameState.MainMenu;
    private GameState _stateBeforePause = GameState.Playing;
    public GameState State
    {
        get => _state;
        private set
        {
            this.RaiseAndSetIfChanged(ref _state, value);
            this.RaisePropertyChanged(nameof(IsMenuVisible));
            this.RaisePropertyChanged(nameof(IsPlaying));
            this.RaisePropertyChanged(nameof(IsMinigameVisible));
            this.RaisePropertyChanged(nameof(IsPaused));
            this.RaisePropertyChanged(nameof(IsEditorMode));
            this.RaisePropertyChanged(nameof(IsGameOver));
            Menu?.SetPaused(value == GameState.Paused);
            UpdateMusic(value);
        }
    }

    public bool IsMenuVisible => State is GameState.MainMenu or GameState.Paused;
    public bool IsPlaying => State == GameState.Playing;
    public bool IsMinigameVisible => State == GameState.Minigame;
    public bool IsPaused => State == GameState.Paused;
    public bool IsEditorMode => State == GameState.Editor;
    public bool IsGameOver => State == GameState.GameOver;

    // Функция MainViewModel: выполняет значимую функцию компонента.
    public MainViewModel(AssetManager assets, Renderer renderer)
    {
        _assets = assets;
        _renderer = renderer;
        MiniGames = new MiniGameHost(_assets, Audio);
        MiniGames.Finished += (activity, success) =>
        {
            if (success)
            {
                World.ResolveActivity(activity);
                Audio.PlayEffect(AssetPaths.Audio.Success);
            }
            State = GameState.Playing;
            Input.Reset();
        };


        Activities.Register("dirt", p => new DirtActivity(p));

        var player = CreatePlayer(assets);
        World = new World(player, renderer, assets, Activities);
        World.MinigameRequested += OnMinigameRequested;
        World.Rating.GameOver += OnGameOver;

        Menu = new MainMenuViewModel();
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


        Editor = new EditorViewModel(_renderer, _assets, Activities, Scenes);
    }

    // Функция Initialize: инициализирует компонент.
    public void Initialize()
    {
        Audio.PlayMusic(AssetPaths.Audio.ShopMusic, loop: true);
        _font = _assets.GetFont("Assets/Fonts/myfont.ttf", 32f);

        _renderer.SetLight(
            dir: new Vector3(0.4f, 1.0f, 0.6f),
            color: new Vector3(0.92f, 0.96f, 1.00f));
        _renderer.SetAmbient(new Vector3(0.22f, 0.22f, 0.26f));

        _renderer.RadialTexture = _assets.Radial();
        _renderer.StainTextures = new int[16];
        for (int i = 0; i < 16; i++)
            _renderer.StainTextures[i] = _assets.GetStain(i * 7 + 1337);
        _renderer.SetPixelArtMode(false);
        _renderer.SetRenderResolution(400, 300);
        _ = Scenes.PreloadAsync();
    }

    // Функция StartGameAsync: выполняет значимую функцию компонента.
    private async Task StartGameAsync()
    {
        var scene = await Scenes.GetSceneAsync();
        World.LoadScene(scene);
        World.Rating.Reset();
        Hud.Rating = Rating.Current;
        Hud.GameOverText = "";
        State = GameState.Playing;
    }

    // Функция StartEditor: запускает редактор.
    private void StartEditor()
    {
        Menu.CloseSettings();
        Editor!.LoadScene(Scenes.Scene ?? SceneData.CreateDefault());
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


    // Функция Tick: выполняет один игровой тик.
    public void Tick(float dt)
    {
        if (_font == null) return;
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
                break;

            case GameState.Minigame:
                World.UpdateDuringMinigame(dt);
                MiniGames.Active?.TickAnimation(dt, _renderer.Height);
                MiniGames.Active?.Update(dt, Input, _renderer.Width, _renderer.Height);
                Hud.Rating = Rating.Current;
                break;

            case GameState.Editor:
                Editor?.Update(dt, Input);
                break;

            case GameState.GameOver:

                break;

        }


        if (State != GameState.Editor)
        {
            World.GetCamera(out var eye, out var target);
            _renderer.SetCamera(eye, target);
            _renderer.BeginFrame(0.55f, 0.75f, 0.95f);
            World.Render(_renderer);

            if (State == GameState.Minigame && MiniGames.Active != null)
            {
                float offset = (1f - MiniGames.Active.OverlayProgress) * _renderer.Height;
                _renderer.BeginOverlay2D(_renderer.Width, _renderer.Height,
                    new Vector4(0f, 0f, 0f, 1f));
                _renderer.SetOverlayOffset(offset);
                MiniGames.Active.Render(_renderer, _renderer.Width, _renderer.Height, _font);
                _renderer.SetOverlayOffset(0);
                _renderer.EndOverlay2D();
            }

            _renderer.EndFrame();
        }
        else
        {
            Editor!.Render(_renderer);
        }

        Input.EndFrame();
    }

    // Функция UpdateHud: выполняет значимую функцию компонента.
    private void UpdateHud()
    {
        Hud.Rating = Rating.Current;

        if (World.NearbyActivity != null)
        {
            var a = World.NearbyActivity;
            if (a.State == ActivityState.Penalizing)
            {
                Hud.Hint = "Press E to fix! (RATING DROPPING)";
                if (!_penaltyEffectPlayed)
                {
                    Audio.PlayEffect(AssetPaths.Audio.Penalty);
                    _penaltyEffectPlayed = true;
                }
            }
            else
            {
                Hud.Hint = $"Press E to fix ({a.GraceTimer:F0}s left)";
                _penaltyEffectPlayed = false;
            }
        }
        else Hud.Hint = "";
    }


    // Функция OnMinigameRequested: выполняет значимую функцию компонента.
    private void OnMinigameRequested(ActivityRuntime activity)
    {
        State = GameState.Minigame;
        _ = MiniGames.LaunchAsync(activity);
    }

    // Функция OnGameOver: выполняет значимую функцию компонента.
    private void OnGameOver()
    {
        MiniGames.Cancel();
        Audio.PlayEffect(AssetPaths.Audio.GameOver);
        Hud.GameOverText = "GAME OVER — rating reached 0";
        State = GameState.GameOver;
    }

    // Функция ReturnToMenu: возвращает приложение в меню.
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


    // Функция CreatePlayer: выполняет значимую функцию компонента.
    private static Player CreatePlayer(AssetManager assets)
    {
        int idle0 = assets.LoadTextureOrDefault(AssetPaths.Player.Idle0, 224, 224, 255);
        int idle1 = assets.LoadTextureOrDefault(AssetPaths.Player.Idle1, 200, 200, 255);
        int walk0 = assets.LoadTextureOrDefault(AssetPaths.Player.Walk0, 255, 128, 96);
        int walk1 = assets.LoadTextureOrDefault(AssetPaths.Player.Walk1, 255, 192, 96);
        int walk2 = assets.LoadTextureOrDefault(AssetPaths.Player.Walk2, 255, 128, 96);

        var idle = new Animation("idle", new[] { idle0, idle1 }, 0.5f);
        var walk = new Animation("walk", new[] { walk0, walk1, walk2, walk1 }, 0.33f);
        return new Player(idle, walk);
    }
}
