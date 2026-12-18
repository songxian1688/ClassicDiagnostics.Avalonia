<div align="center">

<h1>ClassicDiagnostics.Avalonia</h1>

**Bringing the classic F12 DevTools back to Avalonia 12+**

<p align="center">
  <a href="https://www.nuget.org/packages/ClassicDiagnostics.Avalonia"><img src="https://img.shields.io/nuget/v/ClassicDiagnostics.Avalonia.svg?style=flat-square" alt="NuGet"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/License-MIT-blue.svg?style=flat-square" alt="License"></a>
</p>

</div>

<br/>

## 👋 Introduction

With the release of Avalonia 12, the beloved open-source F12 DevTools ([Avalonia.Diagnostics](https://github.com/AvaloniaUI/Avalonia.Diagnostics)) has been retired and replaced by the highly advanced, commercial [Avalonia Accelerate](https://avaloniaui.net/Accelerate) suite. 

While the new Accelerate tools are incredibly powerful and represent the future of Avalonia development, we recognize that some developers and small projects still rely on the classic, lightweight, and offline DevTools for basic UI profiling. `ClassicDiagnostics.Avalonia` is a community-maintained migration of the Avalonia 11 `Avalonia.Diagnostics` codebase, adapted to run seamlessly on Avalonia 12. 

Our goal is to provide a smooth transition for developers upgrading to Avalonia 12, while exploring the addition of small, practical utilities in the future.

## 🌳 Project Lineage

This repository is a **fork with enhancements** of [Sylinko/ClassicDiagnostics.Avalonia](https://github.com/Sylinko/ClassicDiagnostics.Avalonia), which itself is a community migration of the open-source Avalonia 11 `Avalonia.Diagnostics` originally created and maintained by the **Avalonia UI team and its contributors**.

- **Upstream project**: [Sylinko/ClassicDiagnostics.Avalonia](https://github.com/Sylinko/ClassicDiagnostics.Avalonia) — the Avalonia 12 migration this fork is based on. Many thanks to Sylinko and their contributors for keeping the classic DevTools alive on Avalonia 12.
- **Original codebase**: [AvaloniaUI/Avalonia.Diagnostics](https://github.com/AvaloniaUI/Avalonia.Diagnostics) (Avalonia 11 era) — the foundation everything here is built on. We are deeply grateful to the Avalonia team for years of open-source work on it.

We build on top of their work and add practical new features; all credit for the core DevTools belongs to them.

## ✨ What's New in This Fork

This fork adds several practical enhancements on top of the upstream migration:

1. **Fixed Ctrl+Shift hover-to-inspect** — The hotkey failed when `PointerOverRoot` was null (DevTools focused, or no prior pointer movement). It now falls back to resolving the active window from the application lifetime.
2. **XAML source location** — The DevTools property panel now shows which `.axaml` file (and line/column) the selected control was declared in, using the runtime `XamlSourceInfo` diagnostics API:
   - Displays a repository-relative path so same-named files stay distinguishable
   - Wraps long paths instead of truncating them
   - Falls back to the nearest logical ancestor with source info, so compiler-generated elements (e.g. the implicit `TextBlock` inside `<ListBoxItem>Row 1</ListBoxItem>`) still resolve
   - Works for `UserControl`s, templates, and styles — each element resolves to its own source file
3. **Jump to VS Code** — Three ways to open the exact line/column in VS Code:
   - Double-click the source location in the property panel
   - Click the VS-style `>` button at the end of any tree node row
   - Press **Ctrl+Alt** (configurable via `DevToolsOptions.HotKeys.JumpToSource`, listed in the HotKeys page)
   - Multi-window safe: each VS Code window runs a companion extension (`tools/vscode-avalonia-jump`) on its own random loopback port; jump requests are routed to the window that launched the app (F5) by walking the process ancestry. See [VS Code Jump](#-vs-code-jump) below.
4. **DemoApp sample** — A demo application with named target controls (`samples/DemoApp`) for testing DevTools features, with F5 launch configuration included.
5. **Avalonia 11 legacy package** — `ClassicDiagnostics.Avalonia11` is built from the *same* `src/` sources with Avalonia 11.3.17 packages, so Avalonia 11 apps can replace the retired `Avalonia.Diagnostics` NuGet without touching their Avalonia 12-ready code.

Detailed notes are available in [doc/NEW_FEATURES.md](doc/NEW_FEATURES.md).

## 🤝 Community & Commitments

As an open-source project building upon the incredible legacy of the Avalonia team, we want to be fully transparent about our scope and intentions. We maintain a humble stance and respect the official ecosystem:

1. **Support Avalonia Accelerate**: We highly respect the core Avalonia team and their business model. If you or your company have the capacity, **we strongly encourage you to subscribe to Avalonia Accelerate**. It offers a far superior, modern developer experience and directly funds the framework we all love.
2. **Accelerate Banner intact**: The banner promoting Avalonia Accelerate within the classic DevTools will **not** be removed. We believe it is fair and necessary to help promote the official tool.
3. **No Remote Dev Protocols**: We will not develop, maintain, or reverse-engineer remote development protocols or features. Our focus is strictly bounded to the local, classic F12 DevTools experience.

## 🚀 Getting Started

### 1. Install the NuGet package

The repository ships **two packages built from the same source** — pick the one that matches your Avalonia version:

| Your Avalonia | Package | Notes |
| --- | --- | --- |
| **12.x** | `ClassicDiagnostics.Avalonia` | Default variant, same sources as below |
| **11.3.x** | `ClassicDiagnostics.Avalonia11` | Legacy variant; drop-in replacement for the retired `Avalonia.Diagnostics` 11 package |

```bash
# Avalonia 12
dotnet add package ClassicDiagnostics.Avalonia

# Avalonia 11.3.x (e.g. an app not yet migrated to Avalonia 12)
dotnet add package ClassicDiagnostics.Avalonia11
```

or use the NuGet Package Manager in your IDE.

Both packages expose the **same namespace and API** (`ClassicDiagnostics.Avalonia.AttachDevTools()`), so application code does not change when switching between them. The Avalonia 11 variant only exists because Avalonia 11 lacks a few controls the Avalonia 12 build uses (`CommandBar`, `TextBox.PlaceholderText`, `TreeViewItemIndentConverter`, clipboard data-transfer APIs); those differences are isolated behind `#if AVALONIA11` in the shared sources and a small set of XAML overrides under `legacy/Overrides/`. The Avalonia 11 window also merges `Assets/Icons.axaml` directly, because the Avalonia 12 window used to get those icon resources as a side effect of merging `CommandBar.axaml`.

When migrating an Avalonia 11 project off the retired `Avalonia.Diagnostics`, remove that package and add `ClassicDiagnostics.Avalonia11`:

```xml
<!-- before -->
<PackageReference Include="Avalonia.Diagnostics" Version="11.3.4" />
<!-- after -->
<PackageReference Include="ClassicDiagnostics.Avalonia11" Version="1.3.3" />
```

### 2. Attach the DevTools

To use `ClassicDiagnostics.Avalonia`, simply ensure you have the correct namespace and call the attach method in your window initialization:

```csharp
using Avalonia.Controls;
using ClassicDiagnostics.Avalonia; // Note the namespace change!

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

#if DEBUG
        // Attach the classic DevTools
        this.AttachDevTools();
#endif
    }
}
```

You can also attach the tools at the application level after Avalonia has finished initializing:

```csharp
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using ClassicDiagnostics.Avalonia;

public partial class App : Application
{
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new MainWindow();
        }

        base.OnFrameworkInitializationCompleted();

#if DEBUG
        this.AttachDevTools();
#endif
    }
}
```

## 🎯 VS Code Jump

The XAML source location shown in DevTools can be opened directly in VS Code at the exact line/column.

### How it works

```
Your App (F12 DevTools)              VS Code windows
┌──────────────────────┐         ┌───────────────────────────────┐
│ Double-click the     │  TCP    │ Avalonia DevTools Jump        │
│ source location /    │ ──────► │ each window: random port,     │
│ ">" button /         │         │ registered in /tmp/...        │
│ Ctrl+Alt             │         │ → opens the file              │
│ "MainWindow.axaml:   │         │ → cursor at line 26, col 12   │
│  26,12"              │         └───────────────────────────────┘
└──────────────────────┘
```

Multi-window safe: every VS Code window's extension host listens on its **own random loopback port** and registers `<tmpdir>/avalonia-jump-instances/<pid>.json`. When you jump, DevTools walks its process ancestry (PPid chain) to find the extension host that launched it (F5), so the file opens in **the window that started your app** — even with multiple windows open on the same folder. Non-F5 launches fall back to the most recent debug session.

### Setup

1. Install the bundled extension:

   ```bash
   code --install-extension tools/vscode-avalonia-jump/avalonia-devtools-jump-0.1.0.vsix
   ```

2. Reload the VS Code window. The status bar shows `Avalonia Jump :<port>` when listening.

### Usage

1. Open DevTools with **F12** in your app
2. Select a control (click it in the tree, or Ctrl+Shift hover)
3. Jump in any of three ways:
   - **Double-click** the source location at the bottom of the right panel
   - Click the **`>`** button at the end of the tree node row
   - Press **Ctrl+Alt** (jumps the selected node; configurable via `DevToolsOptions.HotKeys.JumpToSource`)
4. VS Code opens the file with the cursor at the exact position

The server binds to loopback only; no data leaves your machine.

When no registered extension instance is found (extension not installed, or VS Code not running), DevTools shows a dismissible info bar under the Accelerate banner explaining what is needed; it disappears once a window registers.

## Current Scope

`ClassicDiagnostics.Avalonia` is focused on local, classic F12 diagnostics for Avalonia 12+ applications, with a companion `ClassicDiagnostics.Avalonia11` package for Avalonia 11.3.x. The current preview keeps the familiar logical tree, visual tree, events, property details, overlays, hotkeys, and screenshot workflow from the original DevTools lineage.

This fork additionally ships: restored Ctrl+Shift hover inspection, XAML source location display with repository-relative paths, VS Code jump integration via a local TCP bridge, and an Avalonia 11 (11.3.x) package variant built from the same sources.

The project is intentionally lightweight: it does not add a remote debugging service, does not replace Avalonia Accelerate, and does not try to become a full external diagnostics platform.

## Known Limitations

- Application-level attach currently targets classic desktop lifetimes. Broader lifetime support is planned, but not promised in the current preview.
- Work toward an application root and a single global DevTools window is in progress; some paths still follow the legacy per-TopLevel behavior.
- The property editor is still being refactored and does not yet cover every useful Avalonia shape, such as style classes, flags enums, and collection item editing.
- Trace viewing and diagnostic clock controls are planned features, not current stable capabilities.

## ❤️ Acknowledgements

This project stands on the shoulders of giants, and we owe thanks at every layer:

- **The Avalonia UI team and its contributors** — for creating and open-sourcing the original `Avalonia.Diagnostics` (Avalonia 11) that everything here is built on. Their years of open-source work made this possible.
- **[Sylinko](https://github.com/Sylinko) and the contributors of [Sylinko/ClassicDiagnostics.Avalonia](https://github.com/Sylinko/ClassicDiagnostics.Avalonia)** — for migrating the classic DevTools to Avalonia 12 and keeping it alive after the upstream retirement. This fork is based on their work.

If you benefit from this project, please consider starring both upstream repositories and, if you can, subscribing to [Avalonia Accelerate](https://avaloniaui.net/Accelerate) to support the framework's development.

## 📄 License

This project is licensed under the [MIT License](LICENSE), continuing the open-source spirit of the original codebase.
