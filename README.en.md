# MEI PC ASSISTANT

**Your PC. Your Control.**

Desktop application for diagnostics and safe optimization of Windows 10/11 x64 PCs.

- **Stack:** C# / .NET 10 / WPF / MVVM / SQLite / WMI / LibreHardwareMonitor.
- **License:** MIT (see `LICENSE`).
- **Principle:** maximum benefit without breaking Windows stability, networking, security or appearance. Every change is reversible and confirmed by the user. No fake results and no empty buttons.

## Status

| Module | Status |
|---|---|
| RU/EN localization, live language switch | implemented (stage 1) |
| Appearance: dark and light themes, switch in Settings | implemented (UI follow-up) |
| PC diagnostics (hardware + Windows) | implemented (MVP) |
| Hardware monitoring (7 categories, 60-second charts, real sensors only) | implemented (stage 11) |
| Design system, Home dashboard, unified components and adaptive top bar | implemented (stage 11) |
| Autostart inventory and enable/disable | implemented (UI follow-up; toggled through StartupApproved) |
| Windows optimization (17 tweaks, groups, Win11 applicability, confirmations) | implemented (stage 5) |
| Backup and rollback | implemented (MVP) |
| PC state report | implemented (MVP) |
| Device and driver inventory | implemented (stage 2) |
| Driver Center 0.1.3 | online search (Windows Update, NVIDIA, AMD, ASUS), batch updates and an Offline drivers tab with a built-in verified package catalog; installation only after confirmation and UAC with a clear explanation; details in `docs/18-stage-12-driver-center.md` |
| Inno Setup installer with RU/EN language selection | implemented (stages 8–10 and UI follow-up; RU/EN silent install and uninstall verified; uninstall cleanup, language sync and Low integrity label fixed; icons and desktop shortcut enabled by default added) |
| Background scanning, scheduler, notifications, tray | implemented (stage 6; settings moved into Settings; native Windows toast is not connected yet; limitations are documented) |
| Software catalog (stage 4: 22 apps, WinGet and official links; Hiddify, Karing, Throne and v2rayN added) | implemented |
| App updates via GitHub Releases (check, SHA-256, Authenticode, confirmed install) | implemented (stage 7) |
| Community (single "Open community" button) and developer support (DonateX) | implemented (stage 7 and UI follow-up) |
| GitHub CI | build and manual release workflows; build, tests and installer |
| Final QA, design system and UI follow-up | completed (stages 10–11: fixed partial apply/rollback errors, stale settings, exception handling, SQLite, update issues and installer Low integrity; added themes, autostart management, moved background settings into Settings, dashboard, expanded monitoring, a unified design system, Windows Update driver installation and an updated logo) |
| QA of version 0.1.3 | Debug/Release — 0 errors and 0 warnings; `TestRunner` — 152 tests: **145 passed / 7 skipped (HKCU) / 0 failed**; UI verification of tabs, batch buttons and the offline catalog; Windows 10 VM results are in `docs/19-release-0.1.3-final-report.md` |

GPU overclocking/undervolting is out of scope for the current release. Windows 10 22H2 x64 was tested in a clean virtual machine; limitations and results are in `docs/19-release-0.1.3-final-report.md`.

## Build

.NET 10 SDK is required. The app is published self-contained.

```powershell
dotnet build MeiPcAssistant.slnx -c Release
```

Run:

```powershell
dotnet run --project src/MeiPcAssistant.App/MeiPcAssistant.App.csproj
# or: src/MeiPcAssistant.App/bin/Release/net10.0-windows/win-x64/MeiPcAssistant.App.exe
```

Explicit language:

```powershell
MeiPcAssistant.App.exe --lang en
```

Tests:

```powershell
dotnet run --project tools/TestRunner/TestRunner.csproj -- tests/MeiPcAssistant.Core.Tests/bin/Debug/net10.0-windows/win-x64/MeiPcAssistant.Core.Tests.dll
```

Installer (Inno Setup 6 required):

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File installer/build.ps1
```

## Structure

- `src/MeiPcAssistant.Core` — domain models, contracts, enums, localization.
- `src/MeiPcAssistant.Infrastructure` — services (WMI, registry, LHM, SQLite, tweaks, backup, reports, settings, drivers, catalog, background monitoring).
- `src/MeiPcAssistant.App` — WPF UI (MVVM).
- `src/MeiPcAssistant.Elevated` — privileged helper (UAC).
- `tests/MeiPcAssistant.Core.Tests` — unit tests.
- `tools/TestRunner` — fallback test runner for environments where `dotnet test` is blocked.
- `installer/` — Inno Setup script and build script.

## Official links

- GitHub: https://github.com/Empitne55/MEI-PC-Assistant
- Telegram community: https://t.me/meipcassis
- Support the developer: https://donatex.gg/donate/emp1

## Documentation

- [Architecture and integration plan](docs/01-architecture.md)
- [Security audit](docs/02-security-audit.md)
- [Monitoring validation](docs/03-monitoring-validation.md)
- [RU/EN localization](docs/05-localization.md)
- [Device inventory (stage 2)](docs/06-hardware-inventory.md)
- [Drivers and update checks (stage 3)](docs/07-drivers.md)
- [Software catalog (stage 4)](docs/08-software-catalog.md)
- [Windows optimization and rollback (stage 5)](docs/09-windows-optimization.md)
- [Background monitoring, scheduler, notifications, tray (stage 6)](docs/10-background-monitoring.md)
- [App update and integrations (stage 7)](docs/11-app-update-and-integrations.md)
- [Installer and GitHub CI (stage 8)](docs/12-installer-and-ci.md)
- [Stabilization before v1 (stage 9)](docs/13-stage9-stabilization.md)
- [Final QA stabilization (stage 10)](docs/14-qa-report.md)
- [Design system and monitoring (stage 11)](docs/15-design-system.md)
- [Driver Center 0.1.2](docs/16-driver-center.md)
- [Release 0.1.2 final report](docs/17-release-0.1.2-final-report.md)
- [Stage 12: offline and online driver center](docs/18-stage-12-driver-center.md)
- [Release 0.1.3 final report](docs/19-release-0.1.3-final-report.md)
- [Project continuation](docs/PROJECT-CONTINUATION.md)
- [Official links](docs/links.md)
- [Third-party components and licenses](THIRD-PARTY-NOTICES.md)
