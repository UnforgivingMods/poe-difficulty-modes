using System.Globalization;
using System.Net;
using GameServer.Modding;

namespace LocalExile.Mods.DifficultyModes;

/// <summary>
/// PoE Difficulty Modes: five difficulty presets and a custom one scale every hostile monster's health and damage.
/// The presets' multipliers live here and are never shown in game or in settings.json (which names only the
/// difficulty): a player sees a preset by its name and only a custom difficulty shows its numbers.
/// Each multiplier is carried to a monster as a server-only "more" stat, handed over to
/// <see cref="MonsterModEffects.HandOverMore"/> so that its maximum life and every hit and damage-over-time tick
/// it deals are multiplied, on top of its rarity, its affixes and the area's own modifiers.
/// /difficulty shows the difficulty; /set difficulty &lt;name&gt; and /set custom difficulty health X damage Y
/// change it, saved to data/mods/difficultymodes.json through the host, which reloads the mod.
/// </summary>
public sealed class DifficultyModesMod : IMod
{
    sealed record Choices(string Difficulty, double CustomHealthMultiplier, double CustomDamageMultiplier);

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
    public const double MinMultiplier = 0.1, MaxMultiplier = 10;
    // Neither of these is a preset's value, so a custom difficulty's default numbers give nothing away.
    public const double DefaultCustomHealth = 1.5, DefaultCustomDamage = 1.5;

    public const string Names = "Easy, Normal, Hard, Brutal, Insane, Custom";
    public const string SetUsage =
        "/set difficulty <name> | /set custom difficulty health <0.1-10> damage <0.1-10>";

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
        var choices = _choices = mod.Settings<Choices>();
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

        GameEvents.Command(id, "difficulty", "/difficulty - show the current difficulty",
            (conn, _) => conn.Commands!.Reply(Describe(choices)));
        GameEvents.Command(id, "set", SetUsage + " - change the difficulty", HandleSet);
        mod.Log(Describe(choices));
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
            var next = new Choices(difficulty, health, damage);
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

    /// <summary>The difficulty a /set command asks for: "difficulty &lt;name&gt;" (a preset's name or Custom, which
    /// keeps the stored custom multipliers), or "custom difficulty health &lt;x&gt; damage &lt;y&gt;" (either or
    /// both, in any order, which sets Custom and leaves the multiplier not mentioned as it was). False with a
    /// reason otherwise.</summary>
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
            value = Math.Round(value, 2);
            if (key == "health") newCustomHealth = value;
            else newCustomDamage = value;
        }
        difficulty = CustomName;
        return true;
    }

    /// <summary>The line /difficulty, the log and a change's reply show: a preset by its name only, or Custom with
    /// its two multipliers.</summary>
    static string Describe(Choices choices) =>
        Describe(choices.Difficulty, choices.CustomHealthMultiplier, choices.CustomDamageMultiplier);

    public static string Describe(string difficulty, double customHealth, double customDamage)
    {
        var resolved = Resolve(new Choices(difficulty, customHealth, customDamage));
        return resolved.Name == CustomName
            ? $"Difficulty is set to Custom (Health {resolved.Health:0.##}x and Damage {resolved.Damage:0.##}x)."
            : $"Difficulty is set to {resolved.Name}.";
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
