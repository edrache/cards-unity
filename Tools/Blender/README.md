# Catacombs art study

Open `Assets/Scenes/OSRPrototype.unity` and press Play. The original XY tilemaps still drive gameplay. The camera looks across the room at an angle and height points along negative Z. The rectangular flagstone courses and ossuary props are dressed for this scene. The procedural and gym scenes are unchanged.

## Blender source

Open `OSR.blend` in Blender 4.2 LTS. The two collections export separately to `Assets/OSRPrototype/Models`. Preview the palette in Material Preview or set Solid shading to Attribute. The Pigment color attribute carries sRGB paint and its alpha identifies the luminous surfaces.

- **Delver** uses a hierarchy of rigid parts. At 30 fps, frames 0–60 are Idle and 61–80 are Walk. Keep the Stride pivot and Body/ArmL/GripL and Body/ArmR/GripR attachment paths. The walk is in place. Unity steers the legs independently of the upper body.
- **DungeonKit** contains individual meshes. Keep their names and local origins. Wall modules occupy a 0.5 m square. Unity positions the wall sections, slabs, outcrops and props in the room.

To export, select all objects in one collection and use FBX with Selected Objects, Mesh and Empty, scale 1, FBX Units Scale, -Z Forward and Y Up. Export sRGB vertex colors. For Delver leave Apply Transform off, bake the scene animation at step 1 with Simplify 0, and disable NLA Strips and All Actions. For DungeonKit enable Apply Transform and disable animation. Preserve the FBX metadata so Unity keeps the clip ranges and material remaps.

The following command regenerates the source, both FBX files and the packed mineral relief map from the project root. It overwrites manual edits to those files.

```sh
/Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python-exit-code 1 --python Tools/Blender/build_catacombs.py
```

## Visibility

Dungeon3D sends the delver position to Crypt.shader after movement. Wall and crag pivots must remain separate so each rock can sink out of the camera's way. A second mask removes fragments in front of the projected body, including overhanging doorways. Color, depth and normals share both operations. Collision and the shadow caster keep the original geometry. Traveller.mat excludes the player and carried items from the mask.

To check the effect, walk along the southern wall, pass under the gate, then take the southern route around the grate. Try both ends of the zoom range. Check that the delver stays visible, the wall tops return after passing and the shadows stay in place.
