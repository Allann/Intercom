namespace Intercom.Speech;

/// <summary>Changes text to speech on this PC.</summary>
public interface ISpeechEngine : IDisposable
{
    /// <summary>Returns the speech as the bytes of a WAV file.</summary>
    Task<byte[]> SynthesizeAsync(string text, string voiceId, CancellationToken cancellationToken);

    /// <summary>Releases memory that the engine can load again when necessary.</summary>
    void Unload();
}
