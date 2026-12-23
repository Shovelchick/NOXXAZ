❰ [Back to repository main page](../../README.md)

<div align="center">

  <h1>NOXXAZ Manual</h1>

  Version 0.0.7

</div>

| CONTENTS |
|:---|
| [Starting the game](#starting-the-game) |
| [The story](#the-story) |
| [Controls](#controls) |
| [Menus and screens](#menus-and-screens) |
| [Flying](#flying) |
| [Ships](#ships) |
| [Weapons](#weapons) |
| [Instruments](#instruments) |
| [The radio](#the-radio) |
| [Enemies and scoring](#enemies-and-scoring) |
| [Stages](#stages) |
| [Options](#options) |
| [Display modes](#display-modes) |
| [Saved data](#saved-data) |
| [Command line switches](#command-line-switches) |

## Starting the game

You need the .NET 11 SDK. From the repository root:

```sh
cd src
dotnet run --project Noxxaz -c Release
```

The game opens on the animated title screen. Press Enter (A on a controller), choose a ship and launch.

## The story

Six mining colonies stopped answering in a single night. Something calling itself the Choir owns their machines now. You are Lieutenant Voss, flying as Kestrel, and you are going in to take it apart.

## Controls

| Action | Keyboard | Gamepad |
|---|---|---|
| Strafe, climb, dive | Arrows or WASD | Left stick or D-pad |
| Fire (hold) | Space or left Ctrl | A or right trigger |
| Smart missile | M | B |
| Bomb | B | Y |
| Aim line on/off | O | Left shoulder |
| Next display mode | G | X |
| Pause | Esc | Start |
| Fullscreen | F or F11 | Left stick click |
| Mute | N | Right stick click |

On-screen prompts follow whichever of keyboard and controller was used last, with Xbox button names.

## Menus and screens

| Screen | Action | Keyboard | Gamepad |
|---|---|---|---|
| Title | Choose a ship | Enter or Space | A or Start |
| Title | Options | Tab | Right shoulder |
| Title | Invert climb | I | Y |
| Title | Quit | Esc | View |
| Ship choice | Choose | Left / Right, A / D, or 1 to 3 | D-pad or left stick |
| Ship choice | Launch | Enter or Space | A or Start |
| Ship choice | Back | Esc or Backspace | B or View |
| Introduction | Next line | Space | A |
| Introduction | Skip | Enter or Esc | Start or View |
| Paused | Resume | Esc, Backspace, Enter or Space | Start, A or B |
| Paused | Options | Tab | Right shoulder |
| Paused | Quit to title | Q | View |
| Options | Choose a setting | Up / Down or W / S | D-pad or left stick |
| Options | Change it | Left / Right, A / D, Enter or Space | D-pad, left stick or A |
| Options | Close | Esc, Tab or Backspace | B, Start or View |
| Game over, victory | Back to title | Enter or Space | A or Start |

The game also pauses when its window loses focus, or when the controller you are using is unplugged.

## Flying

The ship flies forward by itself. You move it left and right, up and down.

* **Altitude.** Your shots fly level, so match a target's height to hit it.
* **Walls.** Fly through the opening. When a wall is close, the altimeter marks the opening's height in green. Flying into a wall destroys the ship.
* **Fuel.** Fuel drains all the time. Shoot fuel tanks to refill it. An empty tank destroys the ship. During a boss fight, tanks drift in when you run low.
* **Shields.** An enemy shot or a collision with an enemy costs one shield. Losing the last one destroys the ship.
* **Ships in reserve.** You start with three lives. A replacement ship arrives with full shields and at least 70% of its fuel.

With the aim line on, a row of dots shows where you are heading. The dots turn red while your present course would hit a wall or an enemy, fuel tanks included.

## Ships

| Ship | Colours | Shields | Max fuel | Handling | Missile cooldown | Bomb cooldown |
|---|---|---|---|---|---|---|
| Kestrel | grey and orange | 5 | 100 | standard | 3 s | 20 s |
| Swift | red and teal | 3 | 70 | agile | 3 s | 25 s |
| Condor | green and yellow | 7 | 130 | heavy | 6 s | 18 s |

The radio calls you Kestrel whichever ship you choose.

## Weapons

* **Guns.** Hold fire to shoot straight ahead. Walls stop shots.
* **Smart missile.** Homes on the closest enemy on screen. It does not launch, and uses no cooldown, when there is nothing to hit. It does the work of 5 gun hits on a boss.
* **Bomb.** Destroys every enemy on screen, clears enemy shots and does the work of 15 gun hits on a boss.

Neither the missile nor the bomb targets fuel tanks.

## Instruments

| Place | Shows |
|---|---|
| Top left | Score |
| Top centre | High score, and the boss's name and health during a boss fight |
| Top right | Stage number and name, with a progress bar |
| Right side | Altimeter |
| Bottom left | Fuel gauge, with a LOW FUEL warning below 25 |
| Bottom centre | Shields and ships in reserve |
| Bottom right | Missile and bomb, each READY or counting down |

## The radio

Your crew and command talk to you in flight, warning of walls, rockets, low fuel and damage. The speaker's portrait and words appear in the upper right. You will hear Voss (you), Hale, Ruiz and Pip.

You can turn the in-flight captions off in the options. The voices and the introduction captions stay.

## Enemies and scoring

| Target | What it does | Gun hits | Points |
|---|---|---|---|
| Turret | Fires from the ground | 1 | 200 |
| Rocket | Lifts off as you approach | 1 | 150 |
| Drone | Weaves toward you | 1 | 100 |
| Fighter | Follows you and fires | 2 | 250 |
| Mine | Floats in your path | 1 | 100 |
| Dish | Stands on the ground | 2 | 500 |
| Fuel tank | Refills your fuel | 1 | 300 |

Each gun hit on a boss scores 50 points, and destroying it scores another 5,000.

## Stages

| Stage | Name | Boss |
|---|---|---|
| 1 | The Tollgate | Gatewarden |
| 2 | Cinder Trench | Slagmaw |
| 3 | The White Array | Lodestar |
| 4 | The Shoal | Broodhull |
| 5 | The Choir Core | The Cantor |

Each stage opens with an illustrated, voiced introduction. Your score and lives carry from one stage to the next, and shields and fuel are refilled. Clear stage 5 to win.

## Options

Open the options screen from the title or pause screen.

| Setting | Values |
|---|---|
| Music volume | 0 to 10 |
| Effects volume | 0 to 10 |
| Voice volume | 0 to 10 |
| Fullscreen | On or off |
| Display | Procedural, Fancy, CGA, EGA or VGA |
| Screen shake | On or off |
| Radio captions in flight | On or off |
| Aim line | On or off |
| Invert climb | On or off |

## Display modes

Every mode runs at full resolution. Change it in the options, or at any time with G (X on a controller).

| Mode | Look |
|---|---|
| Procedural | Flat colours |
| Fancy | Photo textures |
| CGA | 4 colours: black floors with cyan, magenta and white, and a flashing collision warning |
| EGA | 16 solid colours, with outlined ships |
| VGA | 256 colours, with stepped shading |

## Saved data

Settings, your ship choice and the high score are saved between runs. Mute is not. Progress through the stages is not saved.

The save file is `NOXXAZ/save.json` in your local application data folder:

| System | Folder |
|---|---|
| Windows | `%LOCALAPPDATA%` |
| macOS | `~/Library/Application Support` |
| Linux | `~/.local/share` |

A save made under the old name, NOZZAZ, is read until there is a NOXXAZ save.

## Command line switches

Put switches after `--`, for example `dotnet run --project Noxxaz -c Release -- --stage 3`.

| Switch | Effect |
|---|---|
| `--stage <1-5>` | Start at that stage after choosing a ship |
| `--fullscreen` | Start in fullscreen |
| `--flat` | Start in the Procedural display mode |
| `--capture <dir>` | The game plays itself, saves screenshots to the folder and exits |
| `--ship <1-3>` | Choose the ship for a `--capture` run |

***

❰ [Back to repository main page](../../README.md)
