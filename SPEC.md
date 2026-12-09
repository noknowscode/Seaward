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

## Amendment: Seaward prototypes (2026-12-09)

Sources: "Seaward · Today" (desktop, day theme) and "Seaward · Night plan" (desktop, night theme), uploaded 2026-12-09. Both supersede "Chart & Binnacle" for look and behaviour. Where they differ from `docs/prototype/night-plan/` (the 2026-12-08 revision), the uploaded files win.

Scope (agreed): Today and Night plan match the prototypes; the shell becomes the Seaward mast rail; Tide windows and Line SL-04 keep their layouts and take the new tokens and type. Casts and QC, and Crew and watches stay "coming next". The visible name becomes "Seaward"; project, namespaces and application IDs stay `UnoSurvey`.

### Architecture Brief

- **Targets, SDK, features:** unchanged (Uno.Sdk 7.0.22; desktop, WebAssembly, Android; `net10.0` tests). No new packages.
- **Pattern:** MVUX, as before. New shared state lives in `IPlanStore` signals so the rail, Today and Night plan stay in step.
- **One voyage, live time.** The prototypes hard-code one evening (Night plan, 21:40) and the next morning (Today, 08:10). The app keeps both as one storyline on the live clock and live tide:
  - *Plan day* D = ship date of (now − 6 h). *Plan night* = D 18:00 → D+1 12:00, so before 06:00 it is the night in progress and after 06:00 the coming one.
  - *Front:* NW 25–30 kn from 03:30 to 07:00 of the plan night (N0 + 9 h 30 → N0 + 13 h).
  - *Wind:* a function of time to the front (SW 15 → W 16 → W 18 → NW 22 → NW 28 in the front → NW 19 → NW 15 → W 13); gusts +5.
  - *Slack:* HW/LW ± 45 min ("current under 1 kn"). *Current:* 2.4 kn × |sin| of the tidal phase from the extremes; flood when the level rises.
  - *Sun:* NOAA sunrise/sunset and civil twilight at Rimouski (48.45° N, 68.52° W); light is Dark, Twilight or Daylight.
  - *Program:* fixed ship-time jobs on line SL-04 (P-07 … P-11 sampled through the day, the P-11 evening casts, transit to P-12, echosounder logging), so the stations' sampled state, the ship's position along the line and the rail's hoist all derive from the clock.
  - *Queue:* tonight's station work (P-12 CTD, P-12 net, P-13 CTD, M-3 recovery) with the prototype's needs, durations, travel and gear. Placed jobs join the plan, so Today's Tonight group shows them.
