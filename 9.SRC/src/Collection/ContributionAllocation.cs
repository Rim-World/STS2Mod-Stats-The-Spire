namespace CommunityStats.Collection;

/// <summary>
/// Integer allocation helpers shared by summon, hand-draw and modifier
/// attribution. Every allocation keeps the sum of parts equal to the total.
/// </summary>
public static class ContributionAllocation
{
    /// <summary>
    /// Split <paramref name="total"/> across sources in proportion to their
    /// recorded weights using the largest-remainder method. Ties go to the
    /// earlier source. A negative total is split by magnitude and negated.
    /// </summary>
    public static List<(string sourceId, string sourceType, int amount)> Allocate(
        IReadOnlyList<(string sourceId, string sourceType, int weight)> sources,
        int total)
    {
        var result = new List<(string sourceId, string sourceType, int amount)>();
        if (sources.Count == 0 || total == 0) return result;

        int sign = Math.Sign(total);
        int absTotal = Math.Abs(total);
        long weightSum = 0;
        foreach (var source in sources)
            weightSum += Math.Max(0, source.weight);

        if (weightSum <= 0)
        {
            result.Add((sources[0].sourceId, sources[0].sourceType, total));
            return result;
        }

        int count = sources.Count;
        int[] amounts = new int[count];
        long[] remainders = new long[count];
        int allocated = 0;
        for (int i = 0; i < count; i++)
        {
            long numerator = (long)absTotal * Math.Max(0, sources[i].weight);
            amounts[i] = (int)(numerator / weightSum);
            remainders[i] = numerator % weightSum;
            allocated += amounts[i];
        }

        int leftover = absTotal - allocated;
        if (leftover > 0)
        {
            // Fractional parts sum to fewer than count units, so each source
            // receives at most one extra unit. Ties keep source order.
            foreach (int index in Enumerable.Range(0, count)
                         .OrderByDescending(i => remainders[i])
                         .ThenBy(i => i))
            {
                if (leftover <= 0) break;
                amounts[index]++;
                leftover--;
            }
        }

        for (int i = 0; i < count; i++)
        {
            if (amounts[i] == 0) continue;
            result.Add((sources[i].sourceId, sources[i].sourceType, sign * amounts[i]));
        }
        return result;
    }
}
