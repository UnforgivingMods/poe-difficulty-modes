using System.Globalization;
using System.Net;
using GameServer.Core.Protocol.Instance;
using GameServer.Modding;

namespace LocalExile.Mods.DifficultyModes;

/// <summary>
/// PoE Difficulty Modes: five difficulty presets and a custom one scale every hostile monster's health and damage.
/// The presets' multipliers live here and are never shown in game or in settings.json (which names only the
/// difficulty): a player sees a preset by its name and only a custom difficulty shows its numbers.
/// Each multiplier is carried to a monster as a server-only "more" stat, handed over to
/// <see cref="MonsterModEffects.HandOverMore"/> so that its maximum life and every hit and damage-over-time tick
/// it deals are multiplied, on top of its rarity, its affixes and the area's own modifiers.
/// Pain Mode, off by default and independent of the difficulty, makes every hostile damaged monster in the area
/// restore a share of its maximum life after a player dies there (the area does not reset), the way the game's
/// own boss heal on death works but for every monster and without a distance limit.
/// /difficulty shows the difficulty; /set difficulty &lt;name&gt; and /set custom difficulty health X damage Y
/// change it; /enable pain mode, /enable custom pain mode &lt;1-10&gt;, /disable pain mode and /pain mode work
/// Pain Mode. Every change is saved to data/mods/difficultymodes.json through the host, which reloads the mod.
/// </summary>
public sealed class DifficultyModesMod : IMod
{
    sealed record Choices(string Difficulty, double CustomHealthMultiplier, double CustomDamageMultiplier,
        bool PainMode, int PainModePercent);

    // The presets, in the order /set difficulty lists them. Their numbers are not printed anywhere: a preset is
    // shown by its name alone.
    static readonly (string Name, double Health, double Damage)[] Presets =
    [
        ("Easy", 0.5, 0.5),
        ("Normal", 1, 1),
        ("Hard", 2, 2),
        ("Brutal", 3, 3),
        ("Insane", 5, 5),
    ];

    public const string CustomName = "Custom";
    public const string DefaultDifficulty = "Hard";
    public const double MinMultiplier = 0.1, MaxMultiplier = 10, MultiplierStep = 0.1;
    // A custom difficulty starts at the original game's numbers (1x health, 1x damage), so choosing Custom alone
    // changes nothing until the player raises or lowers them.
    public const double DefaultCustomHealth = 1, DefaultCustomDamage = 1;

    // Pain Mode: the share of a damaged monster's maximum life restored after a player death. The setting holds
    // 10..100 in steps of 10; the custom levels /enable custom pain mode 1..10 are those tenths.
    public const int MinPainPercent = 10, MaxPainPercent = 100, PainPercentStep = 10;
    public const int DefaultPainPercent = MaxPainPercent;

    public const string Names = "Easy, Normal, Hard, Brutal, Insane, Custom";
    public const string SetUsage =
        "/set difficulty <name> | /set custom difficulty health <0.1-10> damage <0.1-10> (steps of 0.1)";
    public const string PainUsage =
        "/enable pain mode | /enable custom pain mode <1-10> | /disable pain mode | /pain mode";

    // Server-only stat names: the client's Stats table has neither, so Stat.Of gives them ids of the server's own
    // (0x40000000 and up) that are never sent to the client.
    const string HealthStatName = "difficulty_modes_monster_life_+%_final";
    const string DamageStatName = "difficulty_modes_monster_damage_+%_final";

    readonly object _saveGate = new();
    IModContext _mod = null!;
    Choices _choices = null!;

