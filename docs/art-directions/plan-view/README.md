# OSR Dungeon · Plan view

[Open the offline study](index.html). Switch looks with 1–4, aim with the pointer or arrow keys, cross to the other side, toggle wall edges and the grid, or compare the standing and prone silhouettes. The HTML canvas is only an art review tool. The target remains Unity 6, URP 2D and the existing gameplay.

| Study | Proposed Unity implementation |
| --- | --- |
| [Pen and ink](1.png) | Inked tile variants with a dark core and opposing hatch strips. Layer a dither mask over unlit parchment to keep exploration dark. |
| [Eight colours](2.png) | Point-filtered sprites and palette mapping after lighting. Test aliasing on the rotating pole at native play size. |
| [Chiaroscuro](3.png) | Textured stone, separate contact shadows and the existing Light2D lantern. Use the shadow caster for the actual dungeon layout. |
| [Cut shadows](4.png) | Flat silhouettes, thresholded lighting, an asymmetric scarf and enlarged gloves for readable turns. |

## Fixed camera and body

Keep CameraFollow unchanged. The crown of the hood is the centre of a plan-view silhouette. Rotate the art around local Z with DelverAim, whose local up is forward. Put elbow and knee joints under the visual rig. Drive steps with DelverGait. On a knockdown, extend the silhouette along the ground, separate the limbs and recover during DelverHold. Keep collision and interaction origins independent of pose. The browser study only demonstrates the visual transition and shortens the visible pole at wall cells. Use the existing contact query in Unity.

## One wall tile, two exposed edges

A vertical surface projects to a line in a true overhead view. Draw shallow bevels inside the wall footprint. In this example a straight 80-unit tile allocates 23 units to each exposed edge and 34 to the cap. A 16 px test tile could use 4 / 8 / 4. North has inlays and south has iron rings. At corners join the bevels diagonally. Use the four existing neighbour bits in DungeonTerrainTile and skip any edge adjacent to another wall. Keep one collider and shadow caster on the structural map. Decorative layers have neither.

WallVisibility currently tints a whole cell. For different illumination on opposing edges, retain visibility per exposed direction and apply the result to separate edge sprites. Keep artwork on the hidden side dark. The preview uses illustrative lighting, not a Unity visibility test. Verify corners, doorways, T junctions, low fuel, and a light on either side in Gym before applying the style to generated levels.
