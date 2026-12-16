# Catacombs art study

Open `Assets/Scenes/OSRPrototype.unity` and press Play. The original XY tilemaps still drive gameplay. The camera looks across the room at an angle and height points along negative Z. The worn flagstone courses and ossuary props are dressed for this scene. Gym shares this view and has its own modular kit. MegadungeonPlay still uses the procedural tile view.

## Camera controls

The perspective view faces north at a fixed 24° tilt from vertical. The camera sits 24 m from the focus plane. Wheel zoom changes the field of view, with a default half-height of 3.98 m at that plane. Pointer motion projects back onto the XY board along the ray through the cursor. Gym follows the player along both axes, including the detached pits.

## Blender source

Open `OSR.blend` in Blender 4.2 LTS. The two collections export separately to `Assets/OSRPrototype/Models`. Preview the palette in Material Preview or set Solid shading to Attribute. The Pigment color attribute carries sRGB paint and its alpha identifies the luminous surfaces.

- **Delver** uses a hierarchy of rigid parts. At 30 fps, frames 0–60 are Idle and 61–80 are Walk. These clips animate the mantle, coat panels and rucksack. Blender shows the standing pose. Enter Play mode for the procedural steps and pole pickup.
- **DungeonKit** contains individual meshes. Keep their names and local origins. WallShell follows the exposed edges of the 0.5 m cells of the Walls tilemap. Its origin is the centre of cell (0, 0). All adjoining cells share one surface with a shallow bevel and a slightly uneven crest at 2.74 m.

The six Floor meshes use a normalized Slab UV layer. Keep it aligned with the edges so the shader can wear down the joints after static batching. The floor uses mostly square slabs with occasional wider stones. The same packed mineral textures drive the worn paving and the interrupted seams in WallShell. Dampness follows a broad world-space pattern across joints. Dust collects in the seams, with smoother patches on the centres of worn slabs. The generator samples each half-metre wall cell six times per axis and limits the inward bevel to keep the crest from folding over itself.

After editing the Walls tilemap, save the scene and rebuild the Blender source. The generator reads the tile coordinates from the scene file. Check the props in `DressCrypt` when changing the layout.

To export, select all objects in one collection and use FBX with Selected Objects, Mesh and Empty, scale 1, FBX Units Scale, -Z Forward and Y Up. Export sRGB vertex colors. For Delver leave Apply Transform off, bake the scene animation at step 1 with Simplify 0, and disable NLA Strips and All Actions. For DungeonKit enable Apply Transform and disable animation. Preserve the FBX metadata so Unity keeps the clip ranges and material remaps.

The following command regenerates the source, both FBX files and two packed linear textures (`Mineral.png` for relief and `Schist.png` for fissures, edges and pigment) from the project root. It overwrites manual edits to those files.

```sh
/Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python-exit-code 1 --python Tools/Blender/build_catacombs.py
```

Append `-- --delver-only` to skip writing the environment FBX and textures. This still rebuilds both collections in `OSR.blend`.

## Candle bearer

The character faces Blender -Y with Z up. Preserve the Body/Head/Candle/Flame hierarchy, the Staff pivot at the shaft centre and both chains beneath Body on each side (Arm/Forearm/Grip and Thigh/Shin/Boot, suffixed L or R). The limb solver reads lengths from the joint offsets and expects each segment to point down its local Z axis before posing. Staff spans ten feet (3.048 m) along X at unit scale. Keep the floor sprite length in sync for mouse picking. The gameplay probe range stays at 2.5 m.

The character's Finish UV layer encodes metal (U=1), leather (U=0.5) and cloth (V=1). Preserve it when editing. Blender previews procedural grain and highlights. Unity uses these masks with the existing mineral maps, projected in joint space.

`DelverRig` advances the cloth cycle by distance travelled and solves the elbows and knees after sampling the clips. A cycle covers two profile steps multiplied by the body scale. `Delver3D` drives a single shaft across pickup, carry and probing. Both hands follow points on that shaft. The interaction state changes immediately so movement and probing remain responsive. At long pickup distances the shaft slides into reach during the crouch. The candle uses the existing lantern timer and throw path.

