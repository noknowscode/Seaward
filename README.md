# Uno Survey

A day planner for an oceanographic survey crew aboard RV Laurentide. It fits each job into a working window (slack water or the run before a weather front), shows the ship's live heading on a binnacle instrument, and shows line SL-04 filling in as casts come back.

Built with Uno Platform 7.0 (.NET 10, MVUX, Navigation Extensions, Skia renderer) for **Desktop** (Windows, macOS, Linux), **WebAssembly** and **Android**, from the "Chart & Binnacle" design prototype.

![Today on desktop](docs/screenshots/desktop-today-1440.png)

## Run it (PowerShell)

```powershell
cd UnoSurvey

# Desktop (Skia, Win32 on Windows)
dotnet run -f net10.0-desktop

# WebAssembly
dotnet run -f net10.0-browserwasm

# Android (Pixel 8 or emulator attached)
dotnet build -f net10.0-android -t:Run

# Unit tests (domain: tide, windows, plan, section, boards)
cd ..
dotnet test UnoSurvey.Tests
```

Prerequisites: .NET 10 SDK, `dotnet workload install android wasm-tools` for those heads, Android SDK API 36. Uno.Sdk is pinned to 7.0.22 in `global.json`.

## What is live and what is sample

| Data | Source |
|---|---|
| Water level, observed and predicted, highs and lows | Live: Canadian Hydrographic Service IWLS API, Rimouski (station 02985). Falls back to a bundled harmonic model when offline, labelled "Tide model · gauge offline" |
| Clock | Live: device clock in Eastern time |
| Heading, SOG, depth, wind | Sample gyro stream (one reading every 1.2 s) |
| Plan of the day | Generated once per session from the session start and the tide extremes |
| Weather front | Sample: a NW front nine hours into the session |
| Casts, temperature section, echogram | Sample line SL-04 (five casts, two planned); bundled echogram image |

## Where things live

```text
UnoSurvey/
├─ Themes/        Tokens.xaml (colour, radius, spacing, motion) · Typography.xaml (IBM Plex ramp) · Controls.xaml (control templates)
├─ Models/        Domain records (tide, windows, plan, nav, survey line)
├─ Services/      Clock · TideService (IWLS + fallback) · HarmonicTide · Planning (windows, plan) · Survey (section, gyro) · PlanStore · Signal
├─ Presentation/  MVUX models + pages: Main (shell), Today, Windows, Along, coming-next pages · Boards.cs (pure display builders)
├─ Controls/      CompassTape · TapeStrip · TideChart / SectionChart (Skia) · reveal hosts · Segmented · legends · LineIcon
└─ Assets/        Fonts (IBM Plex, OFL) · Data/echogram_sl04.png · icon and splash
```

Docs: [SPEC.md](SPEC.md) (briefs and plan) · [HANDOFF.md](HANDOFF.md) (state and next steps) · [docs/COMPLETENESS.md](docs/COMPLETENESS.md) · [docs/BUILD-LOG.md](docs/BUILD-LOG.md)

Fonts: IBM Plex Sans, Sans Condensed and Mono, © IBM Corp., SIL Open Font License 1.1 (`UnoSurvey/Assets/Fonts/OFL.txt`).
