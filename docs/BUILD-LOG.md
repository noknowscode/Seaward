# Build log — Uno Survey

Append-only notes on how the app was built, for a later write-up.

## 2026-11-30 — design to app in one session

**Brief.** Take the "Chart & Binnacle" prototype (desktop Today 1440×960; phone Today, Working windows, Along SL-04 at 390×844) and build it as an Uno Platform app for desktop, web and Android. Scope agreed up front: designed screens fully working; live tides, sample data elsewhere; code delivered to `C:\Users\Platform006\UnoProjects\UnoSurvey`.

**Stack.** Uno.Sdk 7.0.22 (latest stable that day), .NET 10, MVUX, Navigation Extensions, Toolkit, Simple theme with colour overrides, SkiaSharp 4 through `SKCanvasElement`.

**Order of work.**
1. Spec first (`SPEC.md`): three briefs, spec graph, gate table.
2. Tokens, type ramp (IBM Plex static instances), control templates.
3. Domain and services: IWLS client with harmonic fallback, window builder, plan builder, section field, gyro stream, shared plan store.
4. Shell with two TabBars over one Visibility region; pages; Skia charts; compass card.
5. Runtime loop under Xvfb: screenshot at 390, 768, 1024, 1440; synthetic clicks through python-xlib (XTest) to exercise every interaction.
6. WASM in headless Chromium; Android release APK.

**Numbers.**
- App: 3,456 lines of C#, 3,755 lines of XAML; tests: 391 lines, 26 tests.
- Builds: desktop incremental ~13 s; WASM Release 2 min 13 s; Android Release (arm64) 2 min 59 s. All 0 warnings with Uno0001 as an error.
- APK 40 MB (arm64, trimmed). WASM wwwroot 129 MB uncompressed.
- Live IWLS round trip from the build container: ~1.0–1.2 s for three parallel series.

**Runtime fix loop (what the screenshots caught).**
- Blank content region → `x:Name="Content"` on the region grid. Renamed.
- Compass card off by 52° then by 9° → first binding delivered 0°, then a keyframe storyboard left a stale render offset. Scalar bindings + deferred settle + single `DoubleAnimation` with `ElasticEase`.
- Card drawn from the clip edge, not the element origin, when a 5,760 px Skia strip slid under a clip → rebuilt the card from XAML shapes.
- Sidebar items for Plan / Casts / Crew selected but content stayed put → navigation trace showed the bottom TabBar had no matching item, so the request never reached the region. Added collapsed items.
- Saved view from the shell replaced Main with a bare Today page → `./Today`.
- 01:45 haul listed under TOMORROW → watch-day grouping (18:00–06:00 belongs to its evening).
- Charts bled through half-faded curtains during the entrance → charts stay collapsed until their wipe begins.
- ILLink killed (exit 137) on an 8 GB container building four Android ABIs → one RID, one node.

**Quotable.** "The value read back right; the pixels were 9° off." — the keyframe-animation bug, found only because the tape's numerals and the readout disagreed in a screenshot.

## 2026-12-09 — Seaward

**Brief.** Two new prototypes were uploaded: "Seaward · Today" (desktop, day theme) and "Seaward · Night plan" (desktop, night theme). The ask was "Does our app match the prototype?", and the answer was no. Then: "Bring the app to par with the prototype."

**Agreed scope** (SPEC amendment, 2026-12-09):

- Today and Night plan match the prototypes.
- The shell becomes the Seaward mast rail.
- Tide windows and Line SL-04 keep their layouts and take the new tokens.
- The binnacle, compass and saved views go.
- The visible name is "Seaward"; the project stays `UnoSurvey`.

**Order of work** (11 commits, `26a49cb` → `4dc3f90`):

1. Spec amendment: three briefs, a spec graph and gates. One voyage storyline on the live clock, so both prototypes (21:40 and 08:10) are two moments of the same night.
2. Runtime first: every head had gone blank since 2026-12-08. Root cause: Uno's ICU data initializer is skipped whenever `SkipIcuDataInitializerGenerator` is compiler-visible, even when empty. Fixed by exposing it only to the test build (`26a49cb`).
3. Tokens copied 1:1 from the prototypes' custom properties into Day/Night theme dictionaries. Atkinson Hyperlegible Next and Mono cut to static instances with fontTools.
4. Voyage domain: program, queue, wind, front, sun, slack and current. `Fit.Evaluate` rules, `PlaceAll` and undo. Tests for each rule.
5. Shell as the mast rail: hoist card, nav counts, On watch, theme switch, narrow top bar and bottom tabs.
6. Night plan: water timeline with cursor and drop, Along, conditions and jumps, queue with drag, inspector, place all, toast and undo, send.
7. Today in the 12-column prototype grid.
8. Charts redrawn in Seaward roles. The echogram is now drawn from the section model, and the bundled image is gone. Tide windows and Line SL-04 restyled.
9. Removals: compass tape, heading service, saved views, legacy tokens, 37 unused strings per language.

**Numbers.**

- App: 6,609 lines of C#, 5,245 lines of XAML. Tests: 1,032 lines, 73 tests (from 26).
- Seaward commits: 81 files changed, +9,695 / −4,077.
- Release builds, all 0 warnings with `-warnaserror`: desktop 7.5 s, WASM 1 min 51 s, `net10.0` 8.5 s.
- Android was not built (no SDK or JDK in the container); CI builds it on PRs.

**What the screenshots caught.**

- **Blank window on every head:** the ICU initializer, above.
- **Tide windows body narrower than Line SL-04's:** a `Grid` with `HorizontalAlignment="Left"` sizes to its content. Fixed with `Width="*" MaxWidth="1344"`.
- **"60 nm" clipped at the section's right edge:** right-aligned to the plot.
- **Wrapped text cut off in a horizontal `StackPanel`:** replaced with a two-column `Grid`.
- **Button text keeping the old theme's colour after a switch:** set an explicit ThemeResource foreground.
- **Medium and phone captures byte-identical:** two headless runs had drawn on the same random Xvfb display. Recaptured one at a time.

**Quotable.** "The window was blank because of a switch nobody had turned on: the generator only checks whether it can see the property, not what it says. The fix was one condition on one ItemGroup."
