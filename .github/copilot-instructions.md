# Copilot Instructions for WinUI Gallery

## Build and Test

**Solution:** Open `WinUIGallery.slnx` in Visual Studio 2026. Set `WinUIGallery` as the startup project.

### Build and run with WinApp CLI

Agents should build, launch, and verify the app with [WinApp CLI](https://github.com/microsoft/WinAppCli) (`winapp`). Install it with `winget install --id Microsoft.WinAppCli --exact --source winget` and turn on Developer Mode.

```powershell
# Build, register the Debug package, and launch; prints the app's PID
winapp run WinUIGallery\WinUIGallery.csproj --detach

# Relaunch without rebuilding
winapp run WinUIGallery\WinUIGallery.csproj --no-build --detach

# Run without package identity, leaving any registered Debug package alone
winapp run WinUIGallery\WinUIGallery.csproj -c Debug-Unpackaged --detach
```

- `--detach` returns right away, attaches DevTools, and prints the PID. Pass it as `-a <pid>` to `winapp ui`, `winapp devtools`, and `winapp perf`.
- A clean build takes several minutes. If DevTools times out while the app starts, run `winapp devtools attach --pid <pid>`.
- Only one copy of the Debug package (`Microsoft.WinUI3ControlsGallery.Debug`) can be registered per machine, so a packaged `winapp run` replaces one registered from another worktree. Use `-c Debug-Unpackaged` to keep it. To give the registration back, run `Remove-AppxPackage <PackageFullName> -PreserveApplicationData`, then `Add-AppxPackage -Register <other worktree's AppX folder>\AppxManifest.xml`. Don't use `--unique-identity`; it doesn't support apps that register a protocol, and the Gallery registers `winui3gallerydev`.

### Other build and test commands

```powershell
# Restore and build
dotnet restore WinUIGallery.slnx
msbuild WinUIGallery.slnx /p:Configuration=Debug /p:Platform=x64

# Run unit tests
dotnet test tests\WinUIGallery.UnitTests\WinUIGallery.UnitTests.csproj

# Run a single unit test
dotnet test tests\WinUIGallery.UnitTests\WinUIGallery.UnitTests.csproj --filter "FullyQualifiedName~TestMethodName"

# UI tests require the app to be running; use Appium + WinAppDriver
dotnet test tests\WinUIGallery.UITests\WinUIGallery.UITests.csproj
```

Build configurations: Debug, Release, Preview, Stable, Store, Sideload, Debug-Unpackaged. Platforms: x86, x64, ARM64.

### Verify UI changes

A passing build isn't enough for UI changes. Launch the app with `winapp run`, open the page, and check it in the running app.

```powershell
# Open a control page: expand its navigation group (group UniqueId), then select the item by title
winapp ui invoke BasicInput -a <pid>
winapp ui invoke Button --type ListItem -a <pid>

# Interact and capture with UI Automation
winapp ui inspect -a <pid> --interactive       # interactive elements and their AutomationIds
winapp ui invoke Button1 -a <pid>              # click or toggle by AutomationId or x:Name
winapp ui get-value Control1Output -a <pid>    # read a value or text
winapp ui screenshot -a <pid> -o page.png      # whole window; add an element to capture only it
winapp ui invoke ThemeButton -a <pid>          # switch the page's examples between light and dark

# Inspect the live XAML
winapp devtools search Button1 -a <pid>                    # or --of-type TextBlock --with "Text*=Item"
winapp devtools inspect Example1 --depth 2 -a <pid>        # visual tree under an element
winapp devtools get-property Button1 IsEnabled -a <pid>    # value and where it comes from
winapp devtools diagnose-binding <selector> Text -a <pid>  # {Binding} path, source, and value
winapp devtools set-property Button1 Content "Test" -a <pid>  # try a value live; not saved to source
```

- `diagnose-binding` reports `{Binding}` only; `x:Bind` is compiled and shows as unavailable.
- With the packaged Debug build, `Start-Process "winui3gallerydev://item/<UniqueId>"` also opens a page, but it starts a new instance without DevTools or XAML source information. Run `winapp devtools attach --pid <pid>` on that instance, and close old instances first.
- For performance work, add `--profile <empty folder>` to `winapp run` (or use `winapp perf start -a <pid> --output <empty folder>` and `winapp perf stop <capture id>` around an interaction), then run `winapp perf analyze <folder>` for parsing, layout, and render timings.

## Architecture

This is a **WinUI 3 / Windows App SDK** gallery app that demonstrates controls, styles, and design patterns. It is a companion to the Fluent Design guidelines.

### Project structure

- **WinUIGallery** — Main app (XAML + C#, .NET 10, `net10.0-windows10.0.22621.0`)
- **WinUIGallery.SourceGenerator** — Incremental source generator that reads `ControlInfoData.json` at compile time and emits `SamplesNavigationPageMappings.cs` to map control IDs → page types
- **tests/WinUIGallery.UnitTests** — MSTest v3 unit tests (runs in WinUI context)
- **tests/WinUIGallery.UITests** — MSTest + Appium UI automation tests with Axe.Windows accessibility checks

### Data flow

1. `Samples/Data/ControlInfoData.json` defines all control entries grouped by category (Fundamentals, Design, Accessibility, etc.). Each item has `UniqueId`, `Title`, `Description`, `Docs`, `IsNew`/`IsUpdated`/`IsPreview` flags.
2. The **source generator** reads this JSON at build time and generates a mapping from `UniqueId` → XAML page type (e.g., `"Button"` → `typeof(ButtonPage)`).
3. At runtime, `ControlInfoDataSource` loads and deserializes the JSON, then uses the generated mappings to wire up navigation.
4. `App.xaml.cs` initializes data sources, populates NavigationView, and handles protocol activation for deep-linking to specific controls.

### Control pages

Each control demo lives in its own folder under `Samples/{UniqueId}/` (e.g., `Samples/Button/`, `Samples/CheckBox/`). The folder name **must match** the control's `UniqueId` from `ControlInfoData.json` — this convention is used to generate GitHub source links and resolve sample code files at runtime. Each folder contains:

- `{ControlName}Page.xaml` + `.xaml.cs` — the control demo page
- `*.txt` — XAML/C# code snippets displayed in the gallery UI

Pages use the `ControlExample` custom control to show interactive demos:

```xml
<controls:ControlExample HeaderText="A basic button">
    <controls:ControlExample.Example>
        <Button Content="Click me" Click="Button_Click" />
    </controls:ControlExample.Example>
    <controls:ControlExample.Options>
        <CheckBox Content="Toggle something" />
    </controls:ControlExample.Options>
    <controls:ControlExample.Xaml>
        <x:String>$(XamlSnippet)</x:String>
    </controls:ControlExample.Xaml>
    <controls:ControlExample.Substitutions>
        <controls:ControlExampleSubstitution Key="XamlSnippet" Value="{x:Bind ...}" />
    </controls:ControlExample.Substitutions>
</controls:ControlExample>
```

`ControlExample` exposes: `Example`, `Output`, `Options`, `Xaml`/`XamlSource`, `CSharp`/`CSharpSource`, and `Substitutions` for dynamic `$(Key)` replacements in displayed code.

## Adding a New Control Page

1. Add the control entry to `SampleSupport/Data/ControlInfoData.json` with a unique `UniqueId` matching the page class name (without `Page` suffix).
2. Create a folder `Samples/{UniqueId}/` and add `{ControlName}Page.xaml` and `.xaml.cs` using the `ControlExample` pattern above. The folder name **must** match the `UniqueId` exactly.
3. The source generator auto-maps the `UniqueId` to the page type — no manual registration needed.
4. Add any code snippets as `.txt` files in the same `Samples/{UniqueId}/` folder. They are automatically included in the build as content.
5. Regenerate the sample index and commit the result:

```powershell
dotnet run --project tools/CatalogExporter -- generate
```

`catalog/windows-samples.json` is a checked-in file that other tools consume, and CI fails if it does not match the current samples. Run this whenever you add, rename, remove, or edit a control page or a snippet `.txt`.

## Accessibility

All new UI must be accessible. The project enforces this through automated Axe.Windows scans that run against every control page in the UI test suite.

- **Set `AutomationProperties.Name`** on all interactive controls (buttons, text boxes, sliders, toggles) so screen readers can announce them.
- **Use `AutomationProperties.HeadingLevel`** (`Level2`, `Level3`) on section headers for semantic navigation.
- **Hide decorative elements** from the accessibility tree with `AutomationProperties.AccessibilityView="Raw"`.
- **Support keyboard navigation** — ensure all interactive elements are reachable via Tab and operable via Enter/Space.
- **Meet WCAG color contrast requirements** — the gallery includes a color contrast checker page as a reference.
- New control pages are automatically picked up by `AxeScanAllTests` which navigates to every page and asserts zero accessibility violations.

## Documentation Reference

When looking up API references, control usage, or platform guidance, use the Microsoft Learn MCP server at `https://learn.microsoft.com/en-us/training/support/mcp`. This covers all Windows developer documentation. This project is **WinUI 3 / Windows App SDK** — always prefer WinUI 3 docs over WPF, MAUI, or UWP equivalents.

Key reference repositories:

- **[microsoft/microsoft-ui-xaml](https://github.com/microsoft/microsoft-ui-xaml)** — WinUI 3 source code (controls, theming, input handling)
- **[microsoft/WindowsAppSDK](https://github.com/microsoft/WindowsAppSDK)** — Windows App SDK (app lifecycle, windowing, deployment)
- **[microsoft/WindowsAppSDK-Samples](https://github.com/microsoft/WindowsAppSDK-Samples)** — Official samples demonstrating Windows App SDK features
- **[microsoft/ai-dev-gallery](https://github.com/microsoft/ai-dev-gallery)** — AI Dev Gallery, a WinUI 3 app showcasing on-device AI models and APIs

## Conventions

- **File-scoped namespaces** are enforced (`csharp_style_namespace_declarations = file_scoped`, severity: warning).
- **File headers** are required: `// Copyright (c) Microsoft Corporation. All rights reserved.` / `// Licensed under the MIT License.`
- **No `var` for built-in types** — use explicit types (`csharp_style_var_for_built_in_types = false`).
- **No `this.` qualifier** — access members directly without `this.`.
- **Allman brace style** — opening braces on their own line (`csharp_new_line_before_open_brace = all`).
- **4-space indentation**, CRLF line endings, no final newline.
- **Pattern matching** preferred over `as`/`is` with null checks.
- **Accessibility modifiers** required on all non-interface members.
- **PascalCase** for types, methods, and properties. Interfaces prefixed with `I`.
- **JSON serialization** uses `System.Text.Json` with source generators (`[JsonSerializable]`), not Newtonsoft.
- **XAML namespaces**: `xmlns:controls="using:WinUIGallery.Controls"` for custom controls.
- Pages inherit from `ItemsPageBase` (which implements `INotifyPropertyChanged`) when they need data binding to control info items.
