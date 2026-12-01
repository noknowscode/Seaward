# Completeness audit — Uno Survey (scoped)

Date: 2026-11-30 · Scope: the agreed "designed screens, fully working" build · Evidence: **RP** runtime-proven (screenshot or interaction under Xvfb / Chromium), **CR** code-read, **INF** inferred, **NC** not checked.

**Verdict: complete for the agreed scope on Desktop and WebAssembly; Android built but not run.** Remaining gaps are listed as findings, none block a demo.

| # | Area | Status | Evidence | Notes |
|---|---|---|---|---|
| 1 | Screens | Done | RP | Today, Working windows, Along SL-04 at 390 / 768 / 1024 / 1440; Station plan, Casts and data, Crew show "coming next" (agreed). |
| 2 | Navigation | Done | RP | Sidebar and bottom TabBars stay in sync; window chip → Windows; "Plan" link → Today; saved views → filtered page; coming-next "Back to today". No back stack by design. |
| 3 | Interactions | Done | RP | Mark done / undo, fold a group, Collapse all, Temperature ↔ Echogram, search, Log event, Add an event (Enter), saved views, Reduce motion switch (CR). |
| 4 | Logic | Done | RP + tests | Windows from tide extremes and the front; plan built against the tide; next job, countdown, ETA, distance; watch-day grouping; next usable slot for new jobs. 26 unit tests. |
| 5 | Data | Done (scoped) | RP | Live IWLS tides (observed, predicted, hi/lo) with harmonic fallback (RP in WASM run). Heading, casts, section, echogram, front are sample data by agreement. |
| 6 | States | Done | CR + RP | FeedView Progress / Error (+ Retry by ElementName) / None templates on plan, tide charts, windows list, casts. Empty filter result message (CR). Loading state seen in the entrance sequence (RP). |
| 7 | Forms | Done | RP | Search and Add-an-event fields with focus halo; Enter submits; empty input ignored (CR). |
| 8 | Authentication | n/a | — | Not in scope; user block is static. |
| 9 | Responsive / adaptive | Done | RP | Narrow < 600, Normal 600, Wide 840 (sidebar), 1000 (wide binnacle), 1280 (side column). |
| 10 | Platform behaviour | Partial | RP desktop + WASM, build-only Android | Android: system bars tinted, app name and icon set (CR). Not run on a device here. |
| 11 | Failure handling | Done | RP + CR | IWLS failure → model with "gauge offline" label (RP in WASM). Observation failure alone → predictions only (CR). |
| 12 | Accessibility | Partial | CR | Names on icon-only buttons, dot toggles ("Mark done: …"), charts and heading readout; heading levels; QC status uses word + colour + border; 44 px touch targets on toggles and phone actions. Not checked with a screen reader (NC). |
| 13 | Performance | Partial | INF | Compass glides are storyboards on one transform; charts redraw only on data/size change; section raster cached per size. No frame-time measurement on Android (NC). |
| 14 | Security / privacy | Done | CR | No secrets, no user data stored; one public HTTPS API. |
| 15 | Visual quality | Done | RP | Matches the prototype's language: tokens, IBM Plex, glass instrument, paper sheets, entrance choreography (sequence in `docs/screenshots/entrance-sequence.png`). |
| 16 | Testing | Partial | RP | 26 domain tests. No automated UI tests (App MCP was unavailable in the build container). |

## Findings

| Severity | Finding | Suggested fix |
|---|---|---|
| Medium | Android not run on a device. | Deploy to the Pixel 8; check the compass glide frame time and the IWLS call. |
| Medium | No automated UI tests. | Script the interaction list above with App MCP (`.mcp.json` provided). |
| Low | Data-driven strings (plan titles, window labels, summaries) are English; static UI is EN/FR. | Move `Boards` strings to resources. |
| Low | Crew edits are session-only. | Persist `IPlanStore` to local storage if needed. |
| Low | Echogram is a bundled image, not acoustic data. | Agreed substitution; wire a data source later. |
| Low | Coming-next destinations. | Agreed; Station plan is the natural next design. |