    public void Load(IModContext mod)
    {
        _mod = mod;
        string id = mod.Manifest.Id;
        var choices = _choices = Normalize(mod, mod.Settings<Choices>());
        var (_, _, _, healthMult, damageMult) = Resolve(choices);
        int healthPct = MorePercent(healthMult);
        int damagePct = MorePercent(damageMult);

        uint healthStat = Stat.Of(HealthStatName), damageStat = Stat.Of(DamageStatName);
        // Tells MonsterModEffects (MaxLife, Hit, OverTime) that these two stats are "more" factors, each a
        // multiplier of max(0, 1 + value / 100). Owned by this load, so a reload or /mod_disable takes it back.
        mod.Lifetime.Own(MonsterModEffects.HandOverMore([healthStat], [damageStat]));

        // Every hostile monster gets the stats as it is created (the hook runs for hostile spawns only, so friendly
        // monsters, minions and spectres are untouched). A monster already alive keeps the multipliers it spawned
        // with: after a change, enter a new area (or new instance) to see it on everything. Normal (1x, 1x) adds no
        // stats at all, leaving the game's own numbers exactly as they are.
        if (healthPct != 0 || damagePct != 0)
            GameEvents.MonsterSpawnStats.Add(id, (player, variety, rarity) =>
            {
                var stats = new Dictionary<uint, int>(2);
                if (healthPct != 0) stats[healthStat] = healthPct;
                if (damagePct != 0) stats[damageStat] = damagePct;
                return stats;
            });

        // Pain Mode is independent of the difficulty: its death restore registers only while it is on. The hook is
        // owned by this load (the host releases an id's subscriptions on reload and unload), so turning Pain Mode off
        // leaves no handler behind.
        int painPercent = PainRestorePercent(choices.PainMode, choices.PainModePercent);
        if (painPercent > 0)
            GameEvents.PlayerDeath.Add(id, death => HealMonstersAfterDeath(death, painPercent));

        GameEvents.Command(id, "difficulty", "/difficulty - show the current difficulty",
            (conn, _) => conn.Commands!.Reply(Describe(choices)));
        GameEvents.Command(id, "set", SetUsage + " - change the difficulty", HandleSet);
        GameEvents.Command(id, "enable", "/enable pain mode | /enable custom pain mode <1-10> - turn Pain Mode on",
            (conn, args) => HandlePain(conn, args, enable: true));
        GameEvents.Command(id, "disable", "/disable pain mode - turn Pain Mode off",
            (conn, args) => HandlePain(conn, args, enable: false));
        GameEvents.Command(id, "pain",
            "/pain mode - show whether Pain Mode is enabled and how much monsters restore after a death",
            HandlePainStatus);
        mod.Log($"{Describe(choices)} {PainStatus(choices.PainMode, choices.PainModePercent)}");
    }

    // While Pain Mode is off the stored percentage is kept at 100%: turning Pain Mode on, by a command or in
    // Waypoint's settings editor, always starts at 100% and the player then only reduces it, in 10% steps.
    Choices Normalize(IModContext mod, Choices choices)
    {
        if (choices.PainMode || choices.PainModePercent == DefaultPainPercent) return choices;
        var normalized = choices with { PainModePercent = DefaultPainPercent };
        try
        {
            mod.SaveSettings(normalized);
        }
        catch (Exception ex)
        {
            mod.Log($"Could not save the Pain Mode default percentage: {ex.Message}");
        }
        return normalized;
    }

    async Task HandleSet(Player conn, string[] args)
    {
        if (args.Length == 0)
        {
            await conn.Commands!.Reply($"Difficulties: {Names}. Usage: {SetUsage}");
            return;
        }
        // Changing the server's difficulty is the local player's call, as changing a setting is in the official mods.
        if (!Local(conn))
        {
            await conn.Commands!.Reply("Only the local player can change the difficulty.");
            return;
        }
        var current = _choices;
        if (!TryReadSet(args, current.CustomHealthMultiplier, current.CustomDamageMultiplier,
                out string difficulty, out double health, out double damage, out string error))
        {
            await conn.Commands!.Reply($"{error} Difficulties: {Names}. Usage: {SetUsage}");
            return;
        }
        string reply;
        lock (_saveGate)
        {
            if (!_mod.Lifetime.IsActive) return;
            var next = current with { Difficulty = difficulty, CustomHealthMultiplier = health, CustomDamageMultiplier = damage };
            try
            {
                // The host writes data/mods/<id>.json with only what differs from the defaults, then reloads the mod.
                _mod.SaveSettings(next);
                _choices = next;
                reply = $"{Describe(next)} Saved to data/mods/{_mod.Manifest.Id}.json."
                    + " The mod reloads in a moment: monsters created from now on use the new difficulty,"
                    + " ones already alive keep theirs (enter a new area to see it everywhere).";
            }
            catch (ArgumentException ex)
            {
                reply = $"The server refused that value ({ex.Message}). Usage: {SetUsage}";
            }
        }
        await conn.Commands!.Reply(reply);
    }

