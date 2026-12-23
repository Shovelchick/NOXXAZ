<!-- [PROJECT INTRO] -->

<div align="center">

  <img src="src/tools/art/noxxaz_logo.png" alt="NOXXAZ logo over a space battle between fighters and alien ships">

  <h1>NOXXAZ</h1>

  ![RELEASE](https://img.shields.io/badge/Release\/Version-0.0.7-teal)&nbsp;
  ![LICENSE](https://img.shields.io/badge/License-Apache%202.0-blue)

  <h3>An original isometric scrolling shooter.</h3>

</div>

***

<!-- [HORIZONTAL MENU] -->

<h6 align="center">

  [MANUAL](docs/man/README.md)&nbsp;&bull;&nbsp;[CHANGELOG](docs/CHANGELOG.md)

</h6>

***

<!-- [TABLE OF CONTENTS] -->

| CONTENTS                              |
|---------------------------------------|
| [About NOXXAZ](#about-noxxaz)         |
| [How it works](#how-it-works)         |
| [Getting started](#getting-started)   |
| [Installing](#installing)             |
| [Usage](#usage)                       |
| [Documentation](#documentation)       |
| [Acknowledgements](#acknowledgements) |
| [Built with](#built-with)             |
| [License](#license)                   |

***

<!-- [ABOUT] -->

## About NOXXAZ

NOXXAZ is an isometric scrolling shooter built with MonoGame on .NET 11 and C# 15. Six mining colonies have gone silent, and something calling itself the Choir owns their machines. You fly five stages to shut it down.

### Features

* Five stages, each with a voiced, illustrated introduction and a boss.
* Three ships with their own shields, fuel, handling and weapon cooldowns.
* Altitude matters: match your target's height, and fly through the openings in walls.
* A homing smart missile, a screen-clearing bomb and an aim line that warns of collisions.
* Radio chatter with speaker portraits, voice lines and captions.
* Five display modes: Procedural, Fancy, CGA, EGA and VGA.
* Keyboard or full controller support, with on-screen prompts that follow the one you are using.
* An animated title screen, an original soundtrack and a saved high score.

### What's new in 0.0.7

The title screen is now the animated NOXXAZ logo painting, and the game has been renamed from NOZZAZ to NOXXAZ. Saved settings and scores carry over. See the [changelog](docs/CHANGELOG.md).

## How it works

The ship flies forward on its own. You strafe, climb and dive, shoot what is in your way and destroy fuel tanks to keep flying. Each stage ends with a boss.

## Getting started

NOXXAZ is run from its source code.

### Requirements

| Requirement | Minimum version | Notes |
|-------------|-----------------|-------|
| .NET SDK    | 11.0            | Builds and runs the game. NuGet packages are restored on the first build. |
| Graphics    | OpenGL          | The game uses MonoGame's DesktopGL backend. |
| Controller  | Optional        | Prompts use Xbox button names. |

## Installing

Clone the repository, then run the game from the `src` folder:

```sh
git clone https://github.com/Shovelchick/NOXXAZ.git
cd NOXXAZ/src
dotnet run --project Noxxaz -c Release
```

## Usage

| Action | Keyboard | Gamepad |
|---|---|---|
| Strafe, climb, dive | Arrows or WASD | Left stick or D-pad |
| Fire | Space or left Ctrl | A or right trigger |
| Smart missile | M | B |
| Bomb | B | Y |
| Pause | Esc | Start |

The [manual](docs/man/README.md) has the full controls, ships, options and command line switches.

## Documentation

* [Player's manual](docs/man/README.md)
* [Source layout, tests and asset tools](src/README.md)
* [Changelog](docs/CHANGELOG.md)

## Acknowledgements

Sources and licenses for every asset are listed in [ASSETS.md](src/Noxxaz/Content/ASSETS.md). They include:

* The Kokoro-82M voice model (Apache 2.0).
* The Orbitron font (SIL OFL 1.1).
* Photographic textures from [Poly Haven](https://polyhaven.com) (CC0).
* Intro art drawn for this game with the Animagine XL 3.1 image model (CreativeML Open RAIL++-M).

## Built with

* [MonoGame](https://monogame.net) - Game framework (DesktopGL).
* [.NET 11 and C# 15](https://dotnet.microsoft.com) - Runtime and language.
* [NVorbis](https://github.com/NVorbis/NVorbis) - Ogg Vorbis music decoding.

## License

Copyright &copy; 2026 [Shovelchick](https://github.com/Shovelchick)  
Distributed under the [Apache 2.0 License](LICENSE)  

***

<!-- [HORIZONTAL MENU] -->

<h6 align="center">

  [SUPPORT](docs/SUPPORT.md)&nbsp;&bull;&nbsp;[SECURITY](docs/SECURITY.md)

</h6>
