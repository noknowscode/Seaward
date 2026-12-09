# Seaward

A day and night planner for an oceanographic survey crew aboard RV Laurentide. It fits each job into a working window (slack water, daylight, the run before a weather front), shows what is on deck and what comes next, plans the night's stations against the tide and the bridge's watches, and shows line SL-04 filling in as casts come back.

Built with Uno Platform 7.0 (.NET 10, MVUX, Navigation Extensions, Skia renderer) for **Desktop** (Windows, macOS, Linux), **WebAssembly** and **Android**, from the "Seaward" design prototypes (Today, day theme; Night plan, night theme). The project, namespaces and application IDs keep the name `UnoSurvey`.

![Today on desktop, day theme](docs/screenshots/desktop-today-day-1440.png)

![Night plan on desktop, night theme](docs/screenshots/desktop-plan-night-1440.png)

## Run it (PowerShell)

```powershell
cd UnoSurvey

# Desktop (Skia, Win32 on Windows)
dotnet run -f net10.0-desktop

# WebAssembly
dotnet run -f net10.0-browserwasm

# Android (Pixel 8 or emulator attached)
dotnet build -f net10.0-android -t:Run

# Unit tests (tide, windows, voyage, fit rules, Today and Night plan views)
cd ..
dotnet test UnoSurvey.Tests
```

Prerequisites: .NET 10 SDK, `dotnet workload install android wasm-tools` for those heads, Android SDK API 36. Uno.Sdk is pinned to 7.0.22 in `global.json`.

## What is live and what is sample

| Data | Source |
|---|---|
| Water level, observed and predicted, highs and lows | Live: Canadian Hydrographic Service IWLS API, Rimouski (station 02985). Falls back to a bundled harmonic model when offline, labelled as the model |
| Clock, sunrise and sunset, Auto theme | Live: device clock in Eastern time; NOAA sun times at Rimouski |
| The day's program, the night's queue, the ship's position along SL-04 | Generated from the clock: one voyage storyline (see SPEC.md, "One voyage, live time") |
| Wind, current, slack | Computed: wind from the time to the front; current and slack from the tide extremes |
| Weather front | Sample: NW 25–30 kn from 03:30 to 07:00 of the plan night |
| CTD cast in progress | Substituted: phases and depth from the time into the job |
| Sea state, air and water temperature, visibility | Sample values |
| Casts, temperature section, echogram | Sample line SL-04 (five casts, two planned); the echogram is drawn from a scattering-layer model |

## Where things live

```text
UnoSurvey/
├─ Themes/        Seaward.xaml (Day and Night tokens) · ColorPaletteOverride.xaml (roles) · Typography.xaml (Atkinson ramp)
│                 · Controls.xaml (flat control templates) · Icons.xaml · Tokens.xaml (control-state tokens)
├─ Models/        Domain records (tide, windows, plan, survey line)
├─ Services/      Clock · TideService (IWLS + fallback) · HarmonicTide · Planning · Voyage (program, queue, fit, sun, wind)
│                 · Survey (section field) · PlanStore · Signal
├─ Presentation/  MVUX models + pages: Main (mast rail), Today, Night plan, Tide windows, Line SL-04, coming-next pages
│                 · TodayViews / NightViews / Boards (pure display builders) · TimelineScene
├─ Controls/      WaterTimeline · LineSection · CastProfile · TideChart / SectionChart (Skia) · panels · legends · LineIcon
└─ Assets/        Fonts (Atkinson Hyperlegible Next and Mono, OFL) · icon and splash
```

Docs: [SPEC.md](SPEC.md) (briefs, plan and the Seaward amendment) · [HANDOFF.md](HANDOFF.md) (state and next steps) · [docs/COMPLETENESS.md](docs/COMPLETENESS.md) · [docs/BUILD-LOG.md](docs/BUILD-LOG.md)

Fonts: Atkinson Hyperlegible Next and Atkinson Hyperlegible Mono, © The Atkinson Hyperlegible Next and Mono Project Authors, SIL Open Font License 1.1 (`UnoSurvey/Assets/Fonts/OFL.txt`).
