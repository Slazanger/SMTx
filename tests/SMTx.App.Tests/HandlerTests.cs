using System.Collections;
using System.Reflection;
using SMTx.App.Diagnostics;
using SMTx.App.Live;
using SMTx.App.Overlay;
using SMTx.App.Panels;
using SMTx.App.Shell;
using SMTx.App.Tests.Live;
using SMTx.App.Tests.World;

namespace SMTx.App.Tests;

/// <summary>
/// The services outlive the shell, which is recreated for another language. Anything that does not unsubscribe from an event stays in memory and keeps working unseen.
/// </summary>
public sealed class HandlerTests
{
    private const BindingFlags Own = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    [Fact]
    public void Nothing_of_a_shell_is_left_once_it_is_gone()
    {
        using var session = new LiveSession(FakeNewEden.Make());
        Check(session.App);
    }

    [Fact]
    public void Nothing_of_the_shell_for_small_screens_is_left_once_it_is_gone()
    {
        using var log = new AppLog(TimeProvider.System, new LogPrivacy(null));
        Check(new TestApp(platform: Platform.Nothing with { IsCompanion = true, Log = log }, web: FakeNewEden.Make()));
    }

    [Fact]
    public void Nothing_of_an_overlay_is_left_once_it_is_closed()
    {
        using var session = new LiveSession();
        var overlays = session.App.Overlays!;
        OpenAndClose();
        var before = HandlersOf(session.App);
        OpenAndClose();
        Assert.Equal(before, HandlersOf(session.App));

        void OpenAndClose()
        {
            var closed = HandlersOf(session.App);
            overlays.Show(OverlayService.Active);
            Assert.True(HandlersOf(session.App).Count > closed.Count);
            overlays.Close(OverlayService.Active);
        }
    }

    private static void Check(TestApp app)
    {
        // The first shell creates the objects that the services keep, such as the second map.
        app.Shell.Dispose();
        var used = Used();
        Use(app);
        var before = HandlersOf(app);

        Use(app);

        Assert.Equal(before, HandlersOf(app));
        Assert.Equal(used, Used());

        // The data requested from the internet. The services need some of it themselves.
        List<WorldParts> Used() => [.. Enum.GetValues<WorldParts>().Where(app.World.IsUsed)];
    }

    /// <summary>Creates a shell, opens everything in it, and disposes of it.</summary>
    private static void Use(TestApp app)
    {
        int without = HandlersOf(app).Count;
        var shell = new ShellViewModel(app.App, app.Updates);
        List<PanelViewModel> all =
        [
            .. shell.Panels.Available.SelectMany(panel => panel.CanHaveSeveral ? new[] { panel.Id, panel.Id + "-2" } : [panel.Id]).Select(id => shell.Panels.Find(id)!.Content),
            .. shell.Options.Tabs.Select(tab => shell.Options.Find(tab.Id)!),
        ];
        all.ForEach(panel => panel.Appear(true));
        shell.Characters.Open(null);
        app.Navigation.Select(TestApp.Jita);
        app.Time.Advance(2);
        Assert.True(HandlersOf(app).Count > without + all.Count, "The handlers of the panels were not found.");

        shell.Dispose();
    }

    /// <summary>Every handler of every event of the services, listed as the event and its subscriber.</summary>
    private static List<string> HandlersOf(TestApp app)
    {
        var seen = new HashSet<object>(ReferenceEqualityComparer.Instance);
        var handlers = new List<string>();
        var open = new Stack<object>([app.App, app.Updates]);
        while (open.TryPop(out object? found))
        {
            if (!seen.Add(found))
            {
                continue;
            }

            for (var type = found.GetType(); type is not null && type != typeof(object); type = type.BaseType)
            {
                foreach (var field in type.GetFields(Own))
                {
                    object? value = field.GetValue(found);
                    if (value is Delegate all)
                    {
                        if (type.GetEvent(field.Name, Own) is not null)
                        {
                            handlers.AddRange(all.GetInvocationList().Select(one => $"{found.GetType().Name}.{field.Name}: {one.Method.DeclaringType?.FullName}.{one.Method.Name}"));
                        }
                    }
                    else if (IsService(value))
                    {
                        open.Push(value!);
                    }
                    else if (value is IDictionary entries and { Count: < 100 })
                    {
                        Push(entries.Values);
                    }
                    else if (value is ICollection { Count: < 100 } several and not Array)
                    {
                        Push(several);
                    }
                }
            }
        }

        handlers.Sort(StringComparer.Ordinal);
        return handlers;

        void Push(IEnumerable several)
        {
            foreach (object? one in several)
            {
                if (IsService(one))
                {
                    open.Push(one!);
                }
            }
        }

        // Parts of the app itself, not the data in it or the test doubles.
        static bool IsService(object? value) => value?.GetType() is { IsClass: true, Namespace: { } name }
            && !name.StartsWith("SMTx.App.Tests", StringComparison.Ordinal) && (name.StartsWith("SMTx.App", StringComparison.Ordinal) || name.StartsWith("SMTx.Eve", StringComparison.Ordinal) || name == "SMTx.Map");
    }
}
