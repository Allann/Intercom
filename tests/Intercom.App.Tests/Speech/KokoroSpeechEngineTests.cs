using System.Buffers.Binary;
using CsCheck;
using Intercom.App.Speech;
using Intercom.Speech;
using Xunit;

namespace Intercom.App.Tests.Speech;

public class KokoroSpeechEngineTests
{
    [Theory]
    [InlineData("bm_fable")]
    [InlineData("af_heart")]
    public void Tokenize_GivesSoundsForText(string voiceId) =>
        Assert.NotEmpty(KokoroSpeechEngine.Tokenize("Aoife, dinner is ready at 5:45pm.", voiceId));

    [Fact]
    public void Tokenize_AcceptsAllTextThatWasPrepared() =>
        Gen.String[Gen.Char, 0, 60].Sample(text =>
        {
            var speakable = SpeechText.RemoveUnspeakable(text);
            foreach (var part in SpeechText.SplitIntoParts(speakable)) KokoroSpeechEngine.Tokenize(part, "bm_fable");
        }, iter: 3_000);

    [Fact]
    public void Tokenize_AcceptsPreparedLatinTextWithEmoji() =>
        Gen.OneOfConst("a", "Hi", "é", "ø", " ", ".", "!", "'", "’", "$", "5", ",", ":", "/", "-", "(", "[", "]", "#", "`", "👍", "❤️", "👨‍👩‍👧", "\ud83d", "\0", "%")
            .Array[0, 40].Sample(pieces =>
            {
                var speakable = SpeechText.RemoveUnspeakable(string.Concat(pieces));
                foreach (var part in SpeechText.SplitIntoParts(speakable)) KokoroSpeechEngine.Tokenize(part, "bm_fable");
            }, iter: 3_000);

    /// <summary>Uses the real model, which the first build of the app downloads.</summary>
    [KokoroModelFact]
    public async Task SynthesizeAsync_SpeaksWithEveryAccentAndAfterUnload()
    {
        using var engine = new KokoroSpeechEngine(KokoroModelFactAttribute.Directory);

        var british = await engine.SynthesizeAsync("Dinner is ready.", "bm_fable", CancellationToken.None);
        engine.Unload();
        var american = await engine.SynthesizeAsync("Dinner is ready.", "af_heart", CancellationToken.None);

        Assert.All([british, american], wav =>
        {
            Assert.InRange(wav.Length / 48_000d, 1, 4); // seconds
            Assert.True(Loudness(wav) > 0.01, "The speech must not be silent.");
        });
    }

    /// <summary>The folder of an installed MSIX is read-only.</summary>
    [KokoroModelFact]
    public async Task SynthesizeAsync_NeedsOnlyReadAccessToTheFiles()
    {
        var directory = Directory.CreateTempSubdirectory("intercom-speech-").FullName;
        Directory.CreateDirectory(Path.Combine(directory, "voices"));
        string[] files = [KokoroSpeechEngine.ModelFileName, Path.Combine("voices", "bm_fable.npy")];
        foreach (var file in files)
        {
            File.Copy(Path.Combine(KokoroModelFactAttribute.Directory, file), Path.Combine(directory, file));
            File.SetAttributes(Path.Combine(directory, file), FileAttributes.ReadOnly);
        }
        try
        {
            using var engine = new KokoroSpeechEngine(directory);

            var wav = await engine.SynthesizeAsync("Dinner is ready.", "bm_fable", CancellationToken.None);

            Assert.True(Loudness(wav) > 0.01, "The speech must not be silent.");
        }
        finally
        {
            foreach (var file in files) File.SetAttributes(Path.Combine(directory, file), FileAttributes.Normal);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task SynthesizeAsync_ThrowsWhenTheFilesAreMissing()
    {
        using var engine = new KokoroSpeechEngine(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString()));

        await Assert.ThrowsAnyAsync<IOException>(() => engine.SynthesizeAsync("Hello there.", "bm_fable", CancellationToken.None));
    }

    [Fact]
    public async Task WindowsSpeechEngine_ReturnsAWavFile()
    {
        using var engine = new WindowsSpeechEngine();

        var wav = await engine.SynthesizeAsync("Dinner is ready.", SpeechVoice.WindowsId, CancellationToken.None);

        Assert.Equal("RIFF"u8.ToArray(), wav[..4]);
        Assert.True(wav.Length > 10_000);
    }

    static double Loudness(byte[] wav) => Math.Sqrt(Enumerable.Range(22, wav.Length / 2 - 22)
        .Average(index => Math.Pow(BinaryPrimitives.ReadInt16LittleEndian(wav.AsSpan(2 * index)) / 32768d, 2)));
}

/// <summary>Skips the test when the app was not built on this PC.</summary>
public sealed class KokoroModelFactAttribute : FactAttribute
{
    public static string Directory { get; } = FindDirectory();

    public KokoroModelFactAttribute()
    {
        if (!File.Exists(Path.Combine(Directory, KokoroSpeechEngine.ModelFileName)))
            Skip = "Build Intercom.App in the Release configuration first. This downloads the speech model.";
    }

    static string FindDirectory()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "Directory.Packages.props"))) root = root.Parent;
        return Path.Combine(root?.FullName ?? "", "src", "Intercom.App", "bin", "x64", "Release",
            "net11.0-windows10.0.22000.0", "win-x64", "Speech");
    }
}
