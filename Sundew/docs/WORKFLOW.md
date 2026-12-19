# Reproduce the synthetic block study

## Software and settings

Windows; Rhino 8.35 development target with Grasshopper; Sundew 0.2.3 source in this repository. The saved example was made with Sundew 0.2.2.0. No QGIS steps or plugins apply. The model uses **metres**, world **+Y as north**, an **84 × 60 m** flat region, **1 m** sample grid, **1.5 m** evaluation height, **512 Fibonacci sky directions** and cosine weighting. The sun study uses **37.5666 N, 126.9789 E, UTC+9, 21 March 2026, 09:00–17:00, 15 minute steps**. Full recorded controls are in `example/Study_Settings.json`.

## Run in order

1. Build and install the four Sundew assemblies as described in the root README. Restart Rhino.
2. Open `example/Demonstration.3dm`, then `example/Demonstration.gh`. Keep units in metres. The canvas has numbered groups from shared inputs through export. The Rhino file provides the synthetic option meshes and context; the Grasshopper file stores the analysis wiring.
3. In **Study Settings**, check the region, grid, height, rays, obstruction meshes and separate vegetation input. A is an enclosed ring, B opens a south gateway, C keeps the gateway and redistributes height; BV uses B buildings plus vegetation. Keep the sampling settings identical when comparing options.
4. In **Sunlight Settings**, check the coordinates, UTC offset, date, hours and 15 minute interval. Daylight saving is not applied. This produces direct sunlight hours, not a weather-adjusted quantity.
5. Set **RUN ALL OPTIONS** from `False` to `True`, wait for all four studies to report `Completed`, then return it to `False`. A held `True` does not rerun. After reopening, explicitly run again; saved cached values should not be treated as a fresh analysis.
6. Enable one **Heatmap** preview at a time. Select standard SVF for A, B and C, or direct sunlight hours for the sun map. Use a fixed 0–1 SVF scale or 0–8 hour sun scale when comparing images. Set the matching Rhino option layers visible.
7. Use **Baseline** on A and **Compare Designs** for B−A and C−A. The difference is current minus baseline; values are compared only at compatible locations and settings. A fixed ±0.20 display scale was used for the original presentation.
8. Use **Zone Analysis** for courtyard, gateway and open plaza tables; **Route Analysis** for the B pedestrian transect; **Inspect Point** and **Sky Visualisation** for a selected sample; **Vegetation View** for the B/BV comparison. These presentation operations reuse completed results without rerunning sky rays.
9. In **Export Results**, replace any saved absolute output path with a writable directory on your machine. Set its export toggle `False` to `True` to write CSV/JSON data and metadata. Export uses a full base filename. Core and sun groups are separate; the geometry group produces 3DM. Set the toggle back to `False` before a new export.

## Output traceability

| Map or table | Producing step/component | Source result / export |
| --- | --- | --- |
| A, B and C SVF heatmaps | 5–6, Run Study → Heatmap, metric 0 | Option A/B/C core CSV or JSON via step 9 |
| B direct sunlight map | 4–6, Sunlight Settings → Run Study Sun → Heatmap | B sun CSV or JSON via step 9 |
| B−A and C−A SVF difference maps | 7, Baseline → Compare Designs → Heatmap | Difference CSV or JSON via step 9 |
| Courtyard, gateway, open plaza summary table | 8, Zone Analysis | Zone CSV or JSON via step 9; reference values in `example/Summary.json` |
| Pedestrian route chart/table | 8, Route Analysis | Route CSV or JSON via step 9; reference count and length in `example/Summary.json` |
| Point sky map, dome and ray view | 8, Inspect Point → Sky Visualisation | Cached B study result and selected Rhino point |
| Vegetation inclusive heatmap and ray classes | 3, 5, 8, separate vegetation meshes → Vegetation View | BV core and vegetation CSV or JSON via step 9 |
| Per-sample data and metadata tables | 9, Export Results | CSV/JSON files written to the selected local output directory |

The included `example/Summary.json` is a **reference from version 0.2.2.0**, not the output of a fresh run with 0.2.3. Check component status and newly exported files before using newly generated numbers in a report. Invalid samples stay explicitly invalid; do not fill them with zero. The old raster exporter could show invalid markers, so use the native Grasshopper/Rhino view for report map captures.
