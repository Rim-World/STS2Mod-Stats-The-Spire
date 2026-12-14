using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models.Powers;

namespace StatsTheSpire.ResidualRiskProbe.Synthetic;

// These model shapes live in a separate assembly that the probe loads only
// after startup. Putting AbstractModel subclasses in the probe mod itself
// stalls the game profile initialization on v0.111.1.
public abstract class ProbeAbstractDrawBase : FastenPower
{
    public override decimal ModifyHandDraw(Player player, decimal count) => count + 0.3m;
}

public sealed class ProbeConcreteInheritedDraw : ProbeAbstractDrawBase
{
}

public sealed class ProbeDirectDrawPower : FastenPower
{
    public override decimal ModifyHandDraw(Player player, decimal count) => count + 0.3m;
}

public sealed class ProbeDirectLatePower : FastenPower
{
    public override decimal ModifyHandDrawLate(Player player, decimal count) => count + 0.3m;
}

public sealed class ProbeGenericDrawPower<T> : FastenPower
{
    public override decimal ModifyHandDraw(Player player, decimal count) => count + 0.3m;
}
