# NOZZAZ (working title)

An original isometric scrolling shooter in MonoGame, on .NET 11 and C# 15.
Five stages, each with a voiced introduction and a boss.

## Run

Needs the .NET 11 SDK.

```sh
cd src
dotnet run --project Nozzaz -c Release
```

Options: `-- --stage 3` starts at stage 3, `-- --fullscreen`, `-- --flat` starts with flat graphics, and `-- --capture <dir>` plays itself, saves screenshots and exits.

## Controls

| Action | Keyboard | Gamepad |
|---|---|---|
| Strafe, climb, dive | Arrows or WASD | Left stick or D-pad |
| Fire | Space or left Ctrl | A or right trigger |
| Pause | Esc | Start |
| Fullscreen / mute | F or F11 / M | |
| Invert climb (title screen) | I | Y |
| Textured or flat graphics | G | X |

Match altitude to hit targets. Destroy fuel tanks to refuel. Fly through the openings in walls; the altimeter marks the next one in green.

## Layout

* `Nozzaz.Core`: simulation, no MonoGame dependency
* `Nozzaz`: rendering, audio, screens and `Content`
* `Nozzaz.Tests`: `dotnet test Nozzaz.Tests` (includes an autopilot run of all five stages)
* `tools`: scripts that rebuild every asset; sources are listed in `Nozzaz/Content/ASSETS.md`
