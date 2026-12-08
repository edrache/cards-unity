# OSR Dungeon

OSR Dungeon is a top-down 2D dungeon RPG for an existing Unity project. Players survive by reading the environment, using tools, managing expedition supplies, and getting treasure back out. Combat is a last resort.

## Start here

- Read [Game Design](Documentation/GAME_DESIGN.md) for confirmed decisions, hypotheses, and deferred work.
- Read [Technical Design](Documentation/TECHNICAL_DESIGN.md) and complete the read-only project inspection before proposing implementation.
- Use [Roadmap](Documentation/ROADMAP.md) to understand iteration boundaries and [Tasks](Documentation/TASKS.md) to run the first playtest.

## Working in Unity

- Work in the existing project once its root and access are verified. Project inspection can start when access is available. Apply changes only within the scope authorized by the owner.
- Read applicable repository instructions and check the existing changes before editing. Preserve in-progress user work.
- Base the implementation on the project's Unity version, packages, scenes, assets, conventions, and working systems. Record what you find in the technical design. Resolve choices such as input, 2D lighting, and scene ownership after inspection.
- Keep gameplay in continuous real time. Waiting, thinking, using an interaction, and making carrying decisions all cost world time. Keep tool use, trap clues, and feedback readable under that pressure.
- Build one small playable increment at a time. Run its checks, record what players did, and use that evidence before expanding scope. Treat timings, controls, interaction patterns, and the proposed roadmap as experiments.
- Advance a hypothesis into the confirmed design only after a decision from the owner. Keep deferred features out of the current iteration unless the owner expands scope.
