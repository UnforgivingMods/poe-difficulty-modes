# PoE Difficulty Modes

Choose how hard the game is: 5 presets — **Easy**, **Normal**, **Hard**, **Brutal**, **Insane** — and a
**Custom** difficulty with your own multipliers. Every difficulty scales both **enemy health** and **enemy
damage**: every hostile monster's maximum life, and every hit and damage-over-time tick it deals.

A preset is shown by its name only: the game tells you which difficulty you are on, not what numbers it uses.
Only a **Custom** difficulty shows its multipliers.

Works in every league (Standard and league characters alike), needs no client mod and no game files.

## What it does

- **Enemy health**: every hostile monster's maximum life is multiplied by the difficulty's health multiplier.
- **Enemy damage**: every hit and every damage-over-time tick a hostile monster deals is multiplied (attacks,
  spells, projectiles, ground effects, the monster's own ignite/bleed/poison, and the damage its mods add).
- Both are **more** multipliers, not "increased": they multiply the monster's final numbers, on top of its rarity
  (magic/rare/unique), its rolled affixes and the area's own modifiers (map mods, Atlas, party play).
- **Normal** is the original Path of Exile difficulty: the same monsters as a server with no mods. **Hard** is the
  default mod difficulty.
- **Not affected**: friendly monsters, your minions, totems, spectres and corpses you raise; anything about your
  own character. Monsters that were already alive keep the numbers they spawned with — a new difficulty applies to
  monsters created afterwards, so enter a new area (or a new map instance) after changing it.
- The client shows the scaled life bars, because the server sends the monster's final maximum life.

## Installation (by hand, without Waypoint)

1. Copy this folder into your LocalExile's `Mods/Binaries/` folder so that it becomes
   `Mods/Binaries/difficultymodes/` next to `LocalExile.exe` (or in your LocalExile checkout). It must hold
   `mod.json`, `settings.json` and `Server/DifficultyModesMod.cs`.
   From the release zip: extract it into `Mods/Binaries/difficultymodes/`.
2. Start the game as usual (`LocalExile.exe`, or `scripts/dev/live.ps1` in a checkout). A Gateway that is already
   running loads the new folder by itself within a second; the chat and the Gateway's log (`[mods]`) say so.
3. In game, `/mod` lists the mods and why any did not load. `/mod_enable difficultymodes` and
   `/mod_disable difficultymodes` turn it on and off. It ships enabled.
4. Type `/difficulty` to see the difficulty you are on.

No restart of the servers is needed: the mod has no league and no world data.

## Difficulties

| Difficulty | Meaning |
|---|---|
| `Easy` | Weaker monsters. |
| `Normal` | The original Path of Exile difficulty. |
| `Hard` | The default mod difficulty. |
| `Brutal` | Much stronger monsters. |
| `Insane` | Extremely strong monsters. |
| `Custom` | Your own enemy health and enemy damage multipliers, 0.1 to 10 each. |

The 5 presets' multipliers are fixed in the mod's script and are not printed in game or stored in
`settings.json`: `/difficulty` shows a preset by its name alone, and only `Custom` shows its two numbers. The
presets go in the order above, from weakest to strongest.

## Chat commands

| Command | What it does |
|---|---|
| `/difficulty` | Shows the current difficulty: `Difficulty is set to Brutal.` For a custom one: `Difficulty is set to Custom (Health 1.5x and Damage 2x).` |
| `/set difficulty <name>` | Changes the difficulty: `Easy`, `Normal`, `Hard`, `Brutal`, `Insane` or `Custom`. Case does not matter — `/set difficulty brutal` works. Choosing `Custom` uses the custom multipliers already stored. |
| `/set custom difficulty health <multiplier> damage <multiplier>` | Sets a `Custom` difficulty with your own multipliers, each from 0.1 to 10 (taken to two decimals), in either order. `/set custom difficulty health 1.5 damage 2` sets both; `/set custom difficulty health 1.5` changes the health multiplier and keeps the damage one; `/set custom difficulty damage 2` keeps the health one. |
| `/set difficulty` (no name) | Lists the difficulty names. |

Changing the difficulty is for the local player only (a connection from the same machine), as changing a setting
is in the official mods; a party guest gets "Only the local player can change the difficulty." A change replies
with the new difficulty and reloads the mod (chat: `Mods: loaded difficultymodes`); the servers are not
restarted.

## Settings

`settings.json` in the mod folder declares three settings. Your own values live in
`data/mods/difficultymodes.json` in your LocalExile folder (next to `LocalExile.exe`), holding only the values
that differ from the defaults — without the file everything is at its default. The `/set` commands above are the
easy way and create that file for you; Waypoint's settings editor writes it too.

| Setting | Default | What it does |
|---|---|---|
| `difficulty` | `Hard` | One of `Easy`, `Normal`, `Hard`, `Brutal`, `Insane` or `Custom` — in the file, exactly that spelling. |
| `customHealthMultiplier` | `1.5` | The enemy health multiplier used while `difficulty` is `Custom`. |
| `customDamageMultiplier` | `1.5` | The enemy damage multiplier used while `difficulty` is `Custom`. |

The two custom multipliers are numbers from 0.1 to 10 (two decimals). They do nothing while a preset is
selected, and a preset's own multipliers are not in the file. To set a custom difficulty by hand:

```json
{
  "difficulty": "Custom",
  "customHealthMultiplier": 1.5,
  "customDamageMultiplier": 2
}
```

Save the file and the mod reloads by itself within about a second (chat: `Mods: loaded difficultymodes`). A value
that does not fit (a difficulty name that is not in the list, a number out of range, the wrong type) is logged and
its default used. Do not edit `settings.json` in the mod's folder: it only declares the settings and their
defaults, and an update replaces it.

Upgrading from an earlier build: the mod's id is `difficultymodes` (it was `changedifficulty` in older builds), so
the folder is `Mods/Binaries/difficultymodes/` and your settings file is `data/mods/difficultymodes.json`. Delete
the old `changedifficulty` folder and its `data/mods/changedifficulty.json`: an old settings file is not read, so
the difficulty starts at its default (Hard). Older `enemyHealthMultiplier` / `enemyDamageMultiplier` values are no
longer used either — pick a difficulty with `/set difficulty <name>` (or set `difficulty` in the file).

## LocalExile versions

Works with LocalExile **0.8.0-beta**, **0.9.0-beta** and **0.9.1-beta**. The mod is a script mod:
the Gateway compiles `Server/DifficultyModesMod.cs` when it loads, so there is no DLL to build.

## Files

| File | What it is |
|---|---|
| `mod.json` | The mod's manifest (id `difficultymodes`, version, compatible LocalExile versions). |
| `settings.json` | Declares the `difficulty` setting and the two custom multipliers. |
| `Server/DifficultyModesMod.cs` | The server script: the difficulty presets, the `/difficulty` and `/set` commands, and the stat hand-over that scales monsters. |
| `icon.png` | The mod's icon (256 × 256 PNG), shown in Waypoint's mod lists and on the mod page. |
| `README.md` | This file. |

## How it works

The difficulty is a `choice` setting (`Easy`, `Normal`, `Hard`, `Brutal`, `Insane`, `Custom`) plus the two custom
multipliers; the presets' numbers are constants in `DifficultyModesMod.Presets`, so nothing in `settings.json` or
the chat reveals a preset's multipliers. `DifficultyModesMod.Load` resolves the difficulty to a health and a
damage multiplier and, when the difficulty changes anything, resolves two server-only stats
(`difficulty_modes_monster_life_+%_final` and `difficulty_modes_monster_damage_+%_final`, ids from the server's
own range, never sent to the client) and hands them to `MonsterModEffects.HandOverMore` — the same general
mechanism the game's modules use for an encounter's more life and damage. It then subscribes to
`GameEvents.MonsterSpawnStats`, which returns `(multiplier - 1) * 100` for each. `MonsterSpawnStats` runs for
hostile spawns only, as a monster's mods are rolled, so every new hostile monster carries the two stats and
`MonsterModEffects.MaxLife`, `Hit` and `OverTime` multiply by them. `Normal` — the unmodded game — registers no
stats at all, leaving the game's own numbers exactly as they are. The hand-over is owned by the mod's load
(`IModContext.Lifetime.Own`), so `/mod_reload`, `/mod_disable` and unloading the folder restore the unmodded game
with nothing left behind.

`/set difficulty brutal` and `/set custom difficulty health 1.5 damage 2` check the values (names in any case,
numbers 0.1 to 10 taken to two decimals), then call `IModContext.SaveSettings`, which writes
`data/mods/difficultymodes.json` with only the values that differ from the defaults; the Gateway sees the file
change and reloads the mod, whose new load reads the saved value. Nothing is restarted. As in the official mods
that change a setting from chat, only a local (loopback) player may change it.
