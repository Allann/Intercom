using System.Text;
using Intercom.Speech;
using Xunit;

namespace Intercom.App.Tests.Speech;

public class SpeechServiceTests
{
    const string FirstSentence = "Dinner is ready in the kitchen.";
    const string SecondSentence = "Grandma is on the phone now.";

    readonly FakeEngine _kokoro = new("kokoro");
    readonly FakeEngine _windows = new("windows");
    readonly FakePlayer _player = new();
    readonly ManualTimeProvider _time = new();

    SpeechService CreateService() => new(_kokoro, _windows, _player, TimeSpan.FromMinutes(2), _time);

    [Fact]
    public async Task SpeakAsync_PlaysEachSentenceWithDefaultVoice()
    {
        using var service = CreateService();

        await service.SpeakAsync($"{FirstSentence} {SecondSentence} 👍", voiceId: null);

        Assert.Equal([$"kokoro/bm_fable: {FirstSentence}", $"kokoro/bm_fable: {SecondSentence}"], _player.Waiting);
    }

    [Theory]
    [InlineData("你好，晚饭好了", null)]
    [InlineData("👍", null)]
    [InlineData(FirstSentence, "windows")]
    public async Task SpeakAsync_UsesWindowsVoiceWhenKokoroIsNotSuitable(string text, string? voiceId)
    {
        using var service = CreateService();

        await service.SpeakAsync(text, voiceId);

        Assert.EndsWith($": {text}", Assert.Single(_player.Waiting));
        Assert.StartsWith("windows/", _player.Waiting[0]);
    }

    [Fact]
    public async Task SpeakAsync_ContinuesWithWindowsVoiceWhenKokoroFails()
    {
        using var service = CreateService();
        var errors = new List<string>();
        service.EngineFailed += errors.Add;
        _kokoro.Fails = text => text == SecondSentence;

        await service.SpeakAsync($"{FirstSentence} {SecondSentence} {FirstSentence}", null);

        Assert.Equal(["kokoro", "windows", "windows"], _player.Waiting.Select(item => item.Split('/')[0]));
        Assert.Equal([nameof(InvalidOperationException)], errors);
    }

    [Fact]
    public async Task SpeakAsync_DoesNotThrowWhenBothEnginesFail()
    {
        using var service = CreateService();
        _kokoro.Fails = _ => true;
        _windows.Fails = _ => true;

        await service.SpeakAsync(FirstSentence, null);

        Assert.Empty(_player.Waiting);
    }

    [Fact]
    public async Task SpeakAsync_NewTextReplacesOldText()
    {
        using var service = CreateService();
        _kokoro.Block = new TaskCompletionSource();
        var first = service.SpeakAsync(FirstSentence, null);
        await _kokoro.Started.Task.WaitAsync(TimeSpan.FromSeconds(10));

        var second = service.SpeakAsync(SecondSentence, null);
        _kokoro.Block.SetResult();
        await Task.WhenAll(first, second).WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal([$"kokoro/bm_fable: {SecondSentence}"], _player.Waiting);
    }

    [Fact]
    public async Task Stop_RemovesSpeechThatIsPlayingAndPrepared()
    {
        using var service = CreateService();
        await service.SpeakAsync(FirstSentence, null);
        _kokoro.Block = new TaskCompletionSource();
        _kokoro.Started = new TaskCompletionSource();
        var speaking = service.SpeakAsync(SecondSentence, null);
        await _kokoro.Started.Task.WaitAsync(TimeSpan.FromSeconds(10));

        service.Stop();
        _kokoro.Block.SetResult();
        await speaking.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Empty(_player.Waiting);
    }

    [Fact]
    public async Task Kokoro_IsUnloadedOnlyAfterTheIdleTime()
    {
        using var service = CreateService();
        await service.SpeakAsync(FirstSentence, null);

        _time.Advance(TimeSpan.FromMinutes(1.9));
        var unloadsBefore = _kokoro.UnloadCount;
        _time.Advance(TimeSpan.FromMinutes(0.2));

        Assert.Equal(0, unloadsBefore);
        Assert.Equal(1, _kokoro.UnloadCount);
    }

    [Fact]
    public async Task Kokoro_IsNotUnloadedWhileItIsInUse()
    {
        using var service = CreateService();
        await service.SpeakAsync(FirstSentence, null);
        _kokoro.Block = new TaskCompletionSource();
        _kokoro.Started = new TaskCompletionSource();
        var speaking = service.SpeakAsync(SecondSentence, null);
        await _kokoro.Started.Task.WaitAsync(TimeSpan.FromSeconds(10));

        _time.Advance(TimeSpan.FromMinutes(3));
        var unloadsDuringSpeech = _kokoro.UnloadCount;
        _kokoro.Block.SetResult();
        await speaking.WaitAsync(TimeSpan.FromSeconds(10));
        _time.Advance(TimeSpan.FromMinutes(3));

        Assert.Equal(0, unloadsDuringSpeech);
        Assert.Equal(1, _kokoro.UnloadCount);
    }

    sealed class FakeEngine(string name) : ISpeechEngine
    {
        public Func<string, bool> Fails { get; set; } = _ => false;
        public TaskCompletionSource? Block { get; set; }
        public TaskCompletionSource Started { get; set; } = new();
        public int UnloadCount { get; private set; }

        public async Task<byte[]> SynthesizeAsync(string text, string voiceId, CancellationToken cancellationToken)
        {
            Started.TrySetResult();
            if (Block is not null) await Block.Task;
            if (Fails(text)) throw new InvalidOperationException("The engine failed.");
            return Encoding.UTF8.GetBytes($"{name}/{voiceId}: {text}");
        }

        public void Unload() => UnloadCount++;
        public void Dispose() { }
    }

    sealed class FakePlayer : ISpeechPlayer
    {
        public List<string> Waiting { get; } = [];
        public void Enqueue(byte[] wav) => Waiting.Add(Encoding.UTF8.GetString(wav));
        public void Stop() => Waiting.Clear();
        public void Dispose() { }
    }

    sealed class ManualTimeProvider : TimeProvider
    {
        TimeSpan _now;
        ManualTimer? _timer;

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) =>
            _timer = new ManualTimer(this, callback);

        public void Advance(TimeSpan time)
        {
            _now += time;
            _timer?.FireIfDue();
        }

        sealed class ManualTimer(ManualTimeProvider owner, TimerCallback callback) : ITimer
        {
            TimeSpan? _due;

            public bool Change(TimeSpan dueTime, TimeSpan period)
            {
                _due = dueTime == Timeout.InfiniteTimeSpan ? null : owner._now + dueTime;
                return true;
            }

            public void FireIfDue()
            {
                if (_due is not { } due || owner._now < due) return;
                _due = null;
                callback(null);
            }

            public void Dispose() => _due = null;
            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }
}
