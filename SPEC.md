# Uno Survey — SPEC

A day planner for a survey crew. It fits each job into a working window (tide slack or weather), shows the ship's live heading, and shows line SL-04 filling in as casts come back. Source: the "Chart & Binnacle" design canvas (desktop Today 1440×960, phone Today / Working windows / Along SL-04 at 390×844).

Scope (agreed): the three designed destinations fully working on Desktop (Skia), WebAssembly and Android, with adaptive layouts. Undesigned sidebar items (Station plan, Casts and data, Crew) open a designed "coming next" page. Tides are live from the Canadian Hydrographic Service IWLS API (Rimouski, station 02985) with a bundled harmonic fallback; heading, casts, echogram, weather and plan are sample data generated against the real clock.

## Architecture Brief

- **Targets:** `net10.0-desktop` (Skia, Win32/X11/macOS), `net10.0-browserwasm` (Skia), `net10.0-android` (Skia). `net10.0` for unit tests. Uno.Sdk **7.0.22** pinned in `global.json` (latest stable on 2026-11-30).
- **UnoFeatures:** `SimpleTheme; Hosting; Toolkit; Logging; MVUX; Configuration; Http; Serialization; Localization; Navigation; Skia`.
- **Pattern — Decision:** MVUX. **Reason:** async live sources (tide HTTP feed, heading stream, clock) and derived feeds (windows, plan) are what MVUX feeds model directly; FeedView gives the loading/error/none states for free. **Tradeoff:** generated ViewModels force `{Binding}` (no `x:Bind`) on page surfaces.
- **Shell and regions:** `MainPage` root Grid `Region.Attached`; content Grid `Region.Navigator="Visibility"` (route-based, left empty). Two `utu:TabBar`s attached to the same region: a vertical sidebar TabBar (visible ≥ Wide) and a bottom TabBar (visible below Wide), sharing `Region.Name` values.
- **Routes:** `Main → {Today (IsDefault), Windows, Along, Plan, Casts, Crew}`. `Plan`, `Casts`, `Crew` map to one page type each (`StationPlanPage`, `CastsDataPage`, `CrewPage`) sharing `ComingSoonView`; the Visibility region tells destinations apart by view type. Route `Along` (not `Line`, which collides with `Shapes.Line`).
- **Services (DI, singletons):** `IClock` (system clock in America/Toronto, ticks per second), `ITideService` (IWLS HTTP + `HarmonicTide` fallback), `IWeatherService` (sample NW front), `IHeadingService` (`IAsyncEnumerable<NavReading>` sway every 1.2 s), `IPlanService` (builds the day's events from tide extremes and the front), `IWindowService` (slack ±30 min windows + weather-limited band), `ISurveyService` (casts, section field, line progress).
- **Models:** `MainModel` (none), `TodayModel` (Nav feed, Clock feed, Tide feed, Plan groups feed, `IState<ImmutableHashSet<string>> Done`, `IState<ImmutableHashSet<string>> Collapsed`, commands `ToggleDone(PlanItem)`, `ToggleGroup(PlanGroup)`, `ToggleAll`), `WindowsModel` (Tide feed, Windows list feed), `LineModel` (Survey feed, `IState<TrackView> View`, Casts list feed), `ComingSoonModel`.
- **Platform constraints:** Skia canvases ignore `UIElement.Opacity` (alpha baked into paints; reveals run inside the canvas). `CharacterSpacing` is a no-op on Skia, so eyebrows use IBM Plex Mono uppercase without tracking. Hyphen-free asset names for Android. WASM needs CORS: IWLS returns `access-control-allow-origin: *`.
- **Testing/validation:** NUnit tests for the domain (harmonic tide extremes, window builder, plan builder, section interpolation, IWLS parsing). Runtime: desktop under Xvfb with screenshots at 390, 1024 and 1440 widths; WASM served and screenshotted in Chromium; Android APK built (no emulator in the build container).

### Capability inventory

| Capability (from design) | Status | Choice |
|---|---|---|
| Live tide curve, observed vs predicted | implemented | IWLS `wlo` + `wlp` + `wlp-hilo`, HttpClient; harmonic fallback |
| Live compass heading with damped settle | implemented | Skia strip + XAML `TranslateTransform` animated from the `CompassTape` control |
| Plan done/next/collapse | implemented | MVUX states + commands |
| Contoured temperature section | implemented | Skia, banded raster computed from the cast field at canvas resolution |
| Echogram | substituted | Bundled pre-rendered sample image (`echogram_sl04.png`), not live EK80 data |
| Grain texture over paper | omitted | Full-window texture layer costs frames on Android (gotcha); kept to the instrument glass only |
| Search, Log event, Add event | implemented (local state) | Search filters the plan; Log event records position and heading now as a done entry; Add event schedules a job into the next usable window. Session-only, no server |
| Station plan, Casts and data, Crew | substituted | "Coming next" page |
| Entrance choreography | implemented | Storyboards per page (opacity/translate), Skia reveals in-canvas |

## Design Brief

- **Direction:** "Chart & Binnacle": warm chart paper sheets with one dark smoked-glass instrument as the focal point. Magenta = planned (events, planned casts, course to steer, focus); mint = live (on-course light, pointer); sea-green ramp = data.
- **Tokens (`Themes/Tokens.xaml`):** Paper `#F2EEEA`, PaperHi `#F8F6F3`, PaperLo `#E9E4DF`, Ink `#1E2422`, Ink2 `#59605E`, Ink3 `#8A8F8C` (decorative only), Line 10 % ink, Magenta `#A63A72`, Mint `#7FE3B8`, Glass stops `#283A52 → #15233A → #0B1424` (blue-black since 2026-12-08), GlassInk `#EAF1FB`, GlassMute `#93A3BA`, GlassPink `#F08CBC`, Sea ramp 9 steps `#E3EBE8 … #143F3B`. All app-scope `StaticResource` (light-only app; `RequestedTheme="Light"`); Simple roles overridden through `SimpleToolkitTheme.Colors` so stock controls match.
- **Type ramp (`Themes/Typography.xaml`):** Display 46 / Title 34 (Plex Sans Condensed SemiBold), H2 21, H3 19, Body 15, BodyStrong 15 Medium, Meta 13, Eyebrow 11 Mono Medium uppercase, Readout 64/58 Mono Light, Data 15 Mono Medium, Small mono 11.
- **Fonts:** `Assets/Fonts/IBMPlexSans_{Regular,Medium,SemiBold}.ttf`, `IBMPlexSansCondensed_SemiBold.ttf`, `IBMPlexMono_{Light,Regular,Medium,SemiBold}.ttf` (static instances, family names verified from the `name` table).
- **Spacing:** 4 · 8 · 12 · 16 · 20 · 24 · 32. **Radii:** sheet 18, instrument 22, control 12, chip 8.
- **Depth:** sheets = `ThemeShadow` with `Translation` Z 12 + 1 px hairline; instrument = Z 32. No outer shadow stacked on a styled card.
- **Adaptive:** custom `ResponsiveLayout` (Narrow 0, Normal 600, Wide 840, Widest 1200). Sidebar ≥ Wide, bottom TabBar below. Today shows plan + side column (windows, along) at Widest; plan alone below. Binnacle uses `ResponsiveView` (wide and compact templates differ structurally).

## Interaction Brief

- **Flows:** Today ⇄ Windows ⇄ Line via sidebar or tab bar (no back stack; Visibility region). Plan, Casts, Crew → ComingSoon. Window chips in the plan → `Windows`.
- **FeedView states:** Tide (Progress = skeleton chart, Error = "Tide gauge unreachable" + Retry, None = "No predictions for this window"); Plan groups (Progress skeleton rows, None "Nothing planned"); Casts (None "No casts on this line yet").
- **VisualStates:** nav/tab items Normal, PointerOver, Pressed, Selected, PointerOverSelected; buttons Normal, PointerOver, Pressed, Disabled; plan dot toggle Normal/PointerOver/Pressed + Checked; segmented thumb slides 520 ms BackEase(0.3).
- **Motion tokens:** Fast 180 ms, Standard 260 ms, Emphasis 520 ms, Reveal 900 ms; ease-out = `0.16,1 0.3,1` (KeySpline `0.16,1,0.3,1`), in-out = `0.65,0 0.35,1`. Choreography: page rise 760 ms staggered 60–150 ms; compass settle 1500 ms damped keyframes from −52°; readout sharpen 900 ms at 1050 ms; plan rows +55 ms each from 1150 ms; tide draw 1150 ms at 1250 ms; section sound-down 1050 ms at 1500 ms; ship drop at 2450 ms; live sway from 2600 ms (900 ms SineEase per reading). Reduced motion (Android `UISettings.AnimationsEnabled`, plus an in-app switch on desktop) jumps to end states.
- **Accessibility:** `AutomationProperties.Name` on every icon-only button, dot toggles named "Mark done: …", heading readout named; focus ring magenta 2 px; touch targets ≥ 44.
- **Runtime verification:** build each head with 0 warnings; desktop screenshots at 1440×960, 1024×768, 390×844 after the choreography; toggle a plan item, collapse a group, switch Temperature/Echogram; WASM load and screenshot; Android APK assembles.

## Spec Graph Brief

```text
Main [Region.Attached]
├─ SidebarTabBar (Visibility ≥Wide) ── items Today · Plan · Windows · Line · Casts · Crew
├─ BottomTabBar (Visibility <Wide) ── items Today · Windows · Line
└─ Content [Region.Navigator=Visibility]
   ├─ Today    ViewMap<TodayPage, TodayModel>     IsDefault
   ├─ Windows  ViewMap<WindowsPage, WindowsModel>
   ├─ Line     ViewMap<LinePage, LineModel>
   └─ Plan · Casts · Crew   ViewMap<ComingSoonPage, ComingSoonModel>
```

```text
TodayPage
├─ Header: Eyebrow(date ← Clock) · Title · Clock(← Clock) · Search · LogEvent
├─ Binnacle (ResponsiveView wide/compact) ← Nav, Clock, Plan.Next
│  └─ CompassTape(Heading ← Nav.Heading)
├─ PlanSheet ← FeedView(PlanGroups) {Value, Progress, None, Error}
│  └─ GroupHeader ⇒ Collapsed (ToggleGroup) · Row dot ⇒ Done (ToggleDone) · chip → Windows
└─ SideColumn (Visibility ≥Widest)
   ├─ WindowsSheet ← FeedView(Tide) {Value, Progress, None, Error} · TideChart
   └─ AlongSheet ← Survey · Segmented ⇒ View · SectionChart(Mode ← View)
WindowsPage ← FeedView(Tide): TideChart · WindowsList ← Windows
LinePage ← Survey: Progress strip · Segmented ⇒ View · SectionChart · CastsList ← Casts
```

```text
IClock ──► ClockFeed (Feed.AsyncEnumerable, 1 s)
ITideService ──► Tide (Feed.Async, refresh) ─┬─► Windows = Tide.Select(WindowService.Build)
IWeatherService ─────────────────────────────┘
Tide + Done + Collapsed ──► PlanGroups (Feed.Combine.Select(PlanService.Build))
IHeadingService ──► Nav (Feed.AsyncEnumerable)
ISurveyService ──► Survey (Feed.Async) ─► Casts (IListFeed)
Writers: Done ⇐ ToggleDone only · Collapsed ⇐ ToggleGroup/ToggleAll · View ⇐ segmented TwoWay only
```

```text
App.xaml @App
├─ Tokens.xaml: Paper/PaperHi/Ink/Ink2/Line/Magenta/Mint/Glass*/Sea* StaticResource
├─ Typography.xaml: TextBlock styles → every page TextBlock
├─ Controls.xaml: PrimaryButton, QuietButton, SheetBorder, WindowChip, SideTabItem, BottomTabItem, DotToggle, SegmentButton
└─ Motion: Duration/KeySpline resources → page entrance Storyboards; reduced: SkipToFill
Status roles: Awaiting QC (outline + word), Suspect (red + word + border), Passed (green fill + word), Next event (magenta ring + raised sheet + bold time), Done (filled dot + check + strike)
```

| Check | Result | Nodes | Resolution |
|---|---|---|---|
| Registration | PASS | all routes | ViewMap per page |
| Region host | PASS | Content | names match routes |
| Shell safety | PASS | — | no Shell.xaml |
| Back stack | PASS | Visibility region | no back stack by design |
| Feed vs state | PASS | Done, Collapsed, View | user-edited → IState |
| Single writer | PASS | Done, Collapsed, View | one command / one control each |
| FeedView states | PASS | Tide, PlanGroups, Casts | templates declared |
| Color cue | PASS | QC, next, done | word/shape second cue |
| Type assets | PASS | 8 static TTFs | underscore names |
| Capabilities | PASS | echogram, grain, inputs | listed in Unresolved Questions |

## Implementation Plan

1. Tokens, type ramp, control styles, fonts, Simple colour overrides.
2. Domain + services + unit tests (tide harmonic, IWLS client, windows, plan, section field).
3. Shell (MainPage) with responsive TabBars and routes.
4. Skia controls: CompassTape, TideChart, SectionChart.
5. Pages: Today, Windows, Line, ComingSoon; entrance choreography.
6. Build all heads; runtime screenshots; fix; deliver.

## Quality Gates

| Phase | Gate (skill) | Done when |
|---|---|---|
| Every step | Build + tests | 0 warnings on desktop, wasm, android; tests pass |
| 5 | uno-verify (Xvfb + screenshots; App MCP not available in the build container) | Today/Windows/Line exercised at three widths |
| 2, 5 | uno-component-states | Tide/Plan/Casts Progress, None, Error templates exist; Retry wired by ElementName |
| 6 | uno-completeness-audit (scoped) | `docs/COMPLETENESS.md` saved |
| End | handoff + build log | `HANDOFF.md`, `docs/BUILD-LOG.md` |

## Risks

- API: Uno.Sdk 7.0 changes vs 6.7 notes (TabBarItem template states, Simple colour override keys) — spike in the first build.
- API: `SKCanvasElement` inside a `TranslateTransform` on Android/WASM — verified on desktop only.
- Network: IWLS rate limits or outage → harmonic fallback with an "offline" label.

## Unresolved Questions

- Echogram is a bundled sample image, not live acoustic data.
- Paper grain is omitted for frame-time reasons; only the glass carries texture.
- Search, Log event and Add event work against session state only; nothing persists between launches.
- Station plan, Casts and data and Crew are "coming next" pages.
- App MCP, uno-break-it and Android device runs need your machine; they were not run in the build container.

## Amendments during the build

- Saved views (Slack water only, Before the front, Awaiting QC) are working filters held in `IPlanStore.View`; picking one navigates to the page it filters.
- Done marks and added/logged jobs live in `IPlanStore` (shared `Signal<T>`), so the sidebar count, the plan and the tide tags stay in step.
- Plan grouping uses watch days: 18:00–06:00 belongs to the evening it started on.
- The compass card is XAML shapes (not Skia): the strip is wider than the window and slides under a clip.
- Charts reveal by uncovering (curtain) and stay collapsed until their reveal starts, because Skia canvases ignore `UIElement.Opacity`.

## Amendment: dark theme (2026-12-03)

### Architecture Brief

- The app follows the OS theme; `App.xaml` no longer forces Light. Debug runs can force one with `UNOSURVEY_THEME=Light|Dark` (screen captures).
- Theme roles: `Themes/ColorPaletteOverride.xaml` gains a `Dark` dictionary, loaded through `ThemeColors.OverrideSource`.
- Paper-side tokens become theme-varying: they move into `ThemeDictionaries` (Light/Dark) in `Themes/Tokens.xaml`, lose the `OnLight` suffix and are read with `{ThemeResource}`. Glass tokens (`*OnDark`, `*Fixed`) and the data ramp stay invariant.
- Skia charts read a `ChartInk` palette (Light/Dark) chosen from the canvas's `ActualTheme`, cached on load and on `ActualThemeChanged`.
- Validation: build gate, semantic lint, contrast check on every text/background pair, captures in both themes.

### Design Brief

- Night chart table: dark green-black paper, ink inverted, the binnacle glass unchanged (it was always the dark instrument).
- Roles (Dark): Background `#111514`, Surface `#191E1C`, SurfaceVariant `#232A27`, OnSurface `#E4E9E6`, OnSurfaceVariant `#A1AAA6`, Outline `#6F7874`, OutlineVariant `#2B3330`, Primary `#E4E9E6`, Secondary (planned) `#E487B6`, SecondaryContainer `#3A2130`, Tertiary (sea) `#7FC8BD`, TertiaryContainer `#1B3430`, Error `#F08C82`, ErrorContainer `#3E1F1C`.
- The primary action inverts to a light face with dark ink, so it stays the one raised object on the screen.
- Contrast (WCAG 2.x): body text 13.8:1, secondary text 7.1:1, magenta on surface 6.8:1, magenta on its container 5.9:1, sea 8.8:1, error on its container 6.2:1, outline 3.7:1.

### Interaction Brief

- No in-app switch: the OS setting decides, and a change while running restyles in place.
- States, motion and focus rings are unchanged; hover and press washes flip to light-on-dark.

### Implementation Plan

1. Dark role dictionary and theme-varying tokens; references switched to `{ThemeResource}`.
2. `ChartInk` palette for the tide and section charts; theme-aware curtain.
3. Debug theme override; captures and recordings in both themes.

### Unresolved Questions

- The Android splash colour stays paper-light in dark mode.

## Amendment: Night plan prototype review (2026-12-08)

Source: `docs/prototype/night-plan/` (revised from the "Seaward · Night plan" desktop prototype after an Impeccable critique, 26/40). This prototype is the design reference for the `Plan` route, which still shows `ComingSoonView`.

### Design Brief

- **The instrument glass is blue-black app-wide** (`#283A52 → #15233A → #0B1424`, ink `#EAF1FB`, mute `#93A3BA`), the same in both themes. It replaces the green-black glass on Today, Working windows and Along, and the prototype's marine blue on the Night plan. The muted label passes at 4.5:1 on the lightest stop; the green version failed at 4.3:1.
- **Night theme** uses the dark roles from the 2026-12-03 amendment, plus marine for text and lines on paper (`#8FB6E8` text, `#6E9AD6` lines). Every text pair is at least 4.5:1. The deck badges are 9.3:1 (open) and 8.3:1 (closed), and the switch track is 3.45:1 (day) and 4.0:1 (night).
- **Labels are never truncated:**
  - Band labels show in full and may run past their band.
  - A lane chip too narrow for its label carries it outside, in the free water after it. A finished chip never labels across NOW; the first chip of a station's run takes the station name on its left.
  - Station labels on the section profile stagger onto a second row when they would touch.
- **The XAML build copies the intended values.** The original export's `.sw button` rule overrode single-class button styles. Intended values:
  - cursor handle: white 11px mono on marine;
  - station labels: 11px mono;
  - jump buttons: 12px;
  - nav items: 14px/500.

### Interaction Brief

- **Queue:**
  - Grouped by station; each header shows the distance along the line and the steaming time from the previous station.
  - Cards show the duration as text, not a bar.
  - Each card states its "Earliest window" if placed alone.
- **"Place all at their windows"** places the queue in order against the growing plan, so travel time and deck time count. The footer reports that outcome ("In queue order, 2 of 4 fit before the NW front arrives at 03:30, 2 after it"). One Undo takes back the whole batch.
- **Along profile:** fills its card, with a depth scale (0–150 m) on the right.
- **Reduce motion:** a switch in the side rail. When the rail collapses, only the switch shows. The OS setting still applies.
- **The send button always states the bridge's version:**
  - with no changes since the last send: "Bridge has v4", plus "Sent 20:55 · up to date";
  - with changes: "Send v5 · 1 change", plus "Bridge still has v4, sent 20:55" and, while stations wait, "3 stations not placed yet".

### Unresolved Questions

- Spec the `Plan` page (Implementation Plan, MVUX state for placements and versions, keyboard path for placing a station) before building it.
- Should "Place all" ask for confirmation when it would put a station after the front, or is Undo enough?
