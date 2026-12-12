using System.IO;
using System.Windows.Media;
using EscapeTogether.Client.Models;

namespace EscapeTogether.Client.Services;

/// <summary>
/// Lightweight audio playback service backed by WPF MediaPlayer.
/// Fails safely without disrupting gameplay if audio devices or files are missing.
/// </summary>
public sealed class AudioService : IDisposable
{
    private readonly string _audioRoot;
    private readonly MediaPlayer _bgmPlayer = new();
    private readonly List<MediaPlayer> _activeSfxPlayers = [];
    private double _musicVolume = 0.35;
    private double _sfxVolume = 0.70;
    private bool _isMuted;
    private bool _bgmStarted;

    public AudioService()
    {
        _audioRoot = Path.Combine(AppContext.BaseDirectory, "assets", "audio");
        _bgmPlayer.MediaEnded += (_, _) =>
        {
            try
            {
                _bgmPlayer.Position = TimeSpan.Zero;
                _bgmPlayer.Play();
            }
            catch { }
        };
    }

    public void ApplySettings(ClientSettings settings)
    {
        _musicVolume = Math.Clamp(settings.MusicVolume, 0.0, 1.0);
        _sfxVolume = Math.Clamp(settings.SfxVolume, 0.0, 1.0);
        _isMuted = settings.IsMuted;

        try
        {
            _bgmPlayer.Volume = _isMuted ? 0.0 : _musicVolume;
        }
        catch { }
    }

    public void StartAmbient()
    {
        if (_bgmStarted)
        {
            return;
        }

        string filePath = Path.Combine(_audioRoot, "ambient_lab.wav");
        if (!File.Exists(filePath))
        {
            return;
        }

        try
        {
            _bgmPlayer.Open(new Uri(filePath, UriKind.Absolute));
            _bgmPlayer.Volume = _isMuted ? 0.0 : _musicVolume;
            _bgmPlayer.Play();
            _bgmStarted = true;
        }
        catch
        {
            // Ignore audio device errors.
        }
    }

    public void PlayClick() => PlaySfx("btn_click.wav");
    public void PlayInteract() => PlaySfx("obj_interact.wav");
    public void PlayCollect() => PlaySfx("item_collect.wav");
    public void PlayPuzzleSuccess() => PlaySfx("puzzle_success.wav");
    public void PlayPuzzleFail() => PlaySfx("puzzle_fail.wav");
    public void PlayWarning() => PlaySfx("warning_beep.wav");
    public void PlayVictory() => PlaySfx("victory.wav");
    public void PlayDefeat() => PlaySfx("defeat.wav");

    private void PlaySfx(string fileName)
    {
        if (_isMuted || _sfxVolume <= 0.001)
        {
            return;
        }

        string filePath = Path.Combine(_audioRoot, fileName);
        if (!File.Exists(filePath))
        {
            return;
        }

        try
        {
            var player = new MediaPlayer();
            player.MediaEnded += (_, _) =>
            {
                try
                {
                    player.Close();
                    _activeSfxPlayers.Remove(player);
                }
                catch { }
            };
            player.MediaFailed += (_, _) =>
            {
                try
                {
                    player.Close();
                    _activeSfxPlayers.Remove(player);
                }
                catch { }
            };
            _activeSfxPlayers.Add(player);
            player.Open(new Uri(filePath, UriKind.Absolute));
            player.Volume = _sfxVolume;
            player.Play();
        }
        catch
        {
            // Audio is strictly non-fatal.
        }
    }

    public void Dispose()
    {
        try { _bgmPlayer.Stop(); _bgmPlayer.Close(); } catch { }
        foreach (MediaPlayer p in _activeSfxPlayers.ToList())
        {
            try { p.Stop(); p.Close(); } catch { }
        }
        _activeSfxPlayers.Clear();
    }
}