The lamp flame has three tongues and seven embers in one mesh. Its Finish UV layer stores normalized height in U and ember phase in V. Keep the vertex alpha at zero. The vertex shader bends the tips and lifts the sparks in the colour, depth and normals passes. The lamp transform still drives the light, and the same sight check clips the moving flame. The pavement samples the lamp shadow at multiple offsets in world space so the edge broadens with distance from the wick.

### Changing body proportions

In OSRPrototype, open **Delver → Delver 3D → Proportions**. The scene stores the baseline values. Each new game and restart rolls body scale by up to ±10%, limb lengths, torso length and head size by ±12%, and overall thickness by ±15%. Leg and arm thickness each get an additional ±4% variation. All values stay within the slider limits.

During Play, the sliders and `Delver3D.Proportions` show the current traveller's values. Adjust them live or edit the baseline outside Play mode.

- Body Scale sets the overall size, stride and grip spacing without scaling the staff or lamp.
- Leg Length changes hip height and both leg segments. Torso Length moves the shoulders, pack and head. Arm Length changes the reach used by the hand solver.
- Leg Thickness, Torso Thickness and Arm Thickness control the cross sections independently. Head Size also moves the candle socket while the candle keeps its size.
- Keep the Shape meshes as children of their limb joints. Only the meshes receive non-uniform scale. The solver reads the joint offsets and poses the chains after sampling the clips. The XY collider, tool length, fuel and movement rules remain unchanged.

### Tuning the cautious walk

In OSRPrototype, select **Delver → Delver 3D → Motion**. Edit the sliders during Play to preview them. Save persistent changes on the scene instance outside Play. Systems that respond to conditions can adjust the same per-character values through `Delver3D.Motion`.

| Control | Effect |
|---|---|
| Pace | Multiplier on the 3D player's actual movement speed. At 0.38, a 3.2 m/s profile gives 1.22 m/s or about 2.94 steps per second at the default body scale. |
| Caution | Lowers the hips and hands, softens vertical motion and reduces footstep volume. |
| Lean | Forward hunch and additional lean into movement, including strafing. |
| Weight Shift | Sideways transfer of weight and counterrotation of the shoulders. |
| Foot Lift | Height and roll of the swinging boot. |
| Look Around | Strength of the head turns, which fade when probing or picking up the pole. |
| Idle Sway | Side-to-side sway and forward rocking. Breathing remains independent. |
| Idle Tempo | Speed of the breathing, glances and weight changes. |

The stance foot stays planted as the other boot swings through. The same distance clock triggers the 3D footstep sounds. The base movement profile and 2D walk retain their own tuning.

### Pole clearance

`PoleClearance` uses the full wall footprints with a margin for rock relief, the visible dimensions of the active door leaf and grate, and boxes for the jambs and lintel. Keep `AddFrame` in sync with the procedural Frame model.

`Dungeon3D` registers the static dressing, rubble, seal, track and pressure plate with `AddProp` after placement. For each readable mesh it builds a world-space box from the transformed vertices once, padded by 36 mm for the shaft. This lets the pole clear the rim of a barrel or the top of a candle cluster. The box covers the entire group, including gaps between bones. When adding a static object, place it through `DressCrypt` or call `AddProp` after setting its final transform. Moving barriers use `AddGate` instead.

`DelverRig` checks free space on both sides of the hands. It slides the grip, pitches the shaft and aligns it with open doorways. The arms retain some reach for the next turn. When interpolation would catch a corner, the solver tries small changes around the previous shaft axis. A probe over low clutter can raise the tip while preserving its XY target. Clearance takes priority if the full-length shaft cannot reach the requested contact. The existing XY interaction and trap rules still determine the gameplay result.

To check a layout change, sweep the tip over both barrels near spawn and probe their tops. Turn beside a closed door, open it and approach along each jamb. Stop under the lintel and turn in both directions. Repeat at the dropped grate and in a corner. Watch the rear cap as well as the tip, check both hands during the turn, then confirm normal carry resumes in open space.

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

Set **Mist drift** on the CryptAir material to change the speed in metres per second. The default is 0.058. Zero freezes the mist. The two layers drift at different speeds across a fixed plane. Fine grain and the sight boundary stay anchored to the room. Movement only changes the colour of the opaque background and adds haze over visible stone.

