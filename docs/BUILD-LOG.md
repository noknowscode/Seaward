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
