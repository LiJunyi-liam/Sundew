# Data sources and acquisition

| Input | Provider / year or version | Link and acquisition | Use |
| --- | --- | --- | --- |
| Synthetic 84 × 60 m urban block, building options A/B/C, five trees, three zones, route and inspection point | Created by the Sundew project team, 2026 | Included as `example/Demonstration.3dm` and internalized geometry in `example/Demonstration.gh`. Open the Rhino model before the Grasshopper file. | Complete geometry for the reproducible example. No external spatial dataset is required. |
| Seoul solar coordinates (37.5666° N, 126.9789° E) and UTC+9 standard time | Project-assigned scenario parameters, 2026 | Recorded in `example/Study_Settings.json`. Entered directly in the Grasshopper Sunlight Settings component; no downloaded weather file. | Geometric sun position for 21 March 2026, 09:00–17:00. |
| Sundew source code | Project team, version 0.2.3 | Included under `src/`; compile with `build.ps1`. | Analysis and export components. |
| Rhino 8 / Grasshopper SDK | McNeel, Rhino 8.35 development target | Obtain [Rhino 8 from McNeel's archive](https://www.rhino3d.com/download/archive/rhino/8/latest/); Grasshopper is included with Rhino 8. | Open the model and canvas, compile against the installed SDK. |
| .NET 8 runtime | Microsoft, major version 8 | Obtain from [Microsoft](https://dotnet.microsoft.com/download/dotnet/8.0), if not already installed. | Build and run Sundew. |

No third-party raw data, base map, satellite image, terrain dataset, or QGIS layer is part of this example. The `.3dm` file contains synthetic study geometry created by the group, not an unprocessed third-party dataset.

**Other studies in the local project:** the actual-site tower material is excluded because the original spatial-data provider, publication year, download link, and redistribution status have not been established. Add those details and an acquisition procedure before using that study in a submitted repository. Do not upload its source model as a substitute for provenance.
