# Handoff — Uno Survey

_Last updated: 2026-11-30_

## State

The three designed destinations (Today, Working windows, Along SL-04) are built and working on Desktop, WebAssembly and Android, with adaptive layouts from 390 px phones to 1440 px desktops. Station plan, Casts and data and Crew open a designed "coming next" page.

| Gate | Result |
|---|---|
| `net10.0-desktop` build | 0 warnings, 0 errors |
| `net10.0-browserwasm` Release build | 0 warnings, 0 errors (wwwroot 129 MB uncompressed, interpreter) |
| `net10.0-android` Release build (android-arm64) | 0 warnings, 0 errors, signed APK 40 MB |
| Unit tests | 26 / 26 passing |
| Uno0001 (not-implemented API) | promoted to error; clean on all heads |

Runtime-verified (Linux desktop under Xvfb, and WASM in Chromium): see `docs/screenshots/`. Android was built, not run (no device in the build container). App MCP was not available in the build container.

## How it fits together

- **Shell:** `MainPage` hosts a Visibility region with nested routes `Today` (default), `Windows`, `Along`, `Plan`, `Casts`, `Crew`. A vertical sidebar TabBar (≥ 840 px) and a bottom TabBar (< 840 px) drive the same region.
- **State:** MVUX feeds per page. Crew edits shared across pages (done marks, added and logged jobs, the saved view) live in `IPlanStore` as `Signal<T>` values; models read them through `Feed.AsyncEnumerable`.
- **Display records:** `Presentation/Boards.cs` turns domain data into what the pages bind to. Pure functions, covered by the tests.
- **Charts:** `TideChart` and `SectionChart` are `SKCanvasElement`s wrapped in reveal hosts. The compass card is XAML shapes moved by a `TranslateTransform`.

## Gotchas found on this build (worth keeping)

1. **Both TabBars must list every route.** A sidebar-only item (Plan, Casts, Crew) made the region treat the request as local to the sidebar; content never switched. Fix: collapsed items for those routes in the bottom TabBar.
2. **One page type per route in a Visibility region.** Three routes sharing `ComingSoonPage` did not switch either; each route now has its own thin page around `ComingSoonView`.
3. **Navigate nested routes from the shell with `./`.** `NavigateRouteAsync(this, "Today")` from `MainModel` replaced Main with a bare Today page (sidebar gone). `"./Today"` keeps it inside the content region.
4. **Never name an element `Content` in a Page.** `x:Name="Content"` on the region grid broke the region (blank content).
5. **Route named `Line` is risky** (collides with `Shapes.Line`); the route is `Along`.
6. **`DoubleAnimationUsingKeyFrames` on a `TranslateTransform` left a stale render offset after `Stop()` on Skia.** The value read back correctly but the card drew 9° off. Single `DoubleAnimation`s (ElasticEase for the settle) render correctly.
7. **Binding a record-typed feed to a control DP does not deliver the record** (MVUX hands a bindable proxy). Bind scalar paths (`Nav.Heading`) plus a has-data flag (`Nav.IsLive`), and defer the first settle until all bindings have landed.
8. **Skia canvases ignore `UIElement.Opacity`.** Charts stay collapsed until their reveal begins, then a paper curtain wipes away.
9. **ILLink OOM on 8 GB with all Android ABIs.** Release build for one RID (`-p:RuntimeIdentifier=android-arm64`) and `-m:1` succeeds.
10. **Uno0001 caught `TextBox.IsTextPredictionEnabled`** (not implemented) at build time.
11. **`KeyboardAccelerator` on a Page shows a "Ctrl+K" tooltip** on hover; `KeyboardAcceleratorPlacementMode = Hidden`.

## Next steps

1. Run on your machine with App MCP (`.mcp.json` is in the root) and walk the flows: toggle a job, fold a group, switch Temperature/Echogram, saved views, Log event, Add an event.
2. Deploy to the Pixel 8: `dotnet build -f net10.0-android -t:Run` (or sideload `UnoSurvey-arm64.apk`).
3. WASM: open in a normal browser to see live IWLS data (the API sends `Access-Control-Allow-Origin: *`; the build container's browser could not reach it, so screenshots show the offline model).
4. Design the three coming-next destinations; Station plan is the natural next one (data already in `PlanBuilder`).
5. Localize data-driven strings (plan titles, window labels, summaries are English; static UI is EN/FR).
6. Persist crew edits (done marks, added jobs) if the planner should survive restarts.

## Debug-only switches

`UNOSURVEY_HEADLESS=1` skips Studio · `UNOSURVEY_SIZE=1440x960` sizes the desktop window · `UNOSURVEY_ROUTE=Windows` opens a destination · `UNOSURVEY_NAVLOG=1` traces navigation. All compiled out of Release.
