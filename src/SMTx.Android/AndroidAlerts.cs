using System.Globalization;
using Android.Content;
using Android.Media;
using Android.OS;
using Android.Speech.Tts;
using SMTx.App;
using Trace = System.Diagnostics.Trace;

namespace SMTx.Android;

/// <summary>Plays sounds at the phone's media volume.</summary>
internal sealed class AndroidSoundPlayer : ISoundPlayer
{
    private MediaPlayer? _player;

    public void Play(byte[] wav)
    {
        _player?.Release();
        _player = null;
        var player = new MediaPlayer();
        try
        {
            player.SetDataSource(new Sound(wav));
            player.Prepare();
            player.Start();
            _player = player;
        }
        catch (Exception error) when (error is Java.Lang.Exception or IOException or InvalidOperationException)
        {
            Trace.TraceWarning($"Cannot play a sound: {error.Message}");
            player.Release();
        }
    }

    private sealed class Sound(byte[] wav) : MediaDataSource
    {
        public override long Size => wav.Length;

        public override int ReadAt(long position, byte[]? buffer, int offset, int size)
        {
            int count = (int)Math.Min(size, wav.Length - position);
            if (count <= 0 || buffer is null)
            {
                return -1;
            }

            Array.Copy(wav, position, buffer, offset, count);
            return count;
        }

        public override void Close()
        {
        }
    }
}

/// <summary>Speaks with the voice that the player chose for the phone. Only started when there is a first text to speak.</summary>
internal sealed class AndroidSpeaker(Context context) : ISpeaker
{
    private Voice? _voice;

    public bool Speak(string text, double volume, CultureInfo language)
    {
        _voice ??= new Voice(context);
        return _voice.Speak(text, (float)volume, language);
    }

    private sealed class Voice : Java.Lang.Object, TextToSpeech.IOnInitListener
    {
        private readonly TextToSpeech _speech;
        private bool? _works;
        private Action? _first;

        public Voice(Context context) => _speech = new TextToSpeech(context, this);

        /// <summary>Android calls this when the voice is ready, which takes a moment.</summary>
        public void OnInit(OperationResult status)
        {
            _works = status == OperationResult.Success;
            if (_works == true)
            {
                _first?.Invoke();
            }
            else
            {
                Trace.TraceWarning($"This phone has no voice: {status}");
            }

            _first = null;
        }

        public bool Speak(string text, float volume, CultureInfo language)
        {
            if (_works is null)
            {
                _first = () => TrySpeak(text, volume, language);
                return true;
            }

            return _works == true && TrySpeak(text, volume, language);
        }

        private bool TrySpeak(string text, float volume, CultureInfo language)
        {
            if (_speech.SetLanguage(Java.Util.Locale.ForLanguageTag(language.Name)) is LanguageAvailableResult.MissingData or LanguageAvailableResult.NotSupported)
            {
                Trace.TraceWarning($"This phone has no voice for {language.Name}.");
                return false;
            }

            using var options = new Bundle();
            options.PutFloat(TextToSpeech.Engine.KeyParamVolume, volume);
            return _speech.Speak(text, QueueMode.Flush, options, "smtx") == OperationResult.Success;
        }
    }
}
