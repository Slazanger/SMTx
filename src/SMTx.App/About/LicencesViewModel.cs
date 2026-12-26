using CommunityToolkit.Mvvm.ComponentModel;
using SMTx.App.Panels;
using SMTx.App.Resources;

namespace SMTx.App.About;

/// <summary>A part of the app and its licence.</summary>
public sealed class LicenceItem(string name, string licence, Func<string> text)
{
    public string Name => name;

    public string Licence => licence;

    /// <summary>Read when it is first shown, because some are long.</summary>
    public string Text => field ??= text();
}

/// <summary>The licences of everything in the app.</summary>
public sealed partial class LicencesViewModel : PanelViewModel
{
    public const string PanelId = "licences";

    public LicencesViewModel(string id)
        : base(id)
    {
        var notices = new Notices(Read);
        Licences =
        [
            new(Strings.AppName, "MIT", () => Read("LICENSE").ReplaceLineEndings("\n")),
            .. notices.Components.Select(component => new LicenceItem(component.Name, component.Licence, () => notices.TextOf(component))),
        ];
        Licence = Licences[0];
    }

    public static PanelInfo Info() => new(PanelId, () => Strings.AboutLicences, Icons.Licences, id => new LicencesViewModel(id));

    public IReadOnlyList<LicenceItem> Licences { get; }

    [ObservableProperty]
    public partial LicenceItem Licence { get; set; }

    /// <summary>A text from the "licences" folder, or the licence of the app itself. They are compiled in.</summary>
    internal static string Read(string name)
    {
        using var stream = typeof(LicencesViewModel).Assembly.GetManifestResourceStream($"licences/{name}") ?? throw new FileNotFoundException($"The app was built without licences/{name}.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
