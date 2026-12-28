using Intercom.Speech;
using Windows.Media.SpeechSynthesis;

namespace Intercom.App.Speech;

/// <summary>The default voice of Windows, for text or PCs that are not
/// suitable for <see cref="KokoroSpeechEngine"/>.</summary>
public sealed class WindowsSpeechEngine : ISpeechEngine
{
    readonly SpeechSynthesizer _synthesizer = new();

    public async Task<byte[]> SynthesizeAsync(string text, string voiceId, CancellationToken cancellationToken)
    {
        using var speech = await _synthesizer.SynthesizeTextToStreamAsync(text).AsTask(cancellationToken).ConfigureAwait(false);
        using var source = speech.AsStreamForRead();
        using var wav = new MemoryStream();
        await source.CopyToAsync(wav, cancellationToken).ConfigureAwait(false);
        return wav.ToArray();
    }

    public void Unload() { }

    public void Dispose() => _synthesizer.Dispose();
}
