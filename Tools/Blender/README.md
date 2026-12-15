# OSR prototype models

Open `OSR.blend` in Blender 4.2 LTS. The two collections export separately to `Assets/OSRPrototype/Models`. Unity uses the FBX files directly. The original tilemaps and gameplay objects in `Assets/Scenes/OSRPrototype.unity` are the layout source. Press Play to see the 3D view.

- **Delver** uses a hierarchy of rigid parts. At 30 fps, frames 0–60 are Idle and 61–80 are Walk. Keep the Stride pivot and Body/ArmL/GripL and Body/ArmR/GripR attachment paths. The walk is in place. Unity steers the legs independently of the upper body.
- **DungeonKit** contains individual meshes. Keep their names and local origins. Each floor and wall module occupies a 0.5 m square. Unity replaces the positions in the display layout with the tile and interaction positions.

To export, select all objects in one collection and use FBX with Selected Objects, Mesh and Empty, scale 1, FBX Units Scale, -Z Forward and Y Up. For Delver leave Apply Transform off, bake the scene animation at step 1 with Simplify 0, and disable NLA Strips and All Actions. For DungeonKit enable Apply Transform and disable animation. Preserve the FBX metadata so Unity keeps the clip ranges and material remaps.
