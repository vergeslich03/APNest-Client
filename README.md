# APNest-Client

Client for my Archipelago implementation for "IRON NEST: Heavy Turret Simulator".

- [What even is Archipelago?](#what-even-is-archipelago)
- [Features](#features)
- [Compatibility](#compatibility)
- [Installation](#installation)
  - [MelonLoader](#melonloader)
  - [BepInEx](#bepinex)
- [How to get the apworld](#how-to-get-the-apworld)
- [How to get the yaml](#how-to-get-the-yaml)
- [Usage](#usage)
- [Issue/Bug reports](#issuebug-reports)
- [Roadmap](#roadmap)
- [License](#license)
- [AI Disclaimer](#ai-disclaimer)

## What even is Archipelago?

Archipelago is a cross-game randomizer. You send items to friends playing other games and receive theirs in return.

If you want to know more, take a look at the [Archipelago website](https://archipelago.gg).

## Features

For a full list of features, see [FEATURES.md](./FEATURES.md).

## Compatibility

The latest version is tested for:

| Component   | Version                                      |
|-------------|----------------------------------------------|
| Game        | Version 1.1 (1945)                                |
| MelonLoader | v0.7.3                                       |
| BepInEx     | 6.0.0-be.794+54792c7 (Unity.IL2CPP, win-x64) |
| Proton      | 11.0                                         |

## Installation

The mod works with either MelonLoader or BepInEx. Pick **one** of them and follow its section below.

> [!WARNING]
> Whatever you do, do not use both loaders at once, since both hook into the same GameAssembly.
> Should you for some reason have both installed, disable one of them by renaming its DLL:
>
> - **MelonLoader:** `version.dll`
> - **BepInEx:** `winhttp.dll`

Both loaders are installed into the game's install directory. To find it via Steam, right-click on the game →
**Manage** → **Browse local files**. It should be comparable to:

- **Linux:** `~/.local/share/Steam/steamapps/common/Iron Nest Heavy Turret Simulator`
- **Windows:** `C:\Program Files (x86)\Steam\steamapps\common\Iron Nest Heavy Turret Simulator`

### MelonLoader

1. Install MelonLoader in the game's install directory by following
   [the MelonLoader guide](https://github.com/lavagang/melonloader#how-to-use-the-installer).
2. Start the game. This will take a moment, because MelonLoader needs to build some files and directories.
3. Once you are in the main menu, quit the game.
4. Download `APNest-Client-x.x.x-MelonLoader.zip` and extract it into the game's install directory.
   If you have other mods installed, extract it somewhere else and copy the DLLs into their respective folders.

> [!NOTE]
> This mod is tested with MelonLoader v0.7.3, so I recommend you use that version.
> It may run with other versions, but no promises.

### BepInEx

You will need the BepInEx 6 bleeding-edge version for **Windows**, even on Linux, since the game is a Windows build and
needs to run through Proton.

1. Download
   [`BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.794+54792c7.zip`](https://builds.bepinex.dev/projects/bepinex_be/794/BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.794%2B54792c7.zip)
   and extract it into the game's install directory.
2. Start the game. This will take a moment, because BepInEx needs to build some files and directories.
3. Once you are in the main menu, quit the game.
4. Download `APNest-Client-x.x.x-BepInEx.zip` and extract it into the game's install directory.

> [!IMPORTANT]
> If you play on Linux with Proton, make sure you set the following launch options:
>
> ```
> WINEDLLOVERRIDES="winhttp=n,b" %command%
> ```

> [!NOTE]
> Bleeding-edge versions are not archived forever. If the link above no longer works, please use the newest version from
> the [BepInEx builds page](https://builds.bepinex.dev/projects/bepinex_be). But be warned, the mod was not tested on
> any other version and may be broken on it.

## How to get the apworld

The easiest way is to download `iron_nest.apworld` from the release page, right beside the
`APNest-Client-x.x.x-Loader.zip` files.

You can also get it from the [release page of my Archipelago fork](https://github.com/vergeslich03/APNest/releases).

## How to get the yaml

You can either:

- install the apworld in the Archipelago Client and use the `Options Generator` there, or
- manually edit the template yaml from the release page of this repo or the Archipelago fork.

## Usage

To connect to Archipelago, simply click on the new `AP` button in the main menu, type in your connection info
and click connect.

Don't be alarmed when you find your progress reset. The mod redirects the game's save data directory,
so your actual progress is untouched and will be playable as normal when you remove the mod.

> [!NOTE]
> Due to current limitations, you will find your progress reset every time you connect to a new Archipelago Multiworld,
> even when switching back to an old one.
> I am still trying to find a solution to save the progress in a way it does not get reset.

> [!NOTE]
> Since BepInEx and MelonLoader have different user directories, it will look like your progress was reset should you
> switch loaders. To take your progress with you, copy the top `APNestClient` folder from one loader to the other:
>
> - **BepInEx to MelonLoader:** `BepInEx/APNestClient` → `UserData/APNestClient`
> - **MelonLoader to BepInEx:** `UserData/APNestClient` → `BepInEx/APNestClient`

## Issue/Bug reports

If you find any issues or bugs related to this mod, please open an issue in this repo or ping me (`@vergeslich`)
in the `IRON NEST: Heavy Turret Simulator` thread in the `custom-games` channel on the official Archipelago Discord server.

## Roadmap

What do I plan to implement next?

- Displaying sent checks in-game
- Saving progress for multiple Multiworlds

## License

This project is under the MIT License. For more info, see [LICENSE](./LICENSE).

## AI Disclaimer

I will be honest with you all, without AI I would never have gotten this project to a working state,
so credit where credit is due.

This project was made by me (a human) to about 90%. The remaining ~10% — mostly the main-menu UI —
was done by Claude Sonnet 5 and Claude Opus 5, along with most of the referencing, research, and debugging throughout.

**Edit (2026-12-29):** The code has been completely refactored by hand, no more AI code. The refactor was however
supported in terms of debugging and research by Claude Opus 5.6.
