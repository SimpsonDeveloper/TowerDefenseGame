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
| `-Shots` | Also render on the GPU and save screenshots |
| `-Watch -Scenario A` | Play one in a visible window at normal speed. Does not use your mouse |
| `-Record -Scenario A` | Film one, unseen, to `recordings/A.mp4`. A ten-minute run takes about as long to film |
| `-List` | List the scenarios |
| `-Seed 7` or `-Seed 1-8` | Another overworld map, or several, each played. The default is 1 |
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
and fills lattices. Each `Bot…` scenario is one plan. They are long, so they run only by name:

```powershell
powershell -ExecutionPolicy Bypass -File tools/playtest.ps1 -SkipUnit -Scenario BotAllThree,BotCloseWards,BotBadWards,BotNoWards,BotStaysHome,BotOneNote,BotNoCrystals -Seed 1-3 -Parallel 8
```

The bot moves its mouse at about a person's speed. The result line says how far each got, and the
run's log (`.jsonl`, one line per wave) is beside its other output. The target: `BotAllThree`
explores, combines crystals and lays wards, and usually wins. `BotCloseWards` lays its wards in among its
turrets, where enemies cross them late, and wins about half the time. The others each neglect one of those
(`BotBadWards` lays as many wards, but behind its turrets, where few enemies cross them) and should lose nearly always. One map proves little: compare several seeds. A run's old log is cleared when it is played again.
Whatever `-Parallel` says, the harness keeps to half the cores, at low priority, eight games at most. `BotEndless` carries on past
the win and checks that it ends.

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
