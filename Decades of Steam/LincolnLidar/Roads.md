# Lincoln road layout study

Save WithamStudy after building the Canwick junction. In the Unity editor select Decades of Steam → Lincoln Road Network → Build. Wait for the progress bar to finish. The camera returns to the Canwick junction. Road Overview frames the terrain and Road Views has five local shortcuts. Repeating the network command with the generated parent present only recentres the view.

The generator creates a new terrain asset under Assets/WithamStudy and disables the three earlier road renderers and mesh colliders. It leaves field planting and water objects alone. Undo immediately after building to return to the previous layout, or reopen the previously saved scene without saving the new version. Successful builds leave generated assets on disk even after an undo.

## Accuracy and scope

This is a layout preview for 1930 based on the supplied 1932 edition Ordnance Survey map scans, Lincolnshire LXX.2, .3, .6, .7, .10 and .11, via the National Library of Scotland. Reference images courtesy of the National Library of Scotland, https://maps.nls.uk/ . Heights are derived from the project's modern Environment Agency LiDAR data. Contains public sector information licensed under the Open Government Licence v3.0.

100 polylines including the existing Canwick sections total approximately 75.3 km before merging overlaps. Two road groups are separated at the river. Bridge decks, crossings with railways, street furniture, kerbs, street-specific materials and the rest of the lanes remain unfinished. Treat route centres, particularly side streets, as rough interpretations. Several areas have been interpolated. The scan alignment alone can differ by tens of metres. Widths and aggregate surface are assumptions. Check against individual sheets before placing buildings. The generated meshes include colliders. Sharp gradient changes, terrain clipping, visibility at distance and vehicle handling need testing in Unity.

## Rebuilding the profile data

From Assets/Editor run python3 "../../LincolnLidar/bake_roads.py" /path/to/h.npy with NumPy and SciPy installed. The original north-first 4097 square height array in metres is required. LincolnStreets.txt uses pixel coordinates on the 2400 square LincolnMap.jpg. CanwickHill.csv and CanwickRoute.csv use metres. The script smooths bends, samples every four metres or less, blends elevation around joins, then limits sampled centreline grades to 14 percent before centimetre rounding. This limit is a modelling assumption and does not constrain every mesh triangle.

LincolnProfiles.txt is a base64 encoded gzip stream of little-endian records. Each record contains width in cm and point count as unsigned 16-bit integers, first XYZ stored in X,Z,Y order as signed 32-bit centimetres, then signed 16-bit deltas. The editor fits the road and collider surfaces on the terrain sampling grid and blends the verges into the landscape.
