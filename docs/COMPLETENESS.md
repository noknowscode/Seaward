# Completeness audit — Seaward (scoped)

**Date:** 2026-12-09

**Scope:** the Seaward amendment in `SPEC.md`:

- Today and Night plan match the prototypes.
- Tide windows and Line SL-04 are restyled.
- Casts and Crew are "coming next".

**Evidence grades:**

- **RP** runtime-proven: a screenshot or driven interaction under Xvfb or Chromium.
- **CR** code-read.
- **INF** inferred.
- **NC** not checked.

**Verdict:** complete for the agreed scope on Desktop and WebAssembly. Android was not built in this container; CI builds it on a pull request. The remaining gaps are listed under Findings, and none blocks a demo.

| # | Area | Status | Evidence | Notes |
|---|---|---|---|---|
| 1 | Screens | Done | RP | Today, Night plan, Tide windows and Line SL-04 at 1440 in Day and Night, 1000, and 420/390. Casts and QC, and Crew and watches show "coming next" (agreed). |
| 2 | Navigation | Done | RP | Rail and bottom tabs drive one region. "Open job" goes to the Night plan. "Plan" on Tide windows and "Back to today" on coming-next. No back stack by design. |
| 3 | Interactions | Done | RP + CR | **Night plan (RP):** open a card, place from the inspector, drag a station onto the water, Undo, Place all, Send (Sending → Sent), cursor keys (→, Shift+→, End, N). **Line SL-04 (RP):** Temperature ↔ Echogram. **Shell (RP):** theme Day → Night → Auto. Mark done, fold a group, search, Log event and Reduce motion were built and read in code (CR); they were not re-driven after the restyle. |
| 4 | Logic | Done | RP + tests | One voyage on the live clock. `Fit.Evaluate` rules: behind now, slack, wind limit and front, daylight, travel, deck bump, room, watch change. Also `PlaceAll` with batch undo, sun times, slack and current, and the hoist. 73 unit tests. |
| 5 | Data | Done (scoped) | RP | Live IWLS tides with the harmonic fallback. In the WASM capture the container's browser could not reach IWLS, and the chart labelled itself "tide model" (IWLS sends `Access-Control-Allow-Origin: *`, so a normal browser should get live data). The echogram is now drawn from the section model. CTD cast, sea, air, water and visibility are sample values by agreement. |
| 6 | States | Done | CR + RP | Tide Progress and model fallback. "Nothing on deck" (RP). "Nothing else planned today" and "Every station has a window" (CR). Tide windows has Progress, None, and Error with Retry (CR). Line SL-04 has Progress only; its feed reads local data and the plan, which already falls back to the model. |
| 7 | Forms | Done | CR | Search and Log event fields with focus halo; Enter submits; empty input is ignored. |
| 8 | Authentication | n/a | — | Not in scope; the user block is static. |
| 9 | Responsive / adaptive | Done | RP | Narrow < 761 (top bar and bottom tabs), Medium 761–1180, Wide ≥ 1181, Today's extra column ≥ 1281. |
| 10 | Platform behaviour | Partial | RP desktop + WASM | Android not built or run here (no SDK); CI builds it on PRs and `main`. The Android splash colour is still the old paper. |
| 11 | Failure handling | Done | RP + CR | IWLS failure → model, labelled (RP in WASM, where the container could not reach the API). A drop that does not fit is refused with the reason, and nothing is written (CR + tests). |
| 12 | Accessibility | Partial | CR | Names on icon buttons, station chips, timeline cursor and theme switch. Second cues: slack dashed, front hatched, done ticked, deck state as a word. Not checked with a screen reader (NC). |
| 13 | Performance | Partial | INF | Canvases redraw on data, size or theme change; the section raster is cached per size, line, theme and mode. No frame-time measurement (NC). |
| 14 | Security / privacy | Done | CR | No secrets and no stored user data; one public HTTPS API. |
| 15 | Visual quality | Done | RP | Seaward tokens 1:1 in Day and Night, Atkinson type, 4/6/10 radii, flat panels. Today and Night plan captured beside the prototypes at 1440. |
| 16 | Testing | Partial | RP | 73 domain and view tests. Interactions driven by XTest scripts; no automated UI test suite (the App MCP was unavailable in the container). |

## Findings

| Severity | Finding | Suggested fix |
|---|---|---|
| Medium | Android not built or run in this session. | Open a PR or run the CI workflow; deploy to the Pixel 8. |
| Medium | No automated UI tests. | Script the interaction list above with the App MCP (`.mcp.json` provided). |
| Low | `docs/media/` videos and stills show the old design. | Re-record them from the current build. |
| Low | Android splash colour `#F2EEEA` is the old paper. | Set `UnoSplashScreenBackgroundColor` to `#DFE4E2` and verify it on a device. |
| Low | At Medium width the search placeholder truncates, and the clock sits right-aligned in its stack. | Shorten the placeholder below 1181 and left-align the clock block. |
| Low | Data-driven strings are English; static UI is EN/FR. | Move the `TodayViews`, `NightViews` and `Boards` strings to resources. |
| Low | Crew edits and placements are session-only. | Persist `IPlanStore` if needed. |
| Low | "Send plan to bridge" and "Brief the deck" have no recipient. | Agreed substitution. |