- **Fit rules (`Fit.Evaluate`, pure):** in order, behind now; needs slack; wind at or over the limit (front reason when in the front); daylight before sunrise; travel after the prior job at the station; bump past busy deck jobs (5-min steps); room in the window (start only for `StartOnly`); warn when a cast crosses a science watch change (02:00). `FirstFit`, `Options` (per segment) and `PlaceAll` (queue order against the growing plan) build on it.
- **Store (`IPlanStore`):** `Placements` (`Signal<ImmutableList<Placement>>`), `History` (undo batches), `Bridge` (version, sent time, dirty), `Cursor` (shared with the rail's watch list), `ThemeChoice` (Auto/Day/Night). Done marks and added events stay. Saved views are removed (the prototypes have none); search stays.
- **Theme:** `ThemeChoice` Auto (sun up → Day), Day or Night, applied with `SystemThemeHelper.SetApplicationTheme(XamlRoot, ElementTheme)` (Uno.Toolkit, verified in the docs); Auto re-evaluates on the clock's minute tick. Debug `UNOSURVEY_THEME` still pins a theme for captures.
- **Routes:** unchanged names (`Today`, `Plan`, `Windows`, `Along`, `Casts`, `Crew`). `Plan` gets `NightPlanPage` / `NightPlanModel`, replacing `StationPlanPage`; labels become Today, Night plan, Tide windows, Line SL-04, Casts and QC, Crew and watches.
- **Removed:** the binnacle (`CompassTape`, `TapeStrip`, `HeadingService`) and the saved views; nothing else uses them.
- **Errors:** tide fetch failures fall back to the harmonic model, labelled "model" in place of "live at HH:MM". A drop that does not fit is refused with the reason in a toast; nothing is written.
- **Testing:** NUnit for sun times, wind, segments, `Fit.Evaluate` (each rule), `PlaceAll` and undo, `BridgeState` labels, and the program's derived ship position. Runtime: desktop under Xvfb and WASM in Chromium, at 1440 × 1060 in both themes, plus 1180 and 760 widths.

#### Capability inventory (changes)

| Capability | Status | Choice |
|---|---|---|
| Live CTD cast (depth, profile, bottles) | substituted | Cast phases computed from elapsed time over the job; temperature from the section field |
| At the ship (sea, air·water, visibility) | substituted | Sample values; wind, current and sun are computed |
| Drag a station onto the water | implemented | Pointer capture on the card, ghost in an overlay, drop hit-tested against the timeline |
| Send plan to bridge | substituted | Records the version and time locally; there is no bridge link |
| Brief the deck | substituted | Confirmation toast only |
| Theme Auto/Day/Night | implemented | `SystemThemeHelper`, sun at the ship |

### Design Brief

- **Direction:** Seaward. A pale chart day (grey-green paper, light-blue mast) and a deep-navy night (navy mast, amber focus). Flat panels with 1 px rules, no glass, no paper gradients.
- **Tokens:** the prototype's `.sw` custom properties, copied 1:1 into `ThemeDictionaries` Light (= Day) and Dark (= Night) in `Themes/Tokens.xaml`. Groups: ground, surface, inset, raised; ink 1–3; rule, rule-strong, hover, press; mast (mast, mast-2, mast-ink 1–3, mast-rule, mast-well, mast-focus); port, starboard and amber (base, ink, wash, line or fill); primary (face, ink, hover); focus; shape; halyard; marine ramp m0–m8; tide, tide-past, tide-fill; bed and bed hatch. Signal lights (red `#FF6A5A`, white `#F4ECDA`, green `#3FD493`) are theme-invariant.
- **Roles:** `ColorPaletteOverride.xaml` maps Simple roles to the same values so stock controls (TextBox, ToggleSwitch, flyouts) match.
- **Type:** Atkinson Hyperlegible Next (Regular 400, SemiBold 600, Bold 700) for UI; Atkinson Hyperlegible Mono (Regular 400, Medium 500, SemiBold 600) for numbers, times and codes. Static instances cut from Google Fonts' variable files with fontTools, OFL. Base 14/20; panel title 16/700; primary title 19/700; page title 23/700; tags 12/600; labels 12–13.
- **Radii:** 4 · 6 · 10. **Spacing:** 4 · 8 · 12 · 16 · 18 · 28.
- **Layout:** rail 252 + main. Top card margin 16 28 0, padding 14 18. Today grid: 12 columns, gap 16, padding 16 28 32, max 1400; Now 5 · Next 4 · At the ship 3 · Tide 12 · Plan 7 · Along 5. ≤ 1180: Now 6 · Next 6 · rest 12. ≤ 760: one column, rail collapses to a top bar and the bottom tab bar. Night plan: work grid 1fr | 316, lower grid 1fr | 300.
- **Timelines:** a Skia canvas for the water (fill, past and future curves, bands, hatch, light strip) under a XAML `TimelinePanel` that places labels, ticks, lane chips, the now line and the cursor at fractional positions. Today rows 20 / 150 / 24 / 28 / 32 / 32; Night rows 20 / 196 / 24 / 28 / 34 / 34 / 34.
- **Signal glyphs:** ball, diamond, ball (day) and red, white, red lights (night) as XAML shapes; masthead and sidelights for "making way".
- **Second cues:** slack is a dashed outline as well as a tint; the front is hatched; done jobs carry a tick; the current row is amber with a bold time; deck open/closed is a word.

### Interaction Brief

- **Flows:** rail or bottom tabs move between destinations (Visibility region, no back stack). Today "Open job" → `Plan` with that job selected; the Night plan's station buttons and queue cards open the inspector in place.
- **Timeline cursor (Night plan):** drag on the water or use the keys (← → 15 min, Shift 60 min, Home/End, N = now). Conditions, the ship along the line and the rail's "On watch at" list follow the cursor. Jump buttons: Now, LW slack, Front, Sunrise.
- **Placing:** drag a queue card onto the water (bands show fit or block while dragging; the hovered band says "Fits · 01:35–02:20" or the reason), or open a card (Enter) and pick a window in the inspector, then "Place at HH:MM". "Place all at first fit" places the queue in order. Every placement shows a 6 s toast with Undo; one Undo takes back a batch. Esc closes the inspector and returns focus to the card.
- **Send:** disabled until something changed; "Sending to the bridge…" → "Sent · v5"; a new change re-arms it.
- **States:** tide Progress (skeleton band), Error (model fallback, never blank); empty queue "Every station has a window"; no current job "Nothing on deck"; no next job "Nothing else planned today".
- **Motion:** 140 / 220 / 320 ms with the prototype's ease (KeySpline 0.2,0.8 0.2,1); card lift and land 440 ms; the reduce-motion switch and the OS setting jump to end states.
- **Accessibility:** every chip, station and icon button named; the cursor is a focusable slider-like control with its time as the name; focus ring 2 px focus colour; targets ≥ 32 (desktop density, as in the prototype).
- **Runtime verification:** captures at 1440 × 1060 Day and Night for both pages, side by side with the prototypes; 1180 and 760 widths; drag, place, undo, place all, send, theme switch exercised.

### Spec Graph Brief

```text
Main [Region.Attached]
├─ Rail (≥761) ── brand · hoist card ⇐ VoyageState.Hoist · SideTabs · On watch ⇐ IPlanStore.Cursor (Plan only)
│                 · reduce motion ⇒ Motion · ThemeChoice ⇒ IPlanStore.ThemeChoice · user
├─ BottomTabs (≤760)
└─ Content [Visibility]
   ├─ Today  ViewMap<TodayPage, TodayModel>  IsDefault
   │  ├─ TopCard        ← Header feed (clock, position)
   │  ├─ NowPanel       ← Now feed {Value, None "Nothing on deck"}
   │  ├─ NextPanel      ← Next feed (checks from Fit) → Plan (job)
   │  ├─ ShipPanel      ← Conditions feed (now)
   │  ├─ TideTimeline   ← Timeline feed {Value, Progress}
   │  ├─ PlanPanel      ← Board feed ⇒ IPlanStore.Done (ToggleDone), Collapsed
   │  └─ AlongPanel     ← Line feed, IState TrackView
   ├─ Plan   ViewMap<NightPlanPage, NightPlanModel>
   │  ├─ Header + Send  ← Bridge feed ⇒ IPlanStore.Bridge (Send)
   │  ├─ NightTimeline  ← Night feed, Cursor state ⇒ IPlanStore.Cursor; drop ⇒ Placements
   │  ├─ AlongPanel     ← Line at cursor
   │  ├─ Conditions     ← Conditions at cursor; jumps ⇒ Cursor
   │  ├─ Queue          ← Queue feed ⇒ Placements (PlaceAll), Selected
   │  ├─ Inspector      ← Options(Selected) ⇒ Placements (Place)
   │  └─ Toast          ← Toast state ⇒ History (Undo)
   ├─ Windows · Along   (unchanged structure, new tokens)
   └─ Casts · Crew      ComingSoonView
```

| Check | Result | Nodes | Resolution |
|---|---|---|---|
| Registration | PASS | Plan → NightPlanPage | — |
| Single writer | PASS | Cursor: timeline, keys and jumps all go through `NightPlanModel.SetCursor` | — |
| Feed vs state | PASS | Placements, Bridge, Cursor, ThemeChoice are store signals; pages read feeds | — |
| FeedView states | PASS | Tide/timeline Progress + model fallback; queue None | — |
| Colour cue | PASS | slack dashed, front hatched, done ticked, deck word | — |
| Type assets | PENDING | Atkinson static instances | verified at the font step on desktop and WASM |
| Motion | PASS | reduce switch + OS | — |

### Implementation Plan

1. Fonts (static instances), tokens, roles, type ramp, flat control styles; old keys mapped onto the new palette so Windows and Along keep working.
2. Voyage domain: program, queue jobs, segments, wind, sun, fit, place all, conditions, watches, hoist, cast phases; unit tests.
3. Store: placements, history, bridge state, cursor, theme choice; theme service.
4. Shell: mast rail, hoist card, nav with counts, On watch, reduce motion, Auto/Day/Night, user; narrow top bar and bottom tabs.
5. Today: top card, Now, Next, At the ship, tide timeline with lanes, plan groups, Along.
6. Night plan: header and send, timeline with cursor and drop, Along with stations and ship, conditions and jumps, queue with drag, inspector, place all, toast and undo.
7. Restyle pass on Tide windows and Line SL-04; remove the binnacle and saved views.
8. Verify (tests, Release builds with `-warnaserror`, captures in both themes, comparisons), docs, push.

### Quality Gates

| Phase | Gate | Done when |
|---|---|---|
| Every step | Build + tests | desktop builds with 0 warnings; `dotnet test` passes |
| 1 | Type assets | fonts render on desktop and WASM captures |
| 2 | Domain tests | each fit rule has a test |
| 5, 6 | uno-verify (Xvfb + Chromium; App MCP unavailable here) | captures match the prototype layout in Day and Night |
| 6 | Interaction run | drag, place, undo, place all, send, theme exercised in a scripted run |
| 8 | Release builds | desktop and WASM Release with `-warnaserror` |
| End | Handoff, build log, completeness rows | `HANDOFF.md`, `docs/BUILD-LOG.md`, `docs/COMPLETENESS.md` updated |

### Risks

- API: pointer capture across a ScrollViewer while dragging a card on Skia — spike in step 6; fall back to the inspector path.
- API: `SystemThemeHelper.SetApplicationTheme` with ThemeResource brushes inside Skia canvases — canvases re-read their ink on `ActualThemeChanged` (as today).
- Build: Uno's ICU data initializer must run on every head; it is skipped whenever `SkipIcuDataInitializerGenerator` is compiler-visible, even empty (fixed in `26a49cb`, which blanked every head since 2026-12-08).

### Unresolved Questions

- Live CTD data, sea state, air and water temperatures and visibility are sample values (substituted).
- "Send plan to bridge" and "Brief the deck" have no real recipient (substituted).
- Casts and QC, and Crew and watches stay "coming next" (omitted, as in the prototypes).
- The splash colour is now Seaward ground `#DFE4E2`; the splash mark and app icon are still the compass glass.

### As built (2026-12-09)

Where the code differs from this amendment, the code is current:

- **Store:**
  - `IPlanStore` holds `Book`, a `PlanBook` with placements, undo history, bridge version, send state and dirty flag. These are one signal, so a placement, its undo batch and the Send re-arm change together.
  - Next to it sit `Done`, `Added`, `Cursor` and `Theme`, in place of separate `Placements`, `History` and `Bridge` signals.
- **Tokens:** the Seaward colours live in `Themes/Seaward.xaml`. `Themes/Tokens.xaml` keeps only the control-state tokens (hover, segment tray, field focus, focus halo) and the control radius.
- **Timeline:** `NightTimeline` became `WaterTimeline`, one Skia control used by both Today and Night plan.
- **Models:**
  - Today exposes the `View` and `Plan` feeds, with the states `Query`, `Toggled`, `Echo` and `Toast`.
  - Night plan exposes `View` and `At`, the cursor view, with `Selected`, `Choice` and `Toast`.
  - Line SL-04 uses an `Echo` state with `ShowTemperature` and `ShowEchogram` commands.
- **Theme:** the shell applies `ThemeChoice` with `SystemThemeHelper.SetApplicationTheme`. `UNOSURVEY_THEME` works in Release too, and so does `UNOSURVEY_NOW`, which pins the ship's time of day for captures.
- **Echogram:** drawn from the section model (`SectionChart`, `TodayViews.SvBand`). The bundled image is deleted.
- **Removed as planned:** the binnacle (compass tape, heading service), saved views, the old chart ink and ramp loaders, and 37 unused strings per language.
- **Tests:** 73.
- **Today's search below 1281 px:** as in the prototype, the field folds to its icon and `Ctrl K` hint while idle. On focus or with a query it opens to the Medium or Compact width, still without the label (`SearchStates`).
- **Clock under the title (≤ 1180 px):** both lines align left with the title.
