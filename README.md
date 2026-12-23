# PoE Difficulty Modes

Choose how hard the game is: 5 presets — **Easy**, **Normal**, **Hard**, **Brutal**, **Insane** — and a
**Custom** difficulty with your own multipliers. Every difficulty scales both **enemy health** and **enemy
damage**: every hostile monster's maximum life, and every hit and damage-over-time tick it deals.

An optional **Pain Mode** (off by default) makes every damaged monster in the area restore health after your
character dies, without the area resetting.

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
- **Pain Mode** is a separate, optional setting — it works with any difficulty, from Normal to Insane.

## Installation (by hand, without Waypoint)

1. Copy this folder into your LocalExile's `Mods/Binaries/` folder so that it becomes
   `Mods/Binaries/difficultymodes/` next to `LocalExile.exe` (or in your LocalExile checkout). It must hold
   `mod.json`, `settings.json` and the mod's script `DifficultyModesMod.cs` — in `Server/` in the repository,
   at the folder's top level when extracted from the release zip (the Gateway loads either place).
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

A **Custom** difficulty starts at `1` for both multipliers (the original game's numbers) until you raise or lower
them. The custom multipliers are set in steps of `0.1` (0.1, 0.2, 0.3 … 10).

## Pain Mode

**What it does.** When your character dies, every monster in your area that is **hostile**, **still alive** and
**damaged** (its health is below its maximum) restores a share of its **total (maximum) health**. The area itself
does not reset: monsters you already killed stay dead, monsters at full health are untouched, and the rest of the
instance stays as it was. All hostile monsters count — normal, magic, rare and unique/boss alike — anywhere in the
area (no distance limit). The share restored is the difficulty's Pain Mode percentage of each monster's maximum
life: `100%` is a full heal, `30%` restores 30% of that monster's maximum health (always at least 1 life point,
never above its maximum). The new health is sent to every player in the area, so the life bars update for
everyone. Nothing is written in chat when it happens.

**Off by default.** With Pain Mode off (the default) the mod adds no healing at all. The monsters the original
Path of Exile already heals after your death — a few bosses that carry the game's own "heal on player death"
boss modifier — still do so, exactly as they do without the mod. With Pain Mode on, the mod's restore is added on
top of those game heals, and all of it stops at the monster's maximum life.

**How to enable it:**

- `/enable pain mode` — monsters restore **100%** of their total health after your character dies (a full heal).
- `/enable custom pain mode 1` … `/enable custom pain mode 10` — restore **10%, 20% … 100%** of total health.
  Level `10` is the same as `/enable pain mode`.
- `/disable pain mode` — Pain Mode off (0%), and any custom level is cleared with it.
- `/pain mode` — shows whether Pain Mode is on, and for a custom level how much monsters restore.

The same thing in the **Waypoint settings editor** (Mods → this mod → Settings): **Pain Mode** is a
Disabled/Enabled choice (Disabled by default). Once it is **Enabled**, the **Pain Mode restore** field appears at
**100%** and can be reduced in 10% steps down to 10% — it is the same value as the custom levels above. Turning
Pain Mode off and on again brings the percentage back to 100%.

Pain Mode is saved in `data/mods/difficultymodes.json` like the difficulty, survives restarts, and is independent
of the difficulty preset.

## Chat commands

