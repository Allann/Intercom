using Intercom.Speech;
using Windows.Media.Core;
using Windows.Media.Playback;

namespace Intercom.App.Chat;

/// <summary>Plays speech in order on the default speaker.</summary>
public sealed class MediaSpeechPlayer : ISpeechPlayer
{
    readonly object _gate = new();
    readonly Queue<byte[]> _waiting = new();
    readonly MediaPlayer _player = new() { AudioCategory = MediaPlayerAudioCategory.Speech };
    bool _isPlaying;

    public MediaSpeechPlayer()
    {
        // The media keys must not control the speech.
        _player.CommandManager.IsEnabled = false;
        _player.MediaEnded += (_, _) => PlayNext();
        _player.MediaFailed += (_, failure) =>
        {
            PlaybackFailed?.Invoke($"{failure.Error} 0x{failure.ExtendedErrorCode?.HResult:X8}");
            PlayNext();
        };
    }

    /// <summary>Raised with the error code only.</summary>
    public event Action<string>? PlaybackFailed;

    public void Enqueue(byte[] wav)
    {
        lock (_gate)
        {
            _waiting.Enqueue(wav);
            if (!_isPlaying) PlayNext();
        }
    }

    public void Stop()
    {
        lock (_gate)
        {
            _waiting.Clear();
            _isPlaying = false;
            _player.Pause();
        }
    }

    void PlayNext()
    {
        lock (_gate)
        {
            _isPlaying = _waiting.TryDequeue(out var wav);
            if (!_isPlaying) return;
            _player.Source = MediaSource.CreateFromStream(new MemoryStream(wav!).AsRandomAccessStream(), "audio/wav");
            _player.Play();
        }
    }

    public void Dispose() => _player.Dispose();
}
