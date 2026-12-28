using Intercom.Speech;
using KokoroSharp.Core;
using KokoroSharp.Processing;
using Microsoft.ML.OnnxRuntime;
using NumSharp;

namespace Intercom.App.Speech;

/// <summary>
/// The Kokoro neural voice, which runs fully on this PC (ADR-0006). The model
/// needs several hundred megabytes of memory while it is loaded.
/// <para>It uses the text and model steps of KokoroSharp directly. The
/// higher-level synthesizer of that library runs them on its own thread and
/// never returns when that thread fails.</para>
/// </summary>
public sealed class KokoroSpeechEngine(string directory) : ISpeechEngine
{
    public const string ModelFileName = "kokoro-fp16.onnx";
    const int SampleRate = 24_000;
    const int MaxThreads = 4;

    readonly object _gate = new();
    KokoroModel? _model;
    KokoroVoice? _voice;

    public Task<byte[]> SynthesizeAsync(string text, string voiceId, CancellationToken cancellationToken) =>
        Task.Run(() => Synthesize(text, voiceId, cancellationToken), cancellationToken);

    /// <summary>The sounds of the text, as numbers for the model. The first
    /// letter of a voice ID gives the accent.</summary>
    public static int[] Tokenize(string text, string voiceId) =>
        Tokenizer.Tokenize(text, voiceId.StartsWith('b') ? "en-gb" : "en-us");

    byte[] Synthesize(string text, string voiceId, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (_voice?.Name != voiceId) _voice = LoadVoice(voiceId);
            _model ??= LoadModel();
            var samples = new List<float>();
            foreach (var tokens in Tokenize(text, voiceId).Chunk(KokoroModel.maxTokens))
            {
                cancellationToken.ThrowIfCancellationRequested();
                samples.AddRange(_model.Infer(tokens, _voice.Features));
            }
            return WaveFile.Create(samples.ToArray(), SampleRate);
        }
    }

    /// <summary>Reads the file without KokoroVoice.FromPath, which asks for
    /// write access. The folder of an installed MSIX is read-only.</summary>
    KokoroVoice LoadVoice(string voiceId)
    {
        using var file = File.OpenRead(Path.Combine(directory, "voices", $"{voiceId}.npy"));
        return new KokoroVoice { Name = voiceId, Features = np.Load<float[,,]>(file) };
    }

    KokoroModel LoadModel()
    {
        using var options = new SessionOptions
        {
            // More threads give little more speed, and calls also need the processor.
            IntraOpNumThreads = Math.Clamp(Environment.ProcessorCount / 2, 1, MaxThreads),
            LogSeverityLevel = OrtLoggingLevel.ORT_LOGGING_LEVEL_ERROR,
        };
        return new KokoroModel(Path.Combine(directory, ModelFileName), options);
    }

    public void Unload()
    {
        lock (_gate)
        {
            _model?.Dispose();
            _model = null;
        }
    }

    public void Dispose() => Unload();
}
