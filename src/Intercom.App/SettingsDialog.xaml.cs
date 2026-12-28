using Microsoft.UI.Xaml.Controls;
using Intercom.Audio;
using Intercom.App.Audio;
using Intercom.Chat;
using Intercom.Diagnostics;
using Intercom.Speech;
namespace Intercom.App;

public sealed partial class SettingsDialog : ContentDialog
{
    bool _loading;
    readonly Action? _testSpeaker;
    readonly SpeechService? _speech;
    readonly ChatTtsSettingsStore? _speechSettings;

    public SettingsDialog(Action? testSpeaker = null, SpeechService? speech = null, ChatTtsSettingsStore? speechSettings = null)
    {
        InitializeComponent();
        _testSpeaker = testSpeaker;
        _speech = speech;
        _speechSettings = speechSettings;
        TestSpeakerButton.IsEnabled = testSpeaker is not null;
        _loading = true;
        var configured = AudioMeasurementSettings.Load().ToConfigValue();
        AudioMeasurementProfileCombo.SelectedItem = AudioMeasurementProfileCombo.Items
            .OfType<ComboBoxItem>().First(item => (string)item.Tag == configured);
        SpeechVoiceCombo.ItemsSource = SpeechVoice.All;
        SpeechVoiceCombo.SelectedItem = SpeechVoice.FindOrDefault(speechSettings?.SelectedVoiceId);
        _loading = false;
    }

    async void OnOpenMicrophoneSettingsClick(object sender, Microsoft.UI.Xaml.RoutedEventArgs e) =>
        await Windows.System.Launcher.LaunchUriAsync(new Uri("ms-settings:sound-defaultinputproperties"));

    async void OnOpenSpeakerSettingsClick(object sender, Microsoft.UI.Xaml.RoutedEventArgs e) =>
        await Windows.System.Launcher.LaunchUriAsync(new Uri("ms-settings:sound-defaultoutputproperties"));

    void OnTestSpeakerClick(object sender, Microsoft.UI.Xaml.RoutedEventArgs e) => _testSpeaker?.Invoke();

    void OnSpeechVoiceChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || SpeechVoiceCombo.SelectedItem is not SpeechVoice voice) return;
        _speechSettings?.SetSelectedVoiceId(voice.Id);
    }

    void OnPreviewSpeechClick(object sender, Microsoft.UI.Xaml.RoutedEventArgs e) =>
        _ = _speech?.SpeakAsync("Hi, dinner is ready. This is how I read your messages.", _speechSettings?.SelectedVoiceId);

    void OnStopSpeechClick(object sender, Microsoft.UI.Xaml.RoutedEventArgs e) => _speech?.Stop();

    async void OnAudioLifecycleTestClick(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
    {
        AudioLifecycleTestButton.IsEnabled = false;
        AudioLifecycleTestStatus.Text = "Starting audio lifecycle test…";
        var progress = new Progress<AudioLifecycleProgress>(update =>
            AudioLifecycleTestStatus.Text =
                $"Completed {update.CompletedCycles} of {AudioLifecycleSoakTest.CycleCount} cycles… " +
                $"{update.Resources.PrivateMemory / 1024d / 1024d:0.0} MB private, " +
                $"{update.Resources.ManagedMemory / 1024d / 1024d:0.0} MB managed, " +
                $"{update.Resources.Handles} handles.\n" +
                $"Input: {update.InputDevice}\nOutput: {update.OutputDevice}");
        try
        {
            var result = await AudioLifecycleSoakTest.RunAsync(progress);
            AudioLifecycleTestStatus.Text = result.Summary;
            DiagnosticLog.Current.Info("audio.lifecycle-soak-complete", result.Summary);
        }
        catch (Exception ex)
        {
            AudioLifecycleTestStatus.Text = $"Test failed: {ex.Message}";
            DiagnosticLog.Current.Error("audio.lifecycle-soak-failed", AudioLifecycleTestStatus.Text, ex);
        }
        finally
        {
            AudioLifecycleTestButton.IsEnabled = true;
        }
    }

    void OnAudioMeasurementProfileChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || AudioMeasurementProfileCombo.SelectedItem is not ComboBoxItem { Tag: string profile }) return;
        AudioMeasurementSettings.Save(AudioMeasurementProfileParser.Parse(profile));
    }
}
