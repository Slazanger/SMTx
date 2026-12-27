using System.Globalization;
using SMTx.App;

namespace SMTx.Browser;

internal sealed class BrowserSoundPlayer : ISoundPlayer
{
    public void Play(byte[] wav) => Page.Play(wav);
}

/// <summary>Speaks with the voices that the browser has.</summary>
internal sealed class BrowserSpeaker : ISpeaker
{
    public bool Speak(string text, double volume, CultureInfo language) => Page.Speak(text, volume, language.Name);
}
