# Catacombs art study

Open `Assets/Scenes/OSRPrototype.unity` and press Play. The original XY tilemaps still drive gameplay. The camera looks across the room at an angle and height points along negative Z. The rectangular flagstone courses and ossuary props are dressed for this scene. The procedural and gym scenes are unchanged.

## Camera controls

Hold Z or X, drag horizontally with the middle mouse button, or move the right stick sideways to orbit the delver. The wheel changes zoom. Movement follows the view, while a middle-button drag preserves the current aim on the board. The starting view and elevation reset when the scene restarts.

## Blender source

Open `OSR.blend` in Blender 4.2 LTS. The two collections export separately to `Assets/OSRPrototype/Models`. Preview the palette in Material Preview or set Solid shading to Attribute. The Pigment color attribute carries sRGB paint and its alpha identifies the luminous surfaces.

- **Delver** uses a hierarchy of rigid parts. At 30 fps, frames 0–60 are Idle and 61–80 are Walk. These clips animate the mantle, coat panels and rucksack. Blender shows the standing pose. Enter Play mode for the procedural steps and pole pickup.
- **DungeonKit** contains individual meshes. Keep their names and local origins. WallShell follows the exposed edges of the 0.5 m cells of the Walls tilemap. It includes the irregular crest, burial niches and their contents. Its origin is the centre of cell (0, 0). UV0 stores XY offsets in metres relative to that cell. Keep the same UV coordinates on all parts of a burial niche so they move together. Unity aligns it to the board and places the slabs and props.

After editing the Walls tilemap, save the scene and rebuild the Blender source. The generator reads the tile coordinates from the scene file. Check the hand-placed burial niches in `carve_walls` and the props in `DressCrypt` when changing the layout.

To export, select all objects in one collection and use FBX with Selected Objects, Mesh and Empty, scale 1, FBX Units Scale, -Z Forward and Y Up. Export sRGB vertex colors. For Delver leave Apply Transform off, bake the scene animation at step 1 with Simplify 0, and disable NLA Strips and All Actions. For DungeonKit enable Apply Transform and disable animation. Preserve the FBX metadata so Unity keeps the clip ranges and material remaps.

The following command regenerates the source, both FBX files and two packed linear textures (`Mineral.png` for relief and `Schist.png` for fissures, edges and pigment) from the project root. It overwrites manual edits to those files.

```sh
/Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python-exit-code 1 --python Tools/Blender/build_catacombs.py
```

Append `-- --delver-only` to skip writing the environment FBX and textures. This still rebuilds both collections in `OSR.blend`.

## Candle bearer

The character faces Blender -Y with Z up. Preserve the Body/Head/Candle/Flame hierarchy, the Staff pivot at the shaft centre and both chains beneath Body on each side (Arm/Forearm/Grip and Thigh/Shin/Boot, suffixed L or R). The limb solver reads lengths from the joint offsets and expects each segment to point down its local Z axis before posing. Staff spans ten feet (3.048 m) along X at unit scale. Keep the floor sprite length in sync for mouse picking. The gameplay probe range stays at 2.5 m.

The character's Finish UV layer encodes metal (U=1), leather (U=0.5) and cloth (V=1). Preserve it when editing. Blender previews procedural grain and highlights. Unity uses these masks with the existing mineral maps, projected in joint space. The hem cuts, linings and loose threads are geometry.

`DelverRig` advances the cloth cycle by distance travelled and solves the elbows and knees after sampling the clips. A cycle covers two steps from the delver profile. `Delver3D` drives a single shaft across pickup, carry and probing. Both hands follow points on that shaft. The interaction state changes immediately so movement and probing remain responsive. At long pickup distances the shaft slides into reach during the crouch. The candle uses the existing lantern timer and throw path.

### Animation direction

| Principles | Application |
|---|---|
| Squash and stretch, solid drawing | Compress the knees on contact and extend through the passing pose. Preserve bone lengths and the volume of the load. |
| Anticipation, staging | Draw the torso back before stooping. Turn square to the shaft and keep both grips visible. |
| Straight ahead and pose to pose, timing | Blend authored cloth poses with continuous movement. Use separate beats for reach, contact, lift and recovery. |
| Slow in and slow out, arcs | Ease into the crouch and pauses. Swing the boots and raise the hands on curved paths. |
| Follow through and overlapping action, secondary action | Let the head lead the shoulders and the pack lag behind them. Stagger the coat panels and the flicker of the flame. |
| Exaggeration, appeal | Give the idle glance a readable hold and slight overshoot. Keep the bowed profile, candle and diagonal staff distinct from above. |

To check the animation, pick up the pole at spawn, walk slowly and at full speed, then strafe while aiming. Check that the fingertips meet the shaft before lift, the ferrule reaches the probe point, and the light follows the brim. Set the candle down, pick it back up and throw it. Confirm the flame disappears on burnout.

## Visibility

The prototype uses 360-degree sight from the delver on the XY board. A surface needs both light and a clear line from the delver. The lantern can be dropped or thrown without moving the viewpoint. Candle pools and skylights remain visible after burnout only where the delver has sight. With no light the room and the traveller disappear into black.

`CryptSight` merges adjacent wall cells into axis-aligned rectangles at scene start and publishes active doors and the dropped grate each frame. `Crypt.shader` checks the sightline against those footprints before shading. The visual cutaway below never changes them. The 32 rectangle slots cover this scene's 13 static rectangles and two movable barriers. Keep the shader and C# capacities in sync if enlarging the map.

To check occlusion, stand west of the door with a lit object in the next room. Rotate the camera, then open and close the door. The object should appear only through the open passage. A lit object around the corner should stay hidden. Repeat at the grate before and after the plate is triggered.

### Camera cutaway

Dungeon3D sends the delver position to Crypt.shader after movement. The shader lowers vertices along the line of sight, leaving a continuous rim above the flagstones. The crest is centred at 3.74 m in Blender. Adjust the height in StoneVertex if you change the last profile row. A second mask removes fragments in front of the projected body, including overhanging doorways. Color, depth and normals share both operations. Collision and the shadow caster keep the original geometry. Traveller.mat excludes the player and carried items from the mask.

The cutaway samples the mineral map at two scales. Distance travelled and camera rotation advance its texture coordinates. Both the rock profile and the edge around the projected silhouette vary between approaches and settle when movement stops.

To check the effect, walk along the southern wall, pass under the gate, then take the southern route around the grate. Orbit at the doorway and a corner. Try both ends of the zoom range. Check that the delver stays visible, the wall tops return after passing and the shadows stay in place.
