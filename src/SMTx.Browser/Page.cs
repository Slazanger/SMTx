using System.Runtime.InteropServices.JavaScript;

namespace SMTx.Browser;

/// <summary>The functions that smtx.js provides to the app. Each throws a <see cref="JSException"/> if the browser refuses.</summary>
internal static partial class Page
{
    public static Task LoadAsync() => JSHost.ImportAsync(Module, "../smtx.js"); // relative to the .NET folder

    private const string Module = "smtx";

    [JSImport("beTheOnlyOne", Module)]
    public static partial Task<bool> ClaimSingleInstanceAsync();

    [JSImport("loadFiles", Module)]
    public static partial Task<string> LoadFilesAsync();

    [JSImport("saveFile", Module)]
    public static partial Task SaveFileAsync(string name, string text);

    [JSImport("deleteFile", Module)]
    public static partial Task DeleteFileAsync(string name);

    [JSImport("canKeepSecrets", Module)]
    public static partial bool CanKeepSecrets();

    [JSImport("saveSecret", Module)]
    public static partial Task SaveSecretAsync(string name, string text);

    [JSImport("loadSecret", Module)]
    public static partial Task<string?> LoadSecretAsync(string name);

    [JSImport("deleteSecret", Module)]
    public static partial Task DeleteSecretAsync(string name);

    [JSImport("callbackAddress", Module)]
    public static partial string CallbackAddress();

    /// <param name="arrived">Receives the address that EVE sent the browser to, and returns the text to show there.</param>
    [JSImport("listenForSignIn", Module)]
    public static partial void ListenForSignIn([JSMarshalAs<JSType.Function<JSType.String, JSType.String>>] Func<string, string> arrived);

    [JSImport("reload", Module)]
    public static partial void Reload();

    [JSImport("play", Module)]
    public static partial void Play(byte[] wav);

    [JSImport("speak", Module)]
    public static partial bool Speak(string text, double volume, string language);
}
