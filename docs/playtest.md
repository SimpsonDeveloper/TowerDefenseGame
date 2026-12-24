# Playtest harness

Builds the game, runs it, plays it and checks what happened, with nobody at the keyboard. It exists
so Claude can work from a broad direction and verify its own changes.

```powershell
powershell -ExecutionPolicy Bypass -File tools/playtest.ps1
```

| Option | Effect |
|---|---|
| *(none)* | Build, unit tests, every scenario. Headless, opens no window |
| `-Scenario A,B` | Only these scenarios |
| `-Balance wards` | Whole games by the bots that matter for one kind of change, see [the bot](#the-bot) |
| `-Shots` | Also render on the GPU and save screenshots |
| `-Watch -Scenario A` | Play one in a visible window at normal speed. Does not use your mouse |
| `-Record -Scenario A` | Film one, unseen, to `recordings/A.mp4`. A ten-minute run takes about as long to film |
| `-List` | List the scenarios |
| `-Seed 7` or `-Seed 1-8` | Another overworld map, or several, each played and named after its map. The default is 1 |
| `-SkipUnit` | Leave out the unit tests |

The exit code is 0 only if everything passed. An engine error or C# exception fails a scenario even
when all its checks passed. Logs and screenshots land in `.godot/playtest/<scenario>/`, which git
ignores. Each run of a scenario clears its previous screenshots.

## How it works

- **`tools/playtest.ps1`** builds, then starts one Godot process per scenario, four at a time.
- **`tools/HiddenProcess.cs`** starts those on a separate Windows desktop that is never shown, so
  nothing pops up or takes focus. Rendering still uses the GPU.
- **`scripts/playtest/Playtest.cs`** loads `main_scene.tscn` into a viewport of its own, sends it key
  and mouse events, and reads state off the nodes. It is left out of release exports.
- **`scripts/playtest/scenarios/`** holds the scenarios.

The game steps a fixed 1/60 s per frame and runs as fast as the machine allows, except while a nav
bake or new terrain is pending: those take real time on other threads, so frames are held back to let
them keep up.

## The bot

`scripts/playtest/Bot.cs` plays whole runs with real keys and clicks: gathers, dodges, builds, charges
and fills lattices, moving its mouse at about a person's speed. Each `Bot…` scenario is one plan.

What they are for: **nothing in the game should be useless.** `BotAllThree` uses every feature; each of the others
leaves one out and should do worse. If it does not, that feature needs fixing or cutting. A game takes a
while, so ask only about the feature that changed:

```powershell
powershell -ExecutionPolicy Bypass -File tools/playtest.ps1 -Balance wards
```

| `-Balance` | After changing | Plays | Should |
|---|---|---|---|
| `exploring` | terrain, patches, hunters | `BotAllThree`, `BotStaysHome` | win, lose |
| `crystals` | combos, costs, turrets | `BotAllThree`, `BotOneNote` | win, lose |
| `wards` | wards, trails, how enemies move | `BotAllThree`, `BotCloseWards`, `BotNoWards` | win, about half, lose |
| `economy` | prices, what is gathered | `BotAllThree`, `BotStaysHome`, `BotOneNote` | win, lose, lose |
| `difficulty` | waves, enemies, difficulty levels | `BotAllThree`, the three `BotNewcomer…` | win; the beginner gets further the easier it is |
| `round` | nothing new: once, before the user plays | the winner and one bot per neglect | win, lose, lose, lose |

Never more than 12 games: four maps each, or three when four bots play. The harness refuses more. This does
not grow with the game: a new bot replaces an old one. If the answer is too close to call, play other maps
(`-Seed 5-8`). The other bots
(`BotBadWards`, `BotOneWard`, `BotNoCrystals`, `BotEndless`) settle single questions and run by name.

It ends with a line per bot: how many it won and the wave each game ended on. Each game's own log
(`.jsonl`, one line per wave) is beside its other output, and is cleared when it is played again. Whatever
`-Parallel` says, the harness keeps to half the cores, at low priority, eight games at most.

## Writing a scenario

Any class implementing `IScenario` is picked up by its class name.

```csharp
public sealed class TurretCanBePlaced : IScenario
{
    public async Task Run(Playtest play)
    {
        await play.EnterPocket();                          // Tab
        await play.Press(Key.Key2);                        // turret mode
        await play.ClickWorld(new Vector2(1024, 1024));    // scrolls there if needed
        play.Check(play.Turrets.Count == 1, "a click places a turret");
        await play.Shot("placed");
    }
}
```

- Act through `Press`, `ClickWorld` and `ClickButton` when testing something a player does. Use
  `SpawnEnemy` and direct access for setup.
- Wait with `Until(condition, timeout, what)` rather than `Seconds`. Nav bakes run on other threads,
  so the number of frames they take varies.
- Scenarios start in the sandbox: no waves, no enemies, nothing costs anything. Override
  `StartsAtTitle` to play a real run from the title screen.
- `Note` puts a measurement in the output.

## The loop for a change

1. Write or extend a scenario that shows the new behaviour. Run it and see it fail.
2. Make the change and run that scenario until it passes.
3. Run everything.
4. If it is visible, run with `-Shots` and **look at the pictures**. Checks cannot see ugly.

## What it cannot tell you

- Whether the game is fun, readable or well paced.
- Frame rate. Runs are not in real time.
- Sound.
- A rare `FATAL` from `csharp_script.cpp: finalize` after a `RESULT PASS` line is Godot crashing as it
  closes, not the game. Run it again.
- Exact repeats: wave portals pick random spots, and bakes finish on their own threads.
