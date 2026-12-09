# Handoff — Seaward (project `UnoSurvey`)

_Last updated: 2026-12-09_

## State

The app now follows the uploaded "Seaward" prototypes:

- **Today** matches the Day prototype. **Night plan** matches the Night prototype.
- **Tide windows** and **Line SL-04** keep their layouts in the Seaward tokens and type.
- **Casts and QC** and **Crew and watches** open the "coming next" page.
- The shell is the Seaward mast rail, with an Auto/Day/Night theme switch.
- The binnacle, compass and saved views are gone.

| Gate | Result |
|---|---|
| `net10.0-desktop` Release, `-warnaserror` | 0 warnings, 0 errors |
| `net10.0-browserwasm` Release, `-warnaserror` | 0 warnings, 0 errors |
| `net10.0` (test target) Release, `-warnaserror` | 0 warnings, 0 errors |
| `net10.0-android` Release | **Not built here** (no Android SDK or JDK in the container). CI builds it on pull requests and on `main` (`.github/workflows/ci.yml`) |
| Unit tests | 73 / 73 passing |
| Uno0001 (API not implemented) | promoted to error; clean on desktop and WASM |

**Runtime-verified** on desktop under Xvfb and on WASM in Chromium; see `docs/screenshots/`. Coverage:

- Both themes at 1440 px.
- Medium at 1000 px; phone at 390 and 420 px.
- Driven interactions:
  - **Night plan:** inspector, place, drag-and-drop, undo, place all, send, the keyboard cursor.
  - **Line SL-04:** the echogram toggle.
  - **Shell:** the theme switch (Day → Night → Auto).
- Not available here: Android on a device, and the App MCP.

## How it fits together

- **Shell (`MainPage`):**
  - A 252 px mast rail at ≥ 761 px: brand, hoist card, nav with counts, On watch, Reduce motion, theme switch, user.
  - Below 761 px: a top bar and bottom tabs.
  - Both TabBars drive one Visibility region with nested routes `Today` (default), `Plan`, `Windows`, `Along`, `Casts`, `Crew`. There is no back stack.
- **Voyage (`Services/Voyage.cs`):**
  - One storyline on the live clock and the live tide, covering the day's program, the night queue, wind, front, sun, slack and current.
  - `Fit.Evaluate` is the pure rule chain behind every placement. `FirstFit`, `Options` and `PlaceAll` build on it.
- **State (`IPlanStore`):**
  - `Book` holds placements, undo history, the bridge version and the send state.
  - `Done` and `Added` hold crew edits.
  - `Cursor` is shared by the Night plan and the rail's watch list.
  - `Theme` holds Auto/Day/Night.
  - Each is a `Signal<T>`; models read them with `Feed.AsyncEnumerable`. Session-only: nothing is persisted.
- **Views:** `TodayViews` and `NightViews` turn domain state into display records. They are pure and tested. `Boards` serves Tide windows and Line SL-04.
- **Drawing:**
  - `WaterTimeline` is a Skia canvas for the water: fill, curves, bands, hatch and light strip.
  - XAML `SpanPanel` places labels, lane chips, the now line and the cursor on top, at fractional positions.
  - `TideChart` and `SectionChart` are Skia canvases. They read `SwInk.For(ActualTheme)` and redraw on `ActualThemeChanged`.
  - The echogram is drawn from the section model. There is no image.
- **Tokens:**
  - `Themes/Seaward.xaml` holds the prototype's colours for Light (Day) and Dark (Night).
  - `ColorPaletteOverride.xaml` maps stock controls onto them.
  - `Tokens.xaml` keeps only control-state tokens.
  - Type is Atkinson Hyperlegible Next and Mono, as static instances in `Assets/Fonts`.

## Gotchas found on this build (worth keeping)

1. **Uno's ICU initializer is skipped whenever `SkipIcuDataInitializerGenerator` is compiler-visible, even when empty.**
   - Effect: exposing it to every head blanked every head.
   - Fix: only the test-only `net10.0` build sets and exposes it (`UnoSurvey.csproj`).
2. **MVUX records with an `Id` or `Key` property must be `partial`** (KE0001).
3. **Never name a parameter `In`** in an MVUX model method.
4. **A horizontal `StackPanel` clips wrapped text.** Use a two-column `Grid` (`Auto`, `*`).
5. **Hand-built `Button` content needs an explicit ThemeResource `Foreground`.** Otherwise it keeps the old theme's colour after a theme switch.
6. **A `Grid` with `HorizontalAlignment="Left"` sizes to its content.** To fill up to a maximum and stay left, use one `ColumnDefinition Width="*" MaxWidth="1344"`.
7. **Skia canvases ignore `UIElement.Opacity`.** Charts stay collapsed until their reveal starts, then a surface curtain wipes away.
8. **Both TabBars must list every route.** Hide the extras with Collapsed items, or the region treats the request as local.
9. **One page type per route in a Visibility region.** Casts and Crew each have a thin page around `ComingSoonView`.
10. **Navigate nested routes from the shell with `./`.** Also: never name an element `Content` in a Page, and avoid a route named `Line`.
11. **Capture load:** more than two headless app instances at once gave wrong captures. Random Xvfb display numbers can also collide.
12. **ILLink OOM on 8 GB with all Android ABIs.** Build one RID (`-p:RuntimeIdentifier=android-arm64`) with `-m:1`.

## Next steps

1. Open a pull request, or run the CI workflow by hand, to build Android in Release. Then deploy to the Pixel 8 and check the drag, the theme switch and the live IWLS call.
2. Run with the App MCP on your machine (`.mcp.json` is in the root) and walk the flows:
   - **Night plan:** drag a station onto the water, Place all, Undo, Send.
   - **Today:** mark done, fold a group, Temperature/Echogram.
   - **Shell:** the theme switch.
3. Check the splash on the Pixel 8: the colour is now Seaward ground `#DFE4E2` (seen in the WASM manifest), but the splash mark and the app icon are still the old compass glass.
4. Refresh `docs/media/` (videos and stills). They show the old "Chart & Binnacle" design.
5. Today's search folds to its icon and `Ctrl K` hint at ≤ 1280 px while idle, as in the prototype, and opens without the label on focus or with a query (`SearchStates`, set from `TodayPage.xaml.cs`).
6. Design Casts and QC, and Crew and watches. Localize the data-driven strings: plan titles, conditions and summaries are English; static UI is EN/FR.
7. Persist `IPlanStore` if the plan should survive a restart.

## Switches

| Variable | Builds | Effect |
|---|---|---|
| `UNOSURVEY_NOW=21:40` | Debug and Release | Pins the ship's time of day; the clock runs on from there |
| `UNOSURVEY_THEME=Light\|Dark` | Debug and Release | Starts in Day or Night instead of Auto |
| `UNOSURVEY_HEADLESS=1` | Debug | Skips Studio |
| `UNOSURVEY_SIZE=1440x1060` | Debug (Skia) | Sizes the desktop window |
| `UNOSURVEY_ROUTE=Plan` | Debug | Opens a destination |
| `UNOSURVEY_NAVLOG=1` | Debug | Traces navigation |
