<div align="center">

# Battleheart Legacy Gamepad

Play Battleheart Legacy with an Xbox (XInput) controller.

[![Release](https://img.shields.io/github/v/release/FadedAtlas/battleheart-legacy-gamepad?style=for-the-badge)](https://github.com/FadedAtlas/battleheart-legacy-gamepad/releases/latest)
[![Release workflow](https://img.shields.io/github/actions/workflow/status/FadedAtlas/battleheart-legacy-gamepad/release.yml?style=for-the-badge&label=release%20build)](https://github.com/FadedAtlas/battleheart-legacy-gamepad/actions/workflows/release.yml)
[![License](https://img.shields.io/github/license/FadedAtlas/battleheart-legacy-gamepad?style=for-the-badge)](LICENSE)

[Install](#install) · [Controls](#controls) · [Settings](#settings) · [Troubleshooting](#troubleshooting) · [Build](#build)

<img src="docs/combat.jpg" width="800" alt="A targeted training dummy, with the available buttons listed in the bottom left corner">

</div>

## What is this?

An unofficial [BepInEx](https://github.com/BepInEx/BepInEx) plugin that adds controller support to the Steam version of Battleheart Legacy. It covers walking, combat, conversations, shops, menus and the world map, and includes a letter picker for naming your character. No game files are modified.

Button prompts appear in the game, and a list in the bottom left corner shows what you can press at the moment. Greyed-out buttons do nothing at the moment.

| World map | Inventory |
|---|---|
| ![World map with button list](docs/map.jpg) | ![Inventory with button list](docs/inventory.jpg) |

## Install

1. Download the zip from the [latest release](https://github.com/FadedAtlas/battleheart-legacy-gamepad/releases/latest). BepInEx is included.
2. Close the game and extract the zip into the game folder, next to `BHLegacy.exe`. To find the folder in Steam, right-click the game and choose **Manage > Browse local files**.
3. **Linux only:** set this launch option in Steam, under **Properties > General**:

   ```
   WINEDLLOVERRIDES="winhttp=n,b" %command%
   ```

4. Connect the controller and start the game. If Steam Input is on, choose a **Gamepad** layout.

Tested on Windows, on Linux through Proton, and on an Android handheld running the Steam version through DroidDeck.

**Updating:** extract the new zip over the old files, but skip `BepInEx/config/bhl.gamepad.cfg` to keep your settings.

## Controls

### Walking and combat

| Control | Action |
|---|---|
| Left stick | Move |
| A | Select or attack the marked target; talk, open or trade with a selected NPC or chest |
| RT or D-pad right | Target an enemy, or switch to the next one |
| Tap LT, L3 (press left stick) or D-pad down | Clear target |
| X, Y, B, RB | Skills 1-4 |
| Hold LT + X, Y, B, RB | Skills 5-8 |
| LB | Potion |
| Right stick, then A or R3 (press right stick) | Move a free cursor, then click |
| D-pad up | Spend level-up points |
| Back / Start | Inventory / pause |

### Conversations and menus

| Where | Control | Action |
|---|---|---|
| Conversation | Left stick or D-pad | Highlight a reply |
| | A | Preview the reply, then say it |
| Menus | Left stick / D-pad | Move the cursor / jump between buttons |
| | A / B | Click (hold to drag) / back |
| | Right stick | Scroll lists |
| | LB, RB | Inventory tabs, or Buy / Sell at a merchant |

### World map and name entry

| Where | Control | Action |
|---|---|---|
| World map | Left stick, A | Travel, enter the location |
| | Y or Back / Start | Inventory / options |
| Name entry | A on the name | Open the letter picker |
| | Left stick or D-pad, A | Choose a letter, type it |
| | X / Y | Delete / shift |
| | Start / B | Finish and move to the Okay button / close the picker |

## Settings

Edit `BepInEx/config/bhl.gamepad.cfg` in the game folder, before or after the first run. If the file is missing, the plugin creates it with the defaults.

| Setting | Default | What it does |
|---|---|---|
| `ShowPrompts` | `true` | Draws button prompts in the game |
| `ShowLegend` | `true` | Lists the buttons you can use in the bottom left corner |
| `DeadZone` | `0.24` | Stick dead zone, 0.05 to 0.9 |
| `CursorSpeed` | `0.9` | Menu cursor speed in screen heights per second, 0.2 to 3 |
| `IgnoreMouseClicksFromTriggers` | `true` | Drops the mouse clicks that Steam's keyboard/mouse layouts send with LT and RT |
| `IgnoreKeysFromButtons` | `true` | Drops the keyboard keys those layouts send with the buttons |

Leave the last two on unless you want Steam's extra clicks and key presses to reach the game. With them off, pressing RT to target an enemy can also make your character walk away, and the D-pad can pick a reply when you only meant to highlight it.

## Troubleshooting

| Problem | What to check |
|---|---|
| No `BepInEx/LogOutput.log` after starting the game | BepInEx did not start. Check that `winhttp.dll` is next to `BHLegacy.exe` and, on Linux, that the launch option is set. If there is a `preloader_*.log` file in the game folder, BepInEx crashed and the file says why. |
| `Access to the path ... is denied` in `preloader_*.log` | The game cannot write to the `BepInEx` folder. Fix the folder's owner or permissions. This can happen on Android after copying files with adb. |
| The right stick moves the normal mouse pointer | Steam is using a keyboard/mouse layout and hides the controller. Switch it to a **Gamepad** layout. |
| The log exists, but the controller does nothing | Look for `Controller connected in XInput slot` in the log. If it is missing, try turning Steam Input on or off for the game. |

## Uninstall

Delete `winhttp.dll`, `doorstop_config.ini`, `.doorstop_version`, `changelog.txt` and `BepInEx/` from the game folder, then clear the launch option.

If you use other BepInEx mods, delete only `BepInEx/plugins/BHLGamepad.dll` and `BepInEx/config/bhl.gamepad.cfg`.

## Build

You need the .NET SDK and an installed copy of the game, because the plugin compiles against the game's own files:

```
dotnet build -c Release -p:GameDir="<game folder>" -p:BepInExCore="<path to BepInEx/core>"
```

The plugin is written to `bin/Release/net35/BHLGamepad.dll`. You can leave out `BepInExCore` if BepInEx is installed in the game folder.

```
battleheart-legacy-gamepad/
├── .github/workflows/   publishes dist/ as a release when a version tag is pushed
├── dist/                files to copy into the game folder: BepInEx, the plugin, its settings
├── docs/                screenshots
├── src/                 plugin source
├── BHLGamepad.csproj
├── LICENSE
└── README.md
```

## License

Copyright (C) 2026 FadedAtlas. Licensed under the [GNU LGPL](LICENSE), version 2.1 or (at your option) any later version, without any warranty. If you distribute a modified version of this plugin, you must make its source available under the same license.

`dist/` also contains BepInEx and its libraries, which keep their own licenses; see [`dist/BepInEx/licenses`](dist/BepInEx/licenses/README.txt).

Unofficial mod, not affiliated with the makers of Battleheart Legacy. The screenshots show the game's own artwork, which belongs to its owners and is not covered by this license.

---

Sending love to **Mika Mobile**. Longtime fan, love your games and humour lol ♥️
