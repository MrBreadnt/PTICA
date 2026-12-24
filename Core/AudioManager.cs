using System.IO;
using System.Windows.Media;
using PTICA.Rendering;

namespace PTICA.Core;

public sealed class AudioManager : IDisposable
{
    private readonly MediaPlayer _music = new();
    private readonly HashSet<MediaPlayer> _effects = new();
    private bool _disposed;
    private bool _loopMusic;
    private string? _musicPath;

    private const double MusicVolume = 0.30;
    private const double EffectsVolume = 0.55;
    public bool IsMuted { get; private set; }

    public AudioManager()
    {
        _music.MediaEnded += OnMusicEnded;
    }

    public void PlayMusic(string relativePath, bool loop = true)
    {
        if (_disposed) return;
        var fullPath = Path.Combine(AppContext.BaseDirectory, relativePath);
        if (!File.Exists(fullPath)) return;
        if (string.Equals(_musicPath, fullPath, StringComparison.OrdinalIgnoreCase)) return;

        _loopMusic = loop;
        _musicPath = fullPath;
        _music.Stop();
        _music.Open(new Uri(fullPath, UriKind.Absolute));
        _music.Volume = IsMuted ? 0 : MusicVolume;
        _music.Play();
    }

    public void PlayEffect(string relativePath)
    {
        if (_disposed || IsMuted) return;
        var fullPath = Path.Combine(AppContext.BaseDirectory, relativePath);
        if (!File.Exists(fullPath)) return;

        var player = new MediaPlayer();
        _effects.Add(player);
        player.MediaEnded += (_, _) =>
        {
            player.Stop();
            player.Close();
            _effects.Remove(player);
        };
        player.Open(new Uri(fullPath, UriKind.Absolute));
        player.Volume = EffectsVolume;
        player.Play();
    }

    public void SetMuted(bool muted)
    {
        IsMuted = muted;
        _music.Volume = muted ? 0 : MusicVolume;
        foreach (var effect in _effects)
            effect.Volume = muted ? 0 : EffectsVolume;
    }

    public void ToggleMute() => SetMuted(!IsMuted);

    private void OnMusicEnded(object? sender, EventArgs e)
    {
        if (!_loopMusic) return;
        _music.Position = TimeSpan.Zero;
        _music.Play();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _music.MediaEnded -= OnMusicEnded;
        _music.Stop();
        _music.Close();
        foreach (var effect in _effects)
        {
            effect.Stop();
            effect.Close();
        }
        _effects.Clear();
    }
}
