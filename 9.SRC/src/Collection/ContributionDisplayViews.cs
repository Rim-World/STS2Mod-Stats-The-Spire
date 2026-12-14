namespace CommunityStats.Collection;

/// <summary>
/// Read-only views over persisted contribution data. Legacy normalization
/// belongs here so every display consumer uses the same rules; raw records
/// and the files on disk are never rewritten.
/// </summary>
public static class ContributionDisplayViews
{
    /// <summary>
    /// Normalize legacy Osty absorption for display. New records store all
    /// absorption on the OSTY parent; pre-1.19 records may carry absorption on
    /// <c>OriginSourceId == "OSTY"</c> child rows. Sum both into one OSTY
    /// parent, zero the old child values in the cloned view, and leave attack
    /// and PetWasted fields untouched.
    /// </summary>
    public static IReadOnlyDictionary<string, ContributionAccum> BuildDefenseView(
        IReadOnlyDictionary<string, ContributionAccum> data)
    {
        string? parentKey = null;
        ContributionAccum? parent = null;
        bool hasChildAbsorption = false;

        foreach (var (key, accum) in data)
        {
            if (accum.SourceId == "OSTY" && accum.OriginSourceId == null)
            {
                parentKey = key;
                parent = accum;
            }
            else if (accum.OriginSourceId == "OSTY" && accum.PetAbsorbed > 0)
            {
                hasChildAbsorption = true;
            }
        }

        if (!hasChildAbsorption) return data;

        var view = new Dictionary<string, ContributionAccum>(data);
        int childAbsorption = 0;
        foreach (var (key, accum) in data)
        {
            if (accum.OriginSourceId != "OSTY" || accum.PetAbsorbed <= 0) continue;
            childAbsorption += accum.PetAbsorbed;
            var clone = accum.Clone();
            clone.PetAbsorbed = 0;
            view[key] = clone;
        }

        if (parent != null && parentKey != null)
        {
            var parentClone = parent.Clone();
            // Pre-1.19 LIFO absorption wrote consumed HP to child rows and only
            // the stack remainder to the OSTY parent. Those portions are
            // disjoint, so the display total is the sum.
            parentClone.PetAbsorbed += childAbsorption;
            view[parentKey] = parentClone;
        }
        else
        {
            var displayKey = view.ContainsKey("OSTY") ? "OSTY\u0001__display" : "OSTY";
            view[displayKey] = new ContributionAccum
            {
                SourceId = "OSTY",
                SourceType = "pet",
                PetAbsorbed = childAbsorption,
            };
        }

        return view;
    }
}
