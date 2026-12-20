# Lincoln LiDAR
Open Lincoln1930 in Edit mode. Select Decades of Steam > Apply Lincoln LiDAR once. Save the scene and commit the new asset, its meta file and the scene. The previous asset stays in Assets. Undo immediately to revert the scene reference. Refresh the overlay after undo.

© Environment Agency copyright and/or database right 2022. All rights reserved. Contains public sector information licensed under the Open Government Licence v3.0 https://www.nationalarchives.gov.uk/doc/open-government-licence/version/3/
Environment Agency 2022 LiDAR Composite DTM, 1 m. COG conversion by Rebalance Earth, distributed via Source Cooperative under OGL v3.0 https://source.coop/rebalance-earth/ea-dem
SK96nw, SK96ne, SK97sw, SK97se from https://data.source.coop/rebalance-earth/ea-dem/DTM_LERC_tiles.json

Modern ground model only. Check historic roads, cuttings, bridges and waterways against period surveys. The old sheet alignment still has residual error. Supersedes preview elevation only.
4097 squared, 4828.032 m side. For Unity x,z in metres, E+iN = 497032.6258 + i371411.2544 + (x+iz) exp(i 2.34053095 degrees). Bilinear from EPSG:27700 pixel centres. 1.46–77.82 m ODN. Concatenate part00 through part07, decompress gzip, integrate little-endian signed 16-bit deltas continuously from zero, divide by 100 and subtract 16 m. X increases first then Z from southwest.
