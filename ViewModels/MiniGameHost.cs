using PTICA.Core;
using PTICA.Gameplay.Activities;
using PTICA.Rendering;
using ReactiveUI;

namespace PTICA.ViewModels;

public sealed class MiniGameHost : ReactiveObject
{
    private readonly AssetManager _assets;
    private readonly AudioManager _audio;
    private MiniGameViewModel? _active;
    private ActivityRuntime? _activity;

    public MiniGameViewModel? Active
    {
        get => _active;
        private set => this.RaiseAndSetIfChanged(ref _active, value);
    }

    public event Action<ActivityRuntime, bool>? Finished;

    public MiniGameHost(AssetManager assets, AudioManager audio)
    {
        _assets = assets;
        _audio = audio;
    }

    public async Task LaunchAsync(ActivityRuntime activity)
    {
        _activity = activity;
        var miniGame = activity.CreateMiniGame();
        miniGame.Assets = _assets;
        miniGame.Audio = _audio;
        miniGame.Finished += result =>
        {
            Active = null;
            _audio.PlayEffect(AssetPaths.Audio.MiniGameTransition);
            if (_activity != null)
                Finished?.Invoke(_activity, result);
            _activity = null;
        };

        Active = miniGame;
        _audio.PlayEffect(AssetPaths.Audio.MiniGameTransition);
        try
        {
            await miniGame.PrepareAsync();
        }
        catch (Exception ex)
        {
            Active = null;
            _activity = null;
            System.Diagnostics.Debug.WriteLine(
                $"[MiniGame] Preparation failed: {ex.Message}");
            Finished?.Invoke(activity, false);
        }
    }

    public void Cancel()
    {
        if (Active != null)
            _audio.PlayEffect(AssetPaths.Audio.MiniGameTransition);
        Active = null;
        _activity = null;
    }
}
