# NOZZAZ (working title)

An original isometric scrolling shooter in MonoGame, on .NET 11 and C# 15.
Five stages, each with a voiced introduction and a boss.

## Run

Needs the .NET 11 SDK.

```sh
cd src
dotnet run --project Nozzaz -c Release
```

Options: `-- --stage 3` starts at stage 3, `-- --fullscreen`, `-- --flat` starts with flat graphics, `-- --ship 2` picks the ship for a capture run, and `-- --capture <dir>` plays itself, saves screenshots and exits.

## Controls

| Action | Keyboard | Gamepad |
|---|---|---|
| Strafe, climb, dive | Arrows or WASD | Left stick or D-pad |
| Fire | Space or left Ctrl | A or right trigger |
| Smart missile | M | B |
| Bomb | B | Y |
| Aim line on/off | O | Left shoulder |
| Pause / resume | Esc | Start (B also resumes) |
| Options (title screen or pause) | Tab | Right shoulder |
| Fullscreen / mute | F or F11 / N | Left stick click / right stick click |
| Invert climb (title screen) | I | Y |
| Next display mode | G | X |
| Confirm / back in menus | Enter / Esc | A / B (View on the title screen quits) |
| Quit to title (paused) | Q | View |

## Ships

| Ship | Colours | Shields | Max fuel | Handling | Missile cooldown | Bomb cooldown |
|---|---|---|---|---|---|---|
| Kestrel | grey and orange | 5 | 100 | standard | 3 s | 20 s |
| Swift | red and teal | 3 | 70 | agile | 3 s | 25 s |
| Condor | green and yellow | 7 | 130 | heavy | 6 s | 18 s |

The missile homes on the closest enemy on screen. The bomb destroys every enemy on screen
and takes a large bite out of a boss. Neither weapon targets fuel tanks.

With the aim line on, its dots turn red while your present course would hit a wall or an enemy.

The options screen sets music, effects and voice volume, fullscreen, display mode, screen shake,
radio captions, the aim line and inverted climb. Settings are saved between runs; mute is not.

On-screen prompts follow whichever of keyboard and controller was used last, with Xbox button names.

Display cycles through Procedural (flat colours), Fancy (photo textures), CGA, EGA and VGA, all at full resolution. CGA, EGA and VGA are each drawn for their own 4, 16 or 256 colours, with hard edges and no dithering.

Match altitude to hit targets. Destroy fuel tanks to refuel. Fly through the openings in walls; the altimeter marks the next one in green.

## Layout

* `Nozzaz.Core`: simulation, no MonoGame dependency
* `Nozzaz`: rendering, audio, screens and `Content`
* `Nozzaz.Tests`: `dotnet test Nozzaz.Tests` (includes an autopilot run of all five stages)
* `tools`: scripts that rebuild every asset; sources are listed in `Nozzaz/Content/ASSETS.md`
