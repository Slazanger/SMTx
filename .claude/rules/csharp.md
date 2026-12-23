---
paths:
  - "**/*.cs"
  - "**/*.csproj"
  - "**/Directory.*.props"
---

# C#

- Target `net10.0`. Nullable enabled, warnings as errors, file-scoped namespaces. Versions live in `Directory.Packages.props`.
- Domain data is immutable (`record`, `readonly record struct`, `FrozenDictionary`). Strongly typed IDs: `SystemId`, `RegionId`, `CharacterId`.
- `System.Text.Json` with source generation. No Newtonsoft.Json, no `XmlSerializer`: reflection breaks trimming on mobile and browser.
- Pass `CancellationToken` through every async call. No `async void` outside event handlers, no `.Result` or `.Wait()`.
- Never swallow an exception silently. SMT has empty `catch { }` blocks around ESI calls; log here, and show the user when data is stale.
- Parse and format with `CultureInfo.InvariantCulture` for anything that is not shown to the user.
- Build paths with `Path.Combine`. macOS and Linux are case-sensitive or may be.
