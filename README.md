# Winc for Unity

English | [简体中文](README.zh-CN.md)

> Personal fork of [skir-hz/unity-ide-winc](https://github.com/skir-hz/unity-ide-winc), maintained by [Laevatain0308](https://github.com/Laevatain0308). The package ID is `com.laevatain0308.ide.winc` (renamed from the upstream `com.skir-hz.ide.winc`).

`com.laevatain0308.ide.winc` registers Winc as an external script editor in Unity. It supports opening scripts from the Project window, jumping to the target line and column from the Console, synchronizing C# project files, and keeping Unity cache exclusions in `.winc/config.json`.

## Requirements and Installation

- Unity Editor 2021.3+, with discovery and launching implemented for Windows, macOS, and Linux. Verified with Unity 2021.3 and 6000.3 on Windows, and the package EditMode tests pass on macOS (Apple silicon) with Unity 6000.6; Linux remains covered by unit tests.
- Winc 0.3.601+ (verified with Winc 0.3.601 on Windows and Winc 0.4.0 on macOS).
- Rider Editor 3.0.37+ (`com.unity.ide.rider`), installed as a UPM dependency.

In Unity Package Manager, click `+` -> `Add package from git URL`, and enter `https://github.com/Laevatain0308/unity-ide-winc.git`. To pin to a tag or commit, append it to the URL (for example `https://github.com/Laevatain0308/unity-ide-winc.git#v0.1.0`). Alternatively, copy the entire package into `Packages/com.laevatain0308.ide.winc/` so that `package.json` sits directly inside that directory.

## Selecting Winc

Open `Preferences > External Tools` and select `Winc` under `External Script Editor`. If your installation is not listed automatically, choose `Browse` to select it manually.

| Platform | Automatic Discovery Locations | Manual Browse Selection |
| --- | --- | --- |
| Windows | Reads `HKCU\Software\Microsoft\Windows\CurrentVersion\App Paths\winc.exe`, `HKCU\Software\DEEIX\winc` (`InstallDir`), and `HKLM` (64-bit and 32-bit) `App Paths\winc.exe`. Then probes `%LOCALAPPDATA%\Programs\winc\winc.exe`, `%ProgramW6432%\winc\winc.exe`, `%ProgramFiles%\winc\winc.exe`, Scoop (`apps\winc\current` and `shims`), and `PATH`. | Select the root `winc.exe` (Unity's Windows file browser filters `.exe`). If `bin\winc` or `bin\winc.cmd` is supplied via `PATH` or stored preference, the plugin automatically resolves it to `..\winc.exe`. `uninstall.exe`, `winc-pty.exe`, and `OpenConsole.exe` are rejected. |
| macOS | Probes `/Applications/winc.app`, `/Applications/Winc.app`, `~/Applications/winc.app`, `~/Applications/Winc.app`, `/usr/local/bin/winc`, and `/opt/homebrew/bin/winc`. | Select the `.app` bundle, `Contents/MacOS/winc`, or a non-script `winc` symlink/binary. Shell wrapper scripts starting with `#!` are rejected. |
| Linux | Probes `/usr/bin/winc`, `/usr/local/bin/winc`, and `~/.local/bin/winc`, accepting only native ELF binaries. | Select a native ELF `winc` binary, or an ELF-backed `Winc.AppImage` / `Winc-*.AppImage` / `Winc_*.AppImage` (case-insensitive). Shell wrapper scripts are rejected. |

## Opening Projects and Scripts

Each request invokes the Winc GUI executable once, letting Winc's built-in single-instance IPC route the request to the matching project window and bring it to the foreground. Opening a project passes the project root; opening a file attaches the resolved absolute file path (with optional 1-based line and column) in the same invocation:

```text
-- "<projectRoot>"
-- "<projectRoot>" "<resolvedPath>[:<line>[:<column>]]"
```

- `--` terminates Winc option parsing so project or file paths starting with `-` are never misinterpreted as CLI flags, while `:line[:column]` parsing remains active.
- Line and column values are attached only when within Winc's valid 1-based range (`1..999999999`), and column is attached only when line is also valid.
- Logical `Packages/<package>/...` paths are resolved via `PackageInfo.FindForAssetPath`, enabling navigation into package cache and local package sources.
- Only code and text extensions listed in `s_TextExtensions` (including C#, HLSL/GLSL/WGSL shaders, UXML, USS, assembly definitions, JSON, and Markdown) are handled by the plugin. Scenes, prefabs, `.asset` files, images, and models remain handled by Unity.

## Project Files, Workspace Exclusions, and C# Language Server

### `.csproj` / `.sln` Generation

The plugin reuses the Rider Editor package's built-in project generator (`Packages.Rider.Editor.ProjectGeneration`) through reflection, producing `<Project>.sln` and classic `.csproj` files identical to the ones Rider generates (including optional `Player projects`). Generation and the `unity_project_generation_flag` preferences are shared with the Rider Editor package, so switching between Rider and Winc does not regenerate a different project model. When opening a project or script (after validating the executable and target file), a full sync runs if no `.sln` exists yet; afterward, Unity asset changes trigger incremental sync. In `Preferences > External Tools`, you can toggle which package types generate `.csproj` files and click `Regenerate project files`.

`.slnx` files are never generated. An existing `.slnx` is ignored and left untouched. If the Rider Editor package is not installed, project generation is unavailable (Preferences shows a warning) while script navigation continues to work.

When Winc is the active external editor, `WincProjectFilePostprocessor` rewrites `<LangVersion>latest</LangVersion>` in generated `.csproj` files to the C# language version reported by Unity's compilation pipeline (falling back to `9.0` on Unity 2021.3+), preventing external C# language servers from suggesting unsupported syntax.

### `.winc/config.json` Exclusions

Winc's default `files.exclude` does not hide Unity cache folders, so heavy compilation and import activity in `Library/` and `Temp/` can clutter Winc's file tree and file watcher. By default (`Sync .winc/config.json exclusions` enabled in `Preferences > External Tools`), the plugin incrementally appends Unity-generated folders (`Library/`, `Temp/`, `Obj/`, `obj/`, `Logs/`, `UserSettings/`, `.vs/`, `.vscode/`, `.winc/`) and metadata/IDE files (`*.meta`, `*.csproj`, `*.sln`, `*.slnx`, etc.) to `<projectRoot>/.winc/config.json` without overwriting existing entries, JSONC comments, formatting, or UTF-8 BOM.

Note: Winc applies `files.exclude` to LSP Find References / Usages (while keeping Go to Definition intact). Because `Library/` is excluded by default, references inside `Library/PackageCache` are filtered out of Find References results. If you need package-cache references, disable the sync toggle in External Tools and remove `"Library/"` from `.winc/config.json`.

Known Winc behavior: Winc 0.3.601 does not reload `files.exclude` when `.winc/config.json` changes externally; open `.winc/config.json` in Winc and press `Ctrl+S` (or reopen the folder inside Winc) to trigger a reload. Winc 0.4.0 reloads automatically when a change to `.winc/config.json` reaches its file watcher. Because the plugin also excludes `.winc/` in the config file, that requires Winc to exempt `.winc/config.json` from the exclusion filter (implemented in Winc 0.4.0-based builds that include the `hidden()` project-config exemption). Without it, external updates take effect the next time Winc opens the folder, or after saving `.winc/config.json` inside Winc.

### External C# LSP and Known Boundaries

- Winc provides built-in syntax highlighting and lightweight symbol navigation for C# and shaders, but does not ship a built-in C# LSP server or DAP debugger (attaching breakpoints to Unity requires Visual Studio or Rider).
- For security reasons, Winc ignores `lsp.commands` in project-level `.winc/config.json`. To enable full C# semantic completion and diagnostics, install an external C# language server (such as `csharp-ls`) and configure it in your user-level Winc config (`%APPDATA%\winc\config.json` on Windows, `~/Library/Application Support/winc/config.json` on macOS, or `~/.config/winc/config.json` on Linux):

```json
{
  "lsp": {
    "enabled": true,
    "commands": {
      "csharp": "csharp-ls"
    }
  }
}
```

## Verification and EditMode Tests

1. With Winc selected, double-click a C# script in the Project window and verify Winc opens the matching project workspace and file without console window flash.
2. Double-click a Console log entry with a source location and verify the existing project window jumps to that line (and column if provided).
3. To run the package tests, add `"testables": ["com.laevatain0308.ide.winc"]` at the top level of your project's `Packages/manifest.json` (or append to an existing array), then open `Window > General > Test Runner > EditMode` to run all tests. The same suite can run headlessly with `-batchmode -runTests -testPlatform EditMode`.

## License

This project is licensed under the MIT License. See [LICENSE](LICENSE) for details and [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) for third-party notices.