| Command | What it does |
|---|---|
| `/difficulty` | Shows the current difficulty: `Difficulty is set to Brutal.` For a custom one: `Difficulty is set to Custom (Health 1.5x and Damage 2x).` |
| `/set difficulty <name>` | Changes the difficulty: `Easy`, `Normal`, `Hard`, `Brutal`, `Insane` or `Custom`. Case does not matter — `/set difficulty brutal` works. Choosing `Custom` uses the custom multipliers already stored. |
| `/set custom difficulty health <multiplier> damage <multiplier>` | Sets a `Custom` difficulty with your own multipliers, each from 0.1 to 10 in steps of 0.1 (a value between steps is taken to the nearest one, e.g. `1.55` becomes `1.6`), in either order. `/set custom difficulty health 1.5 damage 2` sets both; `/set custom difficulty health 1.5` changes the health multiplier and keeps the damage one; `/set custom difficulty damage 2` keeps the health one. |
| `/set difficulty` (no name) | Lists the difficulty names. |
| `/enable pain mode` | Turns **Pain Mode** on: damaged monsters restore 100% of their total health after your character dies. |
| `/enable custom pain mode <1-10>` | Turns **Pain Mode** on at a custom level: `1` = 10% of total health restored, `2` = 20%, … `10` = 100% (the same as `/enable pain mode`). |
| `/disable pain mode` | Turns **Pain Mode** off — monsters restore 0% — and clears any custom level. |
| `/pain mode` | Shows Pain Mode: `Pain Mode is disabled.`, `Pain Mode is enabled: damaged monsters restore 100% of their total health after your character dies.`, or `Custom Pain Mode is enabled (level 3 of 10): damaged monsters restore 30% of their total health after your character dies.` |

Changing the difficulty or Pain Mode is for the local player only (a connection from the same machine), as
changing a setting is in the official mods; a party guest gets "Only the local player can change the difficulty."
(or "…change Pain Mode."). A change replies with the new state and reloads the mod (chat: `Mods: loaded
difficultymodes`); the servers are not restarted.

## Settings

`settings.json` in the mod folder declares five settings. Your own values live in
`data/mods/difficultymodes.json` in your LocalExile folder (next to `LocalExile.exe`), holding only the values
that differ from the defaults — without the file everything is at its default. The `/set`, `/enable` and
`/disable` commands above are the easy way and create that file for you; Waypoint's settings editor writes it
too.

| Setting | Default | What it does |
|---|---|---|
| `difficulty` | `Hard` | One of `Easy`, `Normal`, `Hard`, `Brutal`, `Insane` or `Custom` — in the file, exactly that spelling. |
| `customHealthMultiplier` | `1` | The enemy health multiplier used while `difficulty` is `Custom`. Shown in Waypoint's editor only while `difficulty` is `Custom`. |
| `customDamageMultiplier` | `1` | The enemy damage multiplier used while `difficulty` is `Custom`. Shown in Waypoint's editor only while `difficulty` is `Custom`. |
| `painMode` | `false` | Pain Mode: `false` = disabled, `true` = enabled. Independent of `difficulty`. |
| `painModePercent` | `100` | How much of their total health damaged monsters restore after your character dies, while `painMode` is `true`: `10`, `20` … `100` (the custom levels 1–10). Shown in Waypoint's editor only while `painMode` is `true`. |

The two custom multipliers are numbers from 0.1 to 10 in steps of 0.1. They do nothing while a preset is
selected, and a preset's own multipliers are not in the file. To set a custom difficulty by hand:

```json
{
  "difficulty": "Custom",
  "customHealthMultiplier": 1.5,
  "customDamageMultiplier": 2
}
```

And to turn Pain Mode on at 30% by hand:

```json
{
  "painMode": true,
  "painModePercent": 30
}
```

Save the file and the mod reloads by itself within about a second (chat: `Mods: loaded difficultymodes`). A value
that does not fit (a difficulty name that is not in the list, a number out of range, a number off the 0.1 or 10%
step, the wrong type) is logged and its default used. Do not edit `settings.json` in the mod's folder: it only
declares the settings and their defaults, and an update replaces it.

Upgrading from an earlier build: the mod's id is `difficultymodes` (it was `changedifficulty` in older builds), so
the folder is `Mods/Binaries/difficultymodes/` and your settings file is `data/mods/difficultymodes.json`. Delete
the old `changedifficulty` folder and its `data/mods/changedifficulty.json`: an old settings file is not read, so
the difficulty starts at its default (Hard). Older `enemyHealthMultiplier` / `enemyDamageMultiplier` values are no
longer used either — pick a difficulty with `/set difficulty <name>` (or set `difficulty` in the file). From
1.1.0 the custom multipliers default to `1` (they were `1.5`) and step in `0.1` instead of `0.01`: a stored value
such as `1.25` is logged and replaced by the default `1`.

