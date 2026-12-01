# ADR 0001 — Stack: .NET 10 LTS, Avalonia 12, AvaloniaEdit 12

- Status: accepted (2026-12-01)

## Context
The brief's default is C# on the current .NET LTS with Avalonia UI and AvaloniaEdit. The build
machine is Linux (Ubuntu 24.04); the release target is Windows 10/11 x64.

## Decision
Keep the default. Versions checked on 2026-12-01 (NuGet, Microsoft release index):

| Component | Version | Licence |
|---|---|---|
| .NET SDK / runtime | 10.0.404 / 10.0.15 (LTS, support to 2028-11) — .NET 11 is STS | MIT |
| Avalonia, Avalonia.Desktop, Themes.Fluent, Headless | 12.2.1 | MIT |
| Avalonia.AvaloniaEdit | 12.0.0 (depends on Avalonia ≥ 12.0.0) | MIT |
| CommunityToolkit.Mvvm | 8.4.2 | MIT |
| DocumentFormat.OpenXml (.docx) | 3.5.1 | MIT |
| xunit.v3 / Microsoft.NET.Test.Sdk / coverlet.collector | 4.0.3 / 18.12.0 / 10.1.1 | Apache-2.0 / MIT / MIT |

All versions are pinned centrally in `Directory.Packages.props`; the SDK is pinned in `global.json`
(`rollForward: latestFeature`).

## Consequences
The App runs headless on Linux for tests and screenshots, and CI can test on both OSes. WPF would
give native printing and RTF for free on Windows, but would make UI verification impossible on the
build machine; Windows-only printing gets a small platform-specific code path instead.