The prototype uses 360-degree sight from the delver on the XY board. Direct lighting and visible props require a clear line from the delver. The lantern can be dropped or thrown without moving the viewpoint. Candle pools and skylights remain visible after burnout only where the delver has sight. The carried flame adds a cool bounce to the visible stone. This falls off with the remaining light radius and stops on burnout or release. The traveller retains a faint silhouette in darkness. The occlusion marker remains available behind obstacles.

The first slab shows a worn crest, including where two rectangles meet. Unseen masonry, flagstones and props are discarded in the colour, depth and normals passes. The shadow caster pass keeps the solid shell. The centre and four corners of each small decoration are tested on the XY board to skip fully occluded props before drawing shadows. Votive lights and a released lantern require a clear path to the delver, including when a light has no shadow atlas allocation. Catacomb air projects grey mist onto a fixed plane at crest height. Its blue gradient follows the view and has no dependency on hidden lights or surfaces. The air pass uses the coverage of nearby lit pixels to soften the boundary from the visible side. It samples opacity only, so no colour can bleed into a hidden pixel. There is no map memory.

`CryptSight` merges adjacent wall cells into axis-aligned rectangles at scene start and publishes active doors and the dropped grate each frame. `Crypt.shader` checks the sightline against those footprints before shading. `SightSectors` indexes the merged walls and fixed gate sockets in 5 m squares. The view query encloses the observer, floor, wall crests and corner feather. It refreshes on sector crossings, including camera jumps and zoom changes. Long walls occur once in the selection. Only local gates need a state check each frame. A growing RGBAFloat texture stores one rectangle per texel with 256 texels per row. The three visibility passes share this data. Texture uploads occur when the selection or gate footprints change. Build the index after painting the tilemap and registering the doors. A new layout needs a new index. The cost of the shader loop depends on the number of nearby obstacles and increases when zooming out.

To check occlusion, stand west of the door with a lit object in the next room. Open and close the door. The object should appear only through the open passage. A lit object around the corner should stay hidden. Repeat at the grate before and after the plate is triggered. For a mist regression check, capture the same frame twice with and without the hidden props. Compare the images within each pair at several animation times. The mist should move between times and the two images at each time should match. Leave the lamp in the next room and shut the door again. Its flame, sparks and glow should vanish together and return on reopening.

### Seeing the traveller behind stone

The crest takes reflected colour from the visible face of the slab using the existing lights and shadow maps. A small circle cast keeps the carried light outside walls when the traveller leans forward. The shell stays at full height in the colour, depth, normals and shadow passes. The Catacomb material writes stencil bit zero for visible scenery and clears it for the traveller. Two transparent draws use the same posed meshes. The first tints only pixels behind scenery and clears that bit, then the expanded hull traces the remaining edge. The silhouette excludes the candle and staff so dropped equipment stays subject to normal sight and light rules.

Walk along the southern wall, pass under the gate and try both ends of the zoom range. The outline should follow only the obscured parts of the body and disappear when the view clears.

## Gym

Open **OSR → Open Gym** and press Play. The teleport hub is west of spawn. The eight destinations exercise doors, the pressure plate, both trapdoors, the tripwire, tracks, movable furniture and fire. **OSR → Rebuild Gym Stations** rebuilds the scene objects and reconnects Gym3D. Keep each furniture prefab name identical to its mesh name. Movable meshes inherit rotation and scale from the original rigid bodies. The old sprites remain available for picking, animation timing and state changes.

Open `Gym.blend` to edit the separate GymKit collection. It shares the Crypt palette, origins and export settings of DungeonKit. The 21 furnishings use the collision footprints of their prefabs. The lever pivot is the axle, hatch and well origins coincide, and the print and smear meshes use the colour and lifetime from the track pool. Flagstones are batched by area at runtime with openings under the lids. The foreground parapets are one quarter of the normal wall height to keep the controls and spills readable. A pole in a hinge lies along the passage so its ends clear both walls.

After changing the layout, save Gym.unity and regenerate its shell from the Walls tilemap. Check the dressing and fissure positions in `Gym3D.DressHall`. The following command overwrites only Gym.blend and GymKit.fbx. It loads the modelling helpers from build_catacombs.py and the modules from build_gym.py.

```sh
/Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python-exit-code 1 --python Tools/Blender/build_catacombs.py -- --gym-only
```