## LocalExile versions

Works with LocalExile **0.8.0-beta**, **0.9.0-beta** and **0.9.1-beta**. The mod is a script mod:
the Gateway compiles `Server/DifficultyModesMod.cs` when it loads, so there is no DLL to build. It depends on the
game's **Game** module (listed in `depends` in `mod.json`), which every game server has loaded.

## Files

| File | What it is |
|---|---|
| `mod.json` | The mod's manifest (id `difficultymodes`, version, compatible LocalExile versions, the `Game` dependency). |
| `settings.json` | Declares the `difficulty` setting, the two custom multipliers and the two Pain Mode settings, with the conditions for when Waypoint shows them. |
| `Server/DifficultyModesMod.cs` (`DifficultyModesMod.cs` in the release zip) | The server script: the difficulty presets, the `/difficulty`, `/set`, `/enable`, `/disable` and `/pain` commands, the stat hand-over that scales monsters, and the Pain Mode heal on player death. |
| `icon.png` | The mod's icon (256 × 256 PNG), shown in Waypoint's mod lists and on the mod page. |
| `README.md` | This file. |

## How it works

**Difficulty.** The difficulty is a `choice` setting (`Easy`, `Normal`, `Hard`, `Brutal`, `Insane`, `Custom`) plus
the two custom multipliers; the presets' numbers are constants in `DifficultyModesMod.Presets`, so nothing in
`settings.json` or the chat reveals a preset's multipliers. `DifficultyModesMod.Load` resolves the difficulty to a
health and a damage multiplier and, when the difficulty changes anything, resolves two server-only stats
(`difficulty_modes_monster_life_+%_final` and `difficulty_modes_monster_damage_+%_final`, ids from the server's
own range, never sent to the client) and hands them to `MonsterModEffects.HandOverMore` — the same general
mechanism the game's modules use for an encounter's more life and damage. It then subscribes to
`GameEvents.MonsterSpawnStats`, which returns `(multiplier - 1) * 100` for each. `MonsterSpawnStats` runs for
hostile spawns only, as a monster's mods are rolled, so every new hostile monster carries the two stats and
`MonsterModEffects.MaxLife`, `Hit` and `OverTime` multiply by them. `Normal` — the unmodded game — registers no
stats at all, leaving the game's own numbers exactly as they are. The hand-over is owned by the mod's load
(`IModContext.Lifetime.Own`), so `/mod_reload`, `/mod_disable` and unloading the folder restore the unmodded game
with nothing left behind.

**Pain Mode.** While `painMode` is on, `Load` subscribes to `GameEvents.PlayerDeath` (owned by the mod's id, so a
reload or unload removes it). On a player's death the handler walks `player.Area.Monsters`: every hostile, living,
damaged monster (`Life` below `MaxLife`, not the walking dead and not one hidden by a scripted disappearance)
gets `PainRestoreLife(maxLife, life, percent)` — the same formula the game uses for its own
`BossHealOnPlayerDeath` — and each healed monster gets an `InstanceProtocol.LifeUpdate` sent with
`Game.SendWorldRecord(modPlayer, id, bytes, log)` (the mod-facing world-record send that reaches every player in
the area), exactly the record the game sends for its own boss heal. The game's own heals run before this hook; the
restore adds to them and both stop at maximum life. With Pain Mode off no death hook is registered and nothing
runs. While Pain Mode is off the stored percentage is kept at 100, so turning Pain Mode on always starts at 100%.

**Saving.** `/set`, `/enable` and `/disable` check the values (names in any case, multipliers 0.1 to 10 snapped to
the 0.1 step, pain levels 1 to 10), then call `IModContext.SaveSettings`, which writes
`data/mods/difficultymodes.json` with only the values that differ from the defaults; the Gateway sees the file
change and reloads the mod, whose new load reads the saved value. Nothing is restarted. As in the official mods
that change a setting from chat, only a local (loopback) player may change it.
