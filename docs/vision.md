# Vision

What the game is meant to be, from your direction on 2026-12-23. Built on `feat/playable-loop`.

## The game

You split your attention between two worlds that run at the same time.

- **Overworld:** run around, gather crystals and resources, encounter enemies.
- **Pocket dimension:** fight the enemies you encountered, with towers you upgrade using crystals.
- **You lose when the core falls.**

The crystal upgrade system is what makes the game unique. It gets the most depth and care.

## Goals

- **Pace:** fast and hard to keep up with, but humanly possible.
- **Crystals:** built out and balanced.
- **Performance:** light to run.
- **Art:** pixel art in the style already started. Existing sprites are reference, not fixed.

| Art | Verdict |
|---|---|
| Towers, crystals, enemies, ground | The reference style |
| Core | Replace |
| Overworld player | Replace |
| Portal shader | Placeholder, free to replace |

## Decisions

| Question | Answer | Whose call |
|---|---|---|
| Run shape | Survive the final wave to win, then carry on into endless | Yours |
| Versions | Up to three drastically different versions to play and mix, listed below | Yours |
| Player | A dark swirling orb, but chaotic and finished-looking | Yours |
| Winning | Takes all three: smart exploration, smart crystal combos and well-placed wards. Neglect one and you lose | Yours |
| Crystals in a turret | One connected piece, no loose ones | Yours |
| Economy | Two resources, both from exploring. Ore pays for turrets and wards, crystals only go inside turrets. Defending never pays: it keeps you alive. Not built yet | Yours |
| Difficulty | Hard is the game as intended. Easy and medium give more time and send fewer, weaker enemies | Yours |
| Crystals are an investment | Once in a turret they never come back out, and they are lost with it | Yours |

Questions to you are kept to a minimum: playable builds first.

## The three versions

Each is a complete run. They share one build and are picked at the title screen.

| | Overworld | Pocket dimension | Crystals power |
|---|---|---|---|
| **Two Fronts** | Gather while hunted | Waves never stop; juggle both worlds live | Many turrets |
| **Deep Expedition** | Calm but greedy: deeper is richer, and what you wake follows you home | Quiet until you return, then the whole horde at once | One huge lattice in the core |
| **Riftborn** | Fight swarms yourself | Whatever gets past you attacks the core | You: the orb is the weapon |

A version is three independent choices (`RunVersion`): when waves come, what the overworld throws at
you, and what crystals power. A part that works in one version can be moved to another.

## How it gets built

In rounds, not in one go. Each round: build something playable, review it with bot runs and video,
fix what is weak, then you play it. What you say sets the goal for the next round.

| Round | Goal |
|---|---|
| 1 | Two Fronts, playable from title to win or loss |
| 2 | Make the crystals clear: visible costs, a real crystal editor with a combo book, a hands-on tutorial, crystal patches and a minimap, enemies with weaknesses |
| 3 | Terrain generation, with ore in the rocky areas, and a proper edge to the pocket dimension (a placeholder for now) |

## Open to interpretation

- Overworld terrain and world generation.
- When enemies attack towers. How far off each kind notices one is in [enemies.md](enemies.md).
