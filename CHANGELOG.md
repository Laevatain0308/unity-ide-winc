# Changelog

All notable changes to this package are documented here. The format follows [Keep a Changelog 1.1.0](https://keepachangelog.com/en/1.1.0/).

## [Unreleased]

### Changed

- Renamed the UPM package ID, editor assembly, and test assembly from `com.skir-hz.ide.winc` to `com.laevatain0308.ide.winc`, and updated package metadata, repository links, and README installation URLs to point to the [Laevatain0308 fork](https://github.com/Laevatain0308/unity-ide-winc) of [skir-hz/unity-ide-winc](https://github.com/skir-hz/unity-ide-winc).
- Replaced Visual Studio Editor's SDK-style `.csproj`/`.slnx` generation with the Rider Editor package's project generator (`com.unity.ide.rider` 3.0.37+), producing `.sln` and classic `.csproj` files identical to Rider's; removed `.slnx` generation and the `.sln`/`.slnx` conflict pause. Existing `.slnx` files are left untouched.
- Package dependencies now require `com.unity.ide.rider` instead of `com.unity.ide.visualstudio`.
- `<LangVersion>` rewriting now reads the C# language version from Unity's compilation pipeline and keeps the static table only as a fallback.
- Added `.winc/` to the default `.winc/config.json` `files.exclude` entries.

## [0.1.0] - 2026-12-17

### Added

- Registered Winc as a Unity external script editor, with automatic installation discovery and manual executable selection on Windows, macOS, and Linux, including automatic normalization of Windows `bin\winc` and `bin\winc.cmd` wrappers to the root `winc.exe`.
- Added single-call project and file opening using `-- "<projectRoot>" "<file>[:<line>[:<column>]]"`, with 1-based line and column validation, Unity package path resolution, and text/code file extension filtering.
- Integrated Visual Studio Editor's SDK-style generation of `.csproj` and `.slnx` files, with incremental sync, package selection, manual regeneration, and same-named `.sln` conflict protection across all sync entry points.
- Added optional project-level `.winc/config.json` `files.exclude` incremental sync (preserving comments, formatting, UTF-8 BOM, and existing user entries) and a `<LangVersion>latest</LangVersion>` postprocessor for Winc.
- Added EditMode tests covering discovery, launch arguments, package paths, project sync and `.sln` conflict protection, `.winc/config.json` merging, and `<LangVersion>` rewriting.
