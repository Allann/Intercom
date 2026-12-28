# Use a local neural voice for spoken chat

Intercom reads chat messages aloud with the Kokoro-82M neural voice, which runs fully on the receiving PC, because it sounds more natural than the default Windows voice and keeps conversation text off the network. The model and its English voices are part of the installer, so spoken chat works without an internet connection. The default voice is Fable (`bm_fable`); the user can select another voice in Settings.

The Windows voice remains the fallback. Intercom uses it when Kokoro fails, when the text has letters that are not Latin, and when the user selects it.

## Considered options

- **Kokoro through KokoroSharp (selected).** The model and voices have the Apache 2.0 license, and the library has the MIT license. One model of 156 MB serves all voices.
- **Piper.** It needs less memory and supports many more languages. But its maintained version has the GPL-3.0 license, its original MIT version is archived, each voice has its own license, and each voice is a separate model of 60 MB or more. Piper is the better choice if Intercom must support PCs with little memory, or languages other than English.
- **Windows voices only.** They need no added files, but the default voices sound less natural.
- **A cloud voice.** This would send conversation content out of the household.

## Consequences

- The installer grows from about 11 MB to about 250 MB.
- The app uses several hundred megabytes more memory while the model is loaded. Intercom loads the model for the first message and unloads it after two minutes without speech.
- The model is too large for Git. The first build downloads it and checks its SHA-256 hash.
- KokoroSharp has a small community. The `ISpeechEngine` interface keeps it out of the rest of the app, so that another engine can replace it.
- ADR-0005 also applies to speech: diagnostic logs contain only the type or code of an error, not the text.
