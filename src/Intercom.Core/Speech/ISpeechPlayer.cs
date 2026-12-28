namespace Intercom.Speech;

public interface ISpeechPlayer : IDisposable
{
    /// <summary>Plays a WAV file after the ones that are already waiting.</summary>
    void Enqueue(byte[] wav);

    /// <summary>Stops the sound and removes everything that is waiting.</summary>
    void Stop();
}
