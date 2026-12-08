# Seaward · Night plan (desktop prototype) — design reference

This is a design mockup created in a visual design tool, exported as a
standalone page. Treat it as a REFERENCE MOCKUP, not production code:
the markup and inline styles carry the design's precise values — colors,
font sizes, spacing, radii, shadows, layout — which an implementation
should replicate faithfully in its own components and styling system
rather than copy wholesale.

## Contents

- `Seaward-Night-Plan.dc.html` — the artboard (a Design Component: an `<x-dc>`
  template + a small logic class). The values to replicate live in its
  inline `style="…"` attributes and the `<helmet><style>` block.
- `support.js`, `vendor/` — what the page needs to run in a browser; not part
  of the design.

## Google Fonts

Loaded from Google while online only (offline, text in them uses a fallback
font): IBM Plex Mono, IBM Plex Sans.

## Viewing

Extract the .zip, then double-click `Seaward-Night-Plan.dc.html`. What it links on the web
loads only while online. Files ending in .jsx need a compiler from the web, so
parts of the page built from them work only while online.

Opened that way, the page shows the design as it was exported. If part of it
stays blank, it may load module scripts, a script over 2 MB, or files of its
own. To see those, or your own edits to these files, open it through a local
web server: for example, run `python3 -I -m http.server --bind localhost` in
this folder, open http://localhost:8000 and click `Seaward-Night-Plan.dc.html`.

## Revisions (2026-12-08)

These follow the Impeccable critique of the original export.

- **Night theme:** follows the OS colour scheme. Add `?theme=night` or `?theme=day` to the URL (served over http) to pin one. The instrument glass is blue-black in both themes, the same as in the app.
- **Button styles:** the reset is now `:where(.sw) button`, so each button's own style applies. Before, the cursor handle, Send, station labels and jump buttons lost their colour and size.
- **Labels:**
  - Band labels show in full.
  - Narrow lane chips carry their label outside the chip.
  - Station labels on the Along profile stagger onto two rows.
- **Send button:** always states the bridge's version ("Bridge has v4" / "Send v5 · 1 change"), with the last send time and the number of unplaced stations beside it.
- **Contrast and size fixes:** deck badges, switch track and drag grip contrast; the 10–10.5px labels are now 11px.

- **Queue (second pass):**
  - Cards are grouped by station, with distance and steaming time.
  - The duration shows as text, and the progress-like bar is gone.
  - "First fit" is now "Earliest window".
  - "Place all at their windows" places the queue in order; one Undo takes back the batch.
- **Along card:** the profile fills the card and has a depth scale.
- **Reduce motion:** moved to the side rail.
- **Third pass:**
  - The jump buttons stay on one row.
  - The sidebar count hides when the queue is empty.
  - "Place all" asks first, in the footer, when it would push a station past the front.

**Editing:** `vendor/open-from-disk.js` embeds a copy of the page and swaps it in at `file:` addresses. After editing `Seaward-Night-Plan.dc.html`, run `python tools/sync-embed.py` to update that embedded copy, or the double-clicked page shows the old version.
