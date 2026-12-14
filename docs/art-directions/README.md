# OSR Dungeon visual directions

**Current review** — [Lantern lighting and material studies](lantern/README.md) for the ink and pixel directions.

**Rotation study** — [Test the orthographic rotation and wall edges](plan-view/index.html). These four interactive OSR studies supersede the earlier mockups for camera and character decisions. See [Unity notes](plan-view/README.md).

**Earlier screenshot studies** — [Compare the four overhead concepts](overhead/index.html) with the [original Unity capture](overhead/00-unity.png) from Gym, Chapel and Crypt. Keep the existing vertical orthographic camera. The earlier boards below are references for materials and poses only.

The overhead concepts are illustrative edits of a reduced copy of the 4K Play Mode frame. They omit station labels and brighten the surroundings. Object sizes and lighting vary slightly. Preserve the actual camera, gameplay visibility, collisions and routes in Unity, including the side passages shown as water in the flooded concept.

These are concept illustrations for review. Each uses a deliberately closer, more oblique view than the current overhead camera to show the full body. The pose strips illustrate movement without equipment. Test the chosen look at gameplay zoom with both tools equipped before producing a tileset.

## 1. Royal crypt · pixel art

![Royal crypt](01-royal-crypt.png)

Use chipped slate, heraldry and broken monuments to distinguish rooms. The plate has a strong rim. Keep that contrast and separate the lantern and pole silhouettes, which overlap in this sketch. This is the closest fit for the current 2D tile workflow.

## 2. Ink archive · printed illustration

![Ink archive](02-ink-archive.png)

Use hatch density to describe light and reserve red for landmarks. Keep the floor nearly free of hatching where players need to spot thin lines and tracks. Check the texture for shimmer during camera movement.

## 3. Flooded cloister · painted ruins

![Flooded cloister](03-flooded-cloister.png)

Use turquoise channels, a broken bridge and giant roots as navigation cues. Keep blossoms and reflections at the edges. Test a much darker ambient pass so lantern loss still matters.

## 4. Clockwork foundry · miniature diorama

![Clockwork foundry](04-clockwork-foundry.png)

Use ceramic brick, copper, grating and machinery to give rooms a recognizable purpose. The sculpted silhouette reads well during a fall. Test pre-rendered directional sprites before considering a change of renderer. Check that tall walls never hide the feet or pole tip.

## Proposed first comparison in Unity after selection

- Build one short route with two visually distinct rooms. Keep the same pressure plate and grate clues in both. Compare the rooms at full and low lantern fuel.
- Extend the visual rig with upper arms, forearms, hands, thighs, shins and boots. Preserve the existing body collider, aim and reach. Use separate grips and keep the lantern light attached to the visible lantern.
- Use DelverGait for steps and DelverHold for a stumble, fall, grounded pose and recovery. Keep the existing hold duration. A stumble can recover without a fall. DelverFall handles travel into pits separately.
- Check walking sideways and backwards while aiming, getting up next to a wall, and probing with either lantern state. Verify that a player can distinguish the rooms and locate the plate at normal zoom.
