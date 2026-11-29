using System.Collections.Generic;
using CommunityStats.Config;

namespace CommunityStats.Util;

/// <summary>
/// Hard-coded table of monsters whose starting move depends on runtime state
/// OUTSIDE the state machine. Maps monsterId to localisation keys.
/// </summary>
public static class MonsterInitialVariants
{
    private static readonly Dictionary<string, Dictionary<string, string>> _table = new()
    {
        ["INKLET"] = new()
        {
            ["JAB_MOVE"] = "monster.init.inklet.front_back",
            ["WHIRLWIND_MOVE"] = "monster.init.inklet.middle",
        },
        ["WRIGGLER"] = new()
        {
            ["SPAWNED_MOVE"] = "monster.init.wriggler.stunned",
            ["NASTY_BITE_MOVE"] = "monster.init.wriggler.pos13",
            ["WRIGGLE_MOVE"] = "monster.init.wriggler.pos24",
        },
        ["TERROR_EEL"] = new()
        {
            ["STUN_MOVE"] = "monster.init.terror_eel.hp50",
        },
        ["SCROLL_OF_BITING"] = new()
        {
            ["CHOMP"] = "monster.init.scroll_of_biting.pos1",
            ["CHEW"] = "monster.init.scroll_of_biting.pos2",
            ["MORE_TEETH"] = "monster.init.scroll_of_biting.pos3",
        },
    };

    /// <summary>
    /// Get the distributed-label map for a given monster, or null.
    /// Labels are resolved from localisation keys based on L.Current.
    /// </summary>
    public static Dictionary<string, string>? Get(string? monsterId)
    {
        if (string.IsNullOrEmpty(monsterId)) return null;
        if (!_table.TryGetValue(monsterId!, out var dict)) return null;
        var result = new Dictionary<string, string>();
        foreach (var (stateId, key) in dict)
            result[stateId] = L.Get(key);
        return result;
    }
}