    async Task HandlePain(Player conn, string[] args, bool enable)
    {
        if (!Local(conn))
        {
            await conn.Commands!.Reply("Only the local player can change Pain Mode.");
            return;
        }
        if (!TryReadPain(args, enable, out bool painMode, out int percent, out string error))
        {
            await conn.Commands!.Reply($"{error} Usage: {PainUsage}");
            return;
        }
        var current = _choices;
        // The same Pain Mode again (and disabling one already off) changes nothing: no write, no reload.
        if (painMode == current.PainMode && (!painMode || percent == current.PainModePercent))
        {
            await conn.Commands!.Reply(PainStatus(painMode, percent));
            return;
        }
        string reply;
        lock (_saveGate)
        {
            if (!_mod.Lifetime.IsActive) return;
            var next = current with { PainMode = painMode, PainModePercent = painMode ? percent : DefaultPainPercent };
            try
            {
                _mod.SaveSettings(next);
                _choices = next;
                reply = $"{PainStatus(next.PainMode, next.PainModePercent)}"
                    + $" Saved to data/mods/{_mod.Manifest.Id}.json. The mod reloads in a moment.";
            }
            catch (ArgumentException ex)
            {
                reply = $"The server refused that value ({ex.Message}). Usage: {PainUsage}";
            }
        }
        await conn.Commands!.Reply(reply);
    }

    async Task HandlePainStatus(Player conn, string[] args)
    {
        if (args.Length != 1 || !args[0].Equals("mode", StringComparison.OrdinalIgnoreCase))
        {
            await conn.Commands!.Reply("Usage: /pain mode");
            return;
        }
        var current = _choices;
        await conn.Commands!.Reply(PainStatus(current.PainMode, current.PainModePercent));
    }

