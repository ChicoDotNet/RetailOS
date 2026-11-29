# RetailOS visual reference (I02)

Canonical semantic colors, typography, spacing, radii, density and operational states: tokens.json. Native hosts will consume or deterministically transform the same contract in I03/I04. Forced colors use platform overrides; token contrast is not full WCAG conformance.

From repo root, run `python -m http.server 8080 --bind 127.0.0.1 --directory design` and open http://127.0.0.1:8080/preview/. No Internet dependencies; do not expose this test server publicly. Try light/dark/system, touch/normal/compact, keyboard navigation, zoom and validation. Reference only, no live data.

Run `node design/verify-tokens.mjs` (Node 22+). It checks named contrast pairs and operational state text/contrast, target density. Native focus and UI automation remain pending. Integrate token gate into shared CI once I01 is accepted.
