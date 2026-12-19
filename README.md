# Walking Comfort in Singapore

**Walking Route Quality Index (WRQI) · SUTD 02.528 Urban Data Analytics · GIS final project**

When is a more comfortable walk worth a detour? We compare 240 walking routes across 84 origin–destination groups in Singapore. The interactive dashboard lets you change how much route efficiency, thermal comfort and visual comfort matter, then see which routes gain or lose ground.

## Explore the results

1. Choose **Code → Download ZIP** on GitHub and extract the folder.
2. Open the [WRQI Decision Studio HTML file](dashboard/WRQI_Decision_Studio_Presentation_Clean_v6.html) in a browser. The route scores are built in.
3. In **Overview**, select **Import GeoJSON** and choose [data/routes.geojson](data/routes.geojson) to draw the routes. Use **Offline grid** if you have no internet connection.
4. In **Route Comparison**, compare alternatives for one trip. Then use **Sensitivity Analysis** to see how often a longer route wins as you change the weights.

## Methods and materials

| Component | What it covers |
| --- | --- |
| [Python notebook](analysis/Merged_Footpath_HDB_WalkingRoutes.ipynb) | Footpath network cleaning, HDB footprint processing, walking routes and sensitivity analysis |
| [QGIS steps log](method/QGIS%20Steps%20Log%20-%20Yippie.pdf) | Manual checks and GIS processing steps |
| [Route geometry](data/routes.geojson) | Walking paths in longitude and latitude, keyed by `route_name` and `route_rank` |
| [Sundew](Sundew/README.md) | Rhino and Grasshopper tools for sky view factor and sunlight analysis, with a separate synthetic block example. Run its build and test commands from the `Sundew/` folder. |

The dashboard runs independently of Python, QGIS and Rhino. Re-running the notebook requires the input datasets referenced in its cells. Some OneMap steps may also require a personal API token.

### Route coverage

The original GeoJSON contains 241 features. All 240 routes in the dashboard match a feature by name and rank. The extra geometry, `205-D` rank 3, has no corresponding score in the dashboard. Use the dashboard’s 240 routes for comparisons.
