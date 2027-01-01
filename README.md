# battleheart-legacy-gamepad

BepInEx 5 plugin that adds XInput controller support to Battleheart Legacy. No game files are modified.

| Where | Control | Action |
|---|---|---|
| Walking | Left stick | Move |
| | A | Select or attack the marked target; talk, open or trade with a selected NPC or chest |
| | RT or D-pad right | Next enemy |
| | X, Y, B, RB | Skills 1-4 (hold LT for 5-8) |
| | LB | Potion |
| | Tap LT, L3 or D-pad down | Clear target |
| | Right stick, then A or R3 | Free cursor and click |
| | D-pad up | Spend level-up points |
| | Back / Start | Inventory / pause |
| Dialogue | Stick or D-pad, A | Preview a reply, then say it |
| Menus | Left stick or D-pad | Move the cursor / jump between buttons |
| | A / B | Click (hold to drag) / back |
| | Right stick | Scroll lists |
| | LB, RB | Inventory tabs, or Buy / Sell at a merchant |
| Name entry | A on the name | Open the letter picker |
| | Stick or D-pad, A | Choose a letter, type it |
| | X / Y | Delete / shift |
| | Start / B | Done (moves to Okay) / close the picker |
| World map | Left stick, A | Travel, enter the location |
| | Y or Back / Start | Inventory / options |

A small list in the bottom left corner shows which buttons you can use at the moment; a greyed-out line has nothing to do right now. Set `ShowLegend = false` in the config to hide it.

Settings are in `BepInEx/config/bhl.gamepad.cfg`, which can be edited before the first run (in this repo: `dist/BepInEx/config/bhl.gamepad.cfg`). When updating, skip that file to keep your settings. If it is missing, the plugin creates it with the defaults.

`IgnoreMouseClicksFromTriggers` (on by default) keeps LT and RT working as gamepad buttons and only drops the extra mouse clicks that Steam Input's keyboard/mouse layouts send together with them; without it, targeting with RT also walks to the hidden cursor. Set it to `false` to let those clicks through.

`IgnoreKeysFromButtons` (on by default) does the same for the keyboard keys those layouts send with the buttons. Without it, the D-pad accepts replies in conversations instead of only highlighting them, because it also sends the keys 1-4.

Install: extract the zip from the Releases page into the game folder, next to `BHLegacy.exe`, or copy the contents of `dist/` there (including the hidden `.doorstop_version`). Then set the Steam launch option `WINEDLLOVERRIDES="winhttp=n,b" %command%` (Linux only).

Uninstall: delete `winhttp.dll`, `doorstop_config.ini`, `.doorstop_version`, `changelog.txt` and `BepInEx/` from the game folder, then clear the launch option. If you use other BepInEx mods, delete only `BepInEx/plugins/BHLGamepad.dll` and `BepInEx/config/bhl.gamepad.cfg`.

Build: `dotnet build -c Release -p:BepInExCore=<path to BepInEx/core>`

## License

Copyright (C) 2026 FadedAtlas. Licensed under the [GNU LGPL](LICENSE), version 2.1 or (at your option) any later version, without any warranty. If you distribute a modified version of this plugin, you must make its source available under the same license.

`dist/` also contains BepInEx and its libraries, which keep their own licenses; see [`dist/BepInEx/licenses`](dist/BepInEx/licenses/README.txt).

Unofficial mod, not affiliated with the makers of Battleheart Legacy.
