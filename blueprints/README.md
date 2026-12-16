# Interactive base blueprints

Two self-contained, **interactive** web pages that help you plan a Stationeers base. They pair with the
**Base Analytics** mod but also work standalone (offline) in any browser.

| Page | What it is |
|------|------------|
| [`index.html`](index.html) | **Live base dashboard + blueprint.** An interactive, top-down view of your base that reads live data from the Base Analytics mod (grade, power, air, alerts, "fix now"). Falls back to clearly-marked demo data when the mod isn't running. |
| [`beginner.html`](beginner.html) | **Beginner base blueprint — any planet.** Pick your world (Moon, Mars, Europa, Vulcan, Mimas, Venus) and reveal a suggested starter-base layout, build order, and per-room build notes tailored to that planet. |

## Run them

```bash
python serve.py          # default port 8781
python serve.py 8071     # or any port you like
```

Then open:

- **Dashboard / blueprint:** <http://localhost:8071/>
- **Beginner blueprint:** <http://localhost:8071/beginner.html>

`serve.py` is a tiny loopback-only (127.0.0.1) server. It serves the `.html` pages and proxies `/api/*`
to the Base Analytics mod on `http://localhost:8780`, so the browser fetches same-origin (no CORS) and
your base data never leaves the machine.

> No Python packages required — just Python 3 (standard library only).

## `index.html` — live dashboard + blueprint

- Interactive, top-down base view with the mod's live readings.
- Pulls from the mod's JSON API at `http://localhost:8780/api/state` via the `serve.py` proxy.
- If the mod isn't running (or the web server is off), the page shows **demo data**, clearly marked, so
  you can still explore the layout.
- To get live data: run Stationeers with the Base Analytics mod enabled and its web server on (default
  port `8780`), load a save, then refresh the page.

## `beginner.html` — beginner blueprint for any planet

- **Opt-in, no spoilers.** Nothing is shown until you pick a planet and click **Reveal**; a **Hide**
  button tucks it away again. Experienced players can ignore it entirely.
- **Planet-aware.** The hazard banner, the power / air / water build-order hints, and each room's
  "On *planet*:" note all adapt to the world you chose — e.g. *solar is king* on the Moon vs.
  *cooling, not heating* on Vulcan. Switching planet after revealing updates everything live.
- **Seven universal rooms** (airlock, habitat, atmospherics, power, water, hydroponics, workshop) with a
  build order you follow top-to-bottom so you never suffocate, freeze, or run out of power.
- Fully **offline** — the planet is your choice, not read from a save, so there's no live-data
  dependency and nothing to spoil.

Planet facts are a starter guide; exact conditions can vary with game updates and your landing spot.

## Files

| File | Purpose |
|------|---------|
| `index.html` | Live dashboard + interactive blueprint (reads the mod API). |
| `beginner.html` | Multi-planet beginner blueprint (standalone, opt-in). |
| `serve.py` | Loopback static server + `/api/*` proxy to the mod. |
| `state.json` | Sample/demo state for offline preview. |