    /// <summary>The difficulty a /set command asks for: "difficulty &lt;name&gt;" (a preset's name or Custom, which
    /// keeps the stored custom multipliers), or "custom difficulty health &lt;x&gt; damage &lt;y&gt;" (either or
    /// both, in any order, which sets Custom and leaves the multiplier not mentioned as it was). Each multiplier is
    /// taken to the nearest 0.1 (the setting's step). False with a reason otherwise.</summary>
    public static bool TryReadSet(string[] args, double customHealth, double customDamage,
        out string difficulty, out double newCustomHealth, out double newCustomDamage, out string error)
    {
        difficulty = "";
        newCustomHealth = customHealth;
        newCustomDamage = customDamage;
        error = "";
        if (args.Length == 0)
        {
            error = "Say what to change.";
            return false;
        }
        string verb = args[0].ToLowerInvariant();
        if (verb == "difficulty")
        {
            if (args.Length < 2)
            {
                error = "\"difficulty\" needs a name.";
                return false;
            }
            if (args.Length > 2)
            {
                error = $"\"{args[2]}\" is more than one difficulty.";
                return false;
            }
            if (CanonicalName(args[1]) is not { } name)
            {
                error = $"\"{args[1]}\" is not a difficulty.";
                return false;
            }
            difficulty = name;
            return true;
        }
        if (verb != "custom")
        {
            error = $"\"{args[0]}\" is not difficulty or custom.";
            return false;
        }
        if (args.Length < 2 || !args[1].Equals("difficulty", StringComparison.OrdinalIgnoreCase))
        {
            error = "After \"custom\" comes \"difficulty\".";
            return false;
        }
        if (args.Length < 3)
        {
            error = "Say what to set: health <multiplier> and/or damage <multiplier>.";
            return false;
        }
        if (args.Length % 2 != 0)
        {
            error = $"\"{args[^1]}\" has no value after it.";
            return false;
        }
        for (int i = 2; i < args.Length; i += 2)
        {
            string key = args[i].ToLowerInvariant();
            if (key is not ("health" or "damage"))
            {
                error = $"\"{args[i]}\" is not health or damage.";
                return false;
            }
            if (!double.TryParse(args[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out double value)
                || !double.IsFinite(value) || value < MinMultiplier || value > MaxMultiplier)
            {
                error = $"{key} must be a number from {MinMultiplier} to {MaxMultiplier}.";
                return false;
            }
            // The setting's step is 0.1: a value between two steps is taken to the nearest one (1.55 -> 1.6).
            value = SnapMultiplier(value);
            if (key == "health") newCustomHealth = value;
            else newCustomDamage = value;
        }
        difficulty = CustomName;
        return true;
    }

    /// <summary>The Pain Mode an /enable or /disable command asks for: "/enable pain mode" (on, 100%),
    /// "/enable custom pain mode &lt;1-10&gt;" (on, N × 10%), "/disable pain mode" (off, the percentage back to
    /// 100%). False with a reason otherwise.</summary>
    public static bool TryReadPain(string[] args, bool enable, out bool painMode, out int percent, out string error)
    {
        painMode = enable;
        percent = DefaultPainPercent;
        error = "";
        bool isPainMode = args.Length == 2 && Word(args[0], "pain") && Word(args[1], "mode");
        if (enable)
        {
            if (isPainMode) return true;   // Pain Mode at 100%
            if (args.Length == 4 && Word(args[0], "custom") && Word(args[1], "pain") && Word(args[2], "mode"))
            {
                int maxLevel = MaxPainPercent / PainPercentStep;
                if (!int.TryParse(args[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out int level)
                    || level < 1 || level > maxLevel)
                {
                    error = $"The custom pain mode level must be a whole number from 1 to {maxLevel}.";
                    return false;
                }
                percent = level * PainPercentStep;
                return true;
            }
            error = "Say what to enable.";
            return false;
        }
        if (isPainMode) return true;   // off; the stored percentage goes back to 100%
        error = "Say what to disable.";
        return false;
    }

    static bool Word(string text, string word) => text.Equals(word, StringComparison.OrdinalIgnoreCase);

    /// <summary>The line /difficulty, the log and a change's reply show: a preset by its name only, or Custom with
    /// its two multipliers.</summary>
    static string Describe(Choices choices) =>
        Describe(choices.Difficulty, choices.CustomHealthMultiplier, choices.CustomDamageMultiplier);

    public static string Describe(string difficulty, double customHealth, double customDamage)
    {
        var resolved = Resolve(new Choices(difficulty, customHealth, customDamage, false, DefaultPainPercent));
        return resolved.Name == CustomName
            ? $"Difficulty is set to Custom (Health {resolved.Health:0.##}x and Damage {resolved.Damage:0.##}x)."
            : $"Difficulty is set to {resolved.Name}.";
    }

    /// <summary>How much of a damaged monster's maximum life Pain Mode restores after a death: 0 while Pain Mode is
    /// off, otherwise 10 to 100. A percentage a hand-edited file put off the 10% steps falls back to 100%.</summary>
    public static int PainRestorePercent(bool painMode, int percent)
    {
        if (!painMode) return 0;
        if (percent < MinPainPercent || percent > MaxPainPercent || percent % PainPercentStep != 0)
            return DefaultPainPercent;
        return percent;
    }

    /// <summary>The line /pain mode and a change's reply show.</summary>
    public static string PainStatus(bool painMode, int percent)
    {
        if (!painMode) return "Pain Mode is disabled.";
        int restore = PainRestorePercent(painMode, percent);
        return restore >= MaxPainPercent
            ? "Pain Mode is enabled: damaged monsters restore 100% of their total health after your character dies."
            : $"Custom Pain Mode is enabled (level {restore / PainPercentStep} of {MaxPainPercent / PainPercentStep}):"
                + $" damaged monsters restore {restore}% of their total health after your character dies.";
    }

    /// <summary>The life a damaged, living monster is left with after Pain Mode restores <paramref name="percent"/>
    /// of its maximum life: the game's own boss-heal formula (at least 1 life point, never above maximum life). A
    /// dead, undamaged or full monster is returned unchanged.</summary>
    public static uint PainRestoreLife(uint life, uint maxLife, int percent)
    {
        if (percent <= 0 || life == 0 || maxLife == 0 || life >= maxLife) return life;
        uint gain = (uint)Math.Max(1, Math.Round(maxLife * (percent / 100.0), MidpointRounding.AwayFromZero));
        ulong next = (ulong)life + gain;
        return next >= maxLife ? maxLife : (uint)next;
    }

    // A player died: every hostile, damaged, still living monster in that player's area restores its share of
    // maximum life, then every player in the area is sent the new life (the same life update the game's own
    // BossHealOnPlayerDeath sends). The area is not reset: dead monsters stay dead and full-health ones are
    // untouched. The game's own heals (boss mods, league rules) run before this hook; the restore adds to them and
    // both clamp at maximum life. Nothing is said in chat.
    async Task HealMonstersAfterDeath(PlayerDiedContext death, int percent)
    {
        var player = death.Player;
        if (player.Closed || player.LeavingArea) return;
        List<(uint Id, uint Life)> healed = [];
        foreach (var (monsterId, monster) in player.Area.Monsters.ToArray())
        {
            if (!monster.Hostile || monster.Dead || monster.WorldHidden) continue;
            uint life = PainRestoreLife(monster.Life, monster.MaxLife, percent);
            if (life == monster.Life) continue;
            monster.Life = life;
            healed.Add((monsterId, life));
        }
        if (healed.Count == 0) return;
        IPlayer modPlayer = death.ModPlayer;
        foreach (var (monsterId, life) in healed)
            await Game.SendWorldRecord(modPlayer, monsterId, InstanceProtocol.LifeUpdate(monsterId, life),
                $"Pain Mode: monster 0x{monsterId:x} restores to {life} life after a player death");
    }

    // The difficulty's name and the multipliers it stands for: a preset's own, or the custom multipliers for
    // "Custom". A name that is neither (a value the host let through in a hand-edited file) uses the default.
    static (string Name, double CustomHealth, double CustomDamage, double Health, double Damage) Resolve(Choices choices)
    {
        if (choices.Difficulty.Equals(CustomName, StringComparison.OrdinalIgnoreCase))
        {
            double health = InRange(choices.CustomHealthMultiplier) ? choices.CustomHealthMultiplier : DefaultCustomHealth;
            double damage = InRange(choices.CustomDamageMultiplier) ? choices.CustomDamageMultiplier : DefaultCustomDamage;
            return (CustomName, health, damage, health, damage);
        }
        foreach (var preset in Presets)
            if (preset.Name.Equals(choices.Difficulty, StringComparison.OrdinalIgnoreCase))
                return (preset.Name, choices.CustomHealthMultiplier, choices.CustomDamageMultiplier, preset.Health, preset.Damage);
        var fallback = Array.Find(Presets, p => p.Name == DefaultDifficulty);
        return (fallback.Name, choices.CustomHealthMultiplier, choices.CustomDamageMultiplier, fallback.Health, fallback.Damage);
    }

    static bool InRange(double value) =>
        double.IsFinite(value) && value >= MinMultiplier && value <= MaxMultiplier;

    // To the nearest 0.1 (the setting's step), halves away from zero (1.25 -> 1.3), without floating-point noise
    // (0.30000000000000004 -> 0.3).
    static double SnapMultiplier(double value)
    {
        double snapped = Math.Round(value * 10, MidpointRounding.AwayFromZero) / 10;
        snapped = Math.Round(snapped, 1);
        return Math.Clamp(snapped, MinMultiplier, MaxMultiplier);
    }

    static string? CanonicalName(string text)
    {
        if (text.Equals(CustomName, StringComparison.OrdinalIgnoreCase)) return CustomName;
        foreach (var preset in Presets)
            if (preset.Name.Equals(text, StringComparison.OrdinalIgnoreCase)) return preset.Name;
        return null;
    }

    static bool Local(Player conn) =>
        IPEndPoint.TryParse(conn.Connection.Remote, out var endpoint) && IPAddress.IsLoopback(endpoint.Address);

    // A multiplier as the "more" percentage MonsterModEffects reads: 2 -> 100 (+100% more), 0.5 -> -50.
    // A zero, negative or non-finite multiplier is ignored (no stat: the game's own values are kept).
    static int MorePercent(double multiplier) =>
        double.IsFinite(multiplier) && multiplier > 0 ? (int)Math.Round((multiplier - 1) * 100) : 0;
}
