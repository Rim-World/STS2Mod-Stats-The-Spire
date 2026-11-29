using System.Collections.Generic;
using CommunityStats.Config;

namespace CommunityStats.Util;

/// <summary>
/// Hard-coded human-readable condition labels for STS2 monsters whose
/// `MonsterMoveStateMachine` uses `ConditionalBranchState`. Each entry maps
/// monsterId → list of (cn, en) labels in declaration order.
/// </summary>
public static class MonsterConditionHints
{
    private static readonly Dictionary<string, string[]> _table = new()
    {
        ["TOADPOLE"] = new[] { "monster.cond.toadpole.pos2", "monster.cond.toadpole.pos1" },
        ["EXOSKELETON"] = new[] { "monster.cond.exoskeleton.pos1", "monster.cond.exoskeleton.pos2", "monster.cond.exoskeleton.pos3", "monster.cond.exoskeleton.pos4" },
        ["LAGAVULIN_MATRIARCH"] = new[] { "monster.cond.lagavulin_matriarch.asleep", "monster.cond.lagavulin_matriarch.awake" },
        ["WRIGGLER"] = new[] { "monster.cond.wriggler.pos1", "monster.cond.wriggler.pos2", "monster.cond.wriggler.pos3", "monster.cond.wriggler.pos4" },
        ["TEST_SUBJECT"] = new[] { "monster.cond.test_subject.revived_lt2", "monster.cond.test_subject.revived_ge2" },
        ["SLUMBERING_BEETLE"] = new[] { "monster.cond.slumbering_beetle.asleep", "monster.cond.slumbering_beetle.awake" },
        ["QUEEN"] = new[] { "monster.cond.queen.amalgam_alive", "monster.cond.queen.amalgam_dead" },
        ["PHANTASMAL_GARDENER"] = new[] { "monster.cond.phantasmal_gardener.pos1", "monster.cond.phantasmal_gardener.pos2", "monster.cond.phantasmal_gardener.pos3", "monster.cond.phantasmal_gardener.pos4" },
        ["OVICOPTER"] = new[] { "monster.cond.ovicopter.can_lay", "monster.cond.ovicopter.cannot_lay" },
        ["MYTE"] = new[] { "monster.cond.myte.pos1", "monster.cond.myte.pos2" },
        ["LIVING_SHIELD"] = new[] { "monster.cond.living_shield.ally", "monster.cond.living_shield.no_ally" },
        ["KNOWLEDGE_DEMON"] = new[] { "monster.cond.knowledge_demon.count_lt3", "monster.cond.knowledge_demon.count_ge3" },
        ["FROG_KNIGHT"] = new[] { "monster.cond.frog_knight.charged", "monster.cond.frog_knight.uncharged" },
        ["FABRICATOR"] = new[] { "monster.cond.fabricator.bots_le2", "monster.cond.fabricator.bots_ge3" },
        ["BOWLBUG_ROCK"] = new[] { "monster.cond.bowlbug_rock.unstable", "monster.cond.bowlbug_rock.stable" },
    };

    public static string? Get(string? monsterId, int branchIndex, int branchCount = -1)
    {
        if (string.IsNullOrEmpty(monsterId)) return null;

        // Nibbit's lone encounter has one branch (BUTT_MOVE). The paired
        // encounter has two branches (HISS/SLICE). The old fixed table
        // labelled the lone branch "Back", which is unreachable in game.
        if (monsterId == "NIBBIT")
        {
            if (branchCount == 1)
                return L.Get("monster.cond.nibbit.alone");
            return branchIndex switch
            {
                0 => L.Get("monster.cond.nibbit.back"),
                1 => L.Get("monster.cond.nibbit.front"),
                _ => null,
            };
        }

        if (!_table.TryGetValue(monsterId!, out var keys)) return null;
        if (branchIndex < 0 || branchIndex >= keys.Length) return null;
        return L.Get(keys[branchIndex]);
    }
}
