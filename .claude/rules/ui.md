---
paths:
  - "src/SMTx.App/**"
  - "src/SMTx.Desktop/**"
  - "**/*.axaml"
---

# UI (Avalonia 12)

Most Avalonia examples online are for version 11. When unsure, check the
[version 12 breaking changes](https://docs.avaloniaui.net/docs/avalonia12-breaking-changes).

- Bindings are compiled by default: set `x:DataType`. Do not turn compiled bindings off to fix an error.
- `Window.WindowDecorations`, not `SystemDecorations`. `ExtendClientAreaChromeHints` is gone.
- Clipboard: `TryGetTextAsync` and `DataTransfer`, not `GetTextAsync` and `DataObject`.
- `Avalonia.Diagnostics` is replaced by `AvaloniaUI.DiagnosticsSupport`.
- View models use CommunityToolkit.Mvvm, know nothing about views, and never do HTTP or file access themselves.
- One view model per panel. `SMTx_old` put sign-in, camera, characters and tabs into one 1,100-line class.
- Services raise changes on any thread; view models marshal to the UI thread. Batch bursts (intel, kills).
- Every string the user sees comes from resources, in every language of `AppLanguage`: add it to `Strings.resx` and to each `Strings.<code>.resx`. The build makes the property of `Strings`, and a test fails
  if one is missing. The wording follows `eve-terms.md`, `language.md` and `glossary.md`.
- German and Russian texts are long, and text goes up to twice its size: let it wrap.
- `Strings` are read when a view is made. A language change makes a new `ShellViewModel`, so nothing in it may outlive it: a
  panel that listens to `Navigation`, `MapWorkspace` or `SettingsService` stops doing so through `OnDispose`.
- Never signal something by colour alone.
- Colours of the app come from `Theme/Tokens.axaml` through `DynamicResource`, and heights that differ for touch or compact lists come from `ThemeApplier`. A view never defines its own colours. Colours that carry meaning in EVE,
  such as security and standings, stay the same in every theme.

## Panels and layouts

Desktop uses docking; other devices use fixed layouts with the same panels. Reasons are in decision 0003.

- A panel declares its ID, name, icon, needed capabilities and whether it suits a small screen. It never knows where it is placed.
- Only the docking layout may reference Dock.Avalonia types.
- To move the player somewhere, ask for the action ("show this system") through the navigation service. Do not reach into another panel.
- Panels that suit a small screen must work at phone width. Check them in a resized window.
- Hover and right-click are only shortcuts. The same action must be reachable by tap.

## Capabilities

- Check `OperatingSystem.Is...()` only in entry-point projects. Views ask whether a capability is available
  (for example `IOverlayService.SupportsClickThrough`) and hide what is not.
