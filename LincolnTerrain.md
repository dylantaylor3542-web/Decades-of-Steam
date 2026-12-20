# Lincoln terrain preview
In Unity open a fresh Basic URP scene, then select Decades of Steam > Create Lincoln Terrain. Save as a new scene. Frame the selected terrain with F. Increase camera far clipping for long views. The main camera may start underground. The editor command creates a terrain asset and collider. Undo removes the object but leaves its saved asset.

Modern approximation for 1930 planning only. No buildings or roads. Mapzen Terrain Tiles via AWS Open Data, Terrarium zoom 12, x 2041–2042, y 1329–1330. https://registry.opendata.aws/terrain-tiles/ • https://github.com/tilezen/joerd/blob/master/docs/attribution.md
Check underlying data attribution before distribution. Estimated British National Grid centre E497033 N371411 (revised) from a four-point fit. Map +X is 2.34 degrees north of grid east, +Z is 2.34 degrees west of grid north. Width 4828.032 m. Bilinear samples every 18.8595 m from roughly 23 m source pixels. Base64 little-endian uint16 rows from southwest going east then north. Metres = value / 512 - 16. Replace with surveyed ground data before laying track or calibrating gradients.

## Revised alignment
In Lincoln1930, use Decades of Steam > Align Lincoln Terrain once, then save the scene. This creates a separate terrain asset, switches the collider and terrain together and resets the overlay offsets. Undo the scene change to revert and refresh the overlay. Original assets are retained.

Approximate hand-picked controls in the 2400 px mosaic (top-left origin), British National Grid metres:

| Landmark | pixel x,y | E,N | reference |
|---|---|---|---|
| West Common grandstand |650,970|495918,371838|Lincolnshire HER MLI94021|
| High Bridge |1445,1333|497514,371158|Lincolnshire HER scheduled monument|
| Newport Arch |1522,858|497650,372120|Lincolnshire HER ELI1891|
| Canwick Hall |2071,2036|498866,369804|Lincolnshire HER ELI1658|

Fixed scale 2.01168 m/pixel. Least squares rigid fit. Residuals about 5–23 m on these same points, not independent accuracy. No extra elevation resolution. Avoid detailed engineering work until independently checked.
