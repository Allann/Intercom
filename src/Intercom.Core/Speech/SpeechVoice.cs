namespace Intercom.Speech;

/// <summary>A voice that the user can select. <see cref="Id"/> is stable and
/// is stored in the settings.</summary>
public sealed record SpeechVoice(string Id, string Name)
{
    public const string DefaultId = "bm_fable";

    /// <summary>The default voice of Windows. It needs much less memory.</summary>
    public const string WindowsId = "windows";

    static readonly (string Prefix, string Description, string Names)[] KokoroVoices =
    [
        ("bm", "British man", "fable daniel george lewis"),
        ("bf", "British woman", "alice emma isabella lily"),
        ("am", "American man", "adam echo eric fenrir liam michael onyx puck santa"),
        ("af", "American woman", "alloy aoede bella heart jessica kore nicole nova river sarah sky"),
    ];

    public static IReadOnlyList<SpeechVoice> All { get; } = KokoroVoices
        .SelectMany(group => group.Names.Split(' '), (group, name) =>
            new SpeechVoice($"{group.Prefix}_{name}", $"{char.ToUpperInvariant(name[0])}{name[1..]} · {group.Description}"))
        .Append(new SpeechVoice(WindowsId, "Windows voice · uses less memory"))
        .ToArray();

    /// <summary>An unknown voice, for example from an older version, gives the default voice.</summary>
    public static SpeechVoice FindOrDefault(string? id) =>
        All.FirstOrDefault(voice => voice.Id == id) ?? All.First(voice => voice.Id == DefaultId);
}
